namespace KGC.ReviewPackager;

/// <summary>Arquivo selecionado: caminho relativo com '/', e caminho absoluto de origem.</summary>
public sealed record SelectedFile(string RelativePath, string FullPath, long Size);

/// <summary>Arquivo ou diretório excluído, com motivo.</summary>
public sealed record Exclusion(string RelativePath, string Reason);

/// <summary>Decisão sobre um caminho de fonte.</summary>
public enum PathDecision
{
    Include,
    Exclude,
    Error,
}

/// <summary>
/// Seleciona fontes por allowlist. Nunca segue links simbólicos/junctions (reparse points),
/// nunca sai da raiz e reporta toda exclusão.
/// </summary>
public static class SourceSelector
{
    public static IReadOnlyList<string> AllowedDirectories { get; } = ["src", "tests", "tools", "docs", "scripts"];

    public static IReadOnlyList<string> AllowedRootFiles { get; } =
    [
        "KaguyaGameCore.sln", "global.json", "Directory.Build.props", "Directory.Packages.props",
        "NuGet.config", ".gitignore", ".editorconfig", "CLAUDE.md", "README.md",
    ];

    public static IReadOnlyList<string> RequiredRootFiles { get; } =
        ["KaguyaGameCore.sln", "global.json", "Directory.Build.props", "Directory.Packages.props", "CLAUDE.md", "README.md"];

    private static readonly HashSet<string> ExcludedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".vs", ".git", ".idea", ".vscode", "TestResults", "artifacts", "node_modules", "packages",
    };

    private static readonly HashSet<string> ExcludedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".7z", ".rar", ".gz", ".user", ".suo", ".dmp", ".mdmp", ".log", ".trx", ".exe", ".dll", ".pdb", ".nupkg", ".journal",
    };

    /// <summary>Imagens só entram por seleção e prévia explícitas com controle de metadados (não implementado): excluídas.</summary>
    internal static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico", ".heic",
    };

    /// <summary>Extensões que indicam material criptográfico: a geração falha em vez de excluir em silêncio.</summary>
    private static readonly HashSet<string> SecretExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pfx", ".p12", ".pem", ".key", ".snk", ".keystore", ".jks",
    };

    /// <summary>
    /// Modo sistema de arquivos (sem git): percorre só as raízes da allowlist, verificando cada diretório ANTES de descer
    /// e parando ao atingir <paramref name="maxEntries"/> itens enumerados (selecionados + excluídos), KGC-013.
    /// </summary>
    public static (IReadOnlyList<SelectedFile> Files, IReadOnlyList<Exclusion> Exclusions, IReadOnlyList<string> Errors) Select(string projectRoot, long maxFileBytes, int maxEntries = int.MaxValue)
    {
        var root = Path.GetFullPath(projectRoot);
        var files = new List<SelectedFile>();
        var exclusions = new List<Exclusion>();
        var errors = new List<string>();
        var budget = new EnumerationBudget(maxEntries);

        if (PathGuard.FindLinkedComponent(root) is { } linked)
        {
            errors.Add($"a raiz do projeto (ou um ancestral) é {PathGuard.Describe(linked.Kind)}; informe o caminho canônico");
            return (files, exclusions, errors);
        }

        foreach (var name in AllowedRootFiles)
        {
            var full = Path.Combine(root, name);
            var info = new FileInfo(full);
            if (!info.Exists)
            {
                if (RequiredRootFiles.Contains(name))
                {
                    errors.Add($"arquivo obrigatório ausente: {name}");
                }

                continue;
            }

            if (!budget.Take(errors))
            {
                return (files, exclusions, errors);
            }

            Consider(root, info, files, exclusions, errors, maxFileBytes);
        }

        foreach (var dir in AllowedDirectories)
        {
            var info = new DirectoryInfo(Path.Combine(root, dir));
            if (!info.Exists)
            {
                errors.Add($"diretório obrigatório ausente: {dir}");
                continue;
            }

            if (PathGuard.Classify(info) is var kind && kind != ReparseKind.None)
            {
                errors.Add($"diretório de topo é {PathGuard.Describe(kind)}: {dir}");
                continue;
            }

            if (!Walk(root, info, files, exclusions, errors, maxFileBytes, budget))
            {
                break;
            }
        }

        files.Sort((a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        exclusions.Sort((a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        return (files, exclusions, errors);
    }

    private static bool Walk(string root, DirectoryInfo dir, List<SelectedFile> files, List<Exclusion> exclusions, List<string> errors, long maxFileBytes, EnumerationBudget budget)
    {
        List<FileSystemInfo> entries;
        try
        {
            var (taken, exceeded) = BoundedEnumeration.Take(dir, budget.Remaining);
            if (exceeded)
            {
                budget.Exhaust(errors);
                return false;
            }

            entries = taken;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            errors.Add($"não foi possível listar {Relative(root, dir.FullName)} ({ex.GetType().Name})");
            return true;
        }

        foreach (var entry in entries)
        {
            if (!budget.Take(errors))
            {
                return false;
            }

            var relative = Relative(root, entry.FullName);
            var kind = PathGuard.Classify(entry);
            if (kind != ReparseKind.None)
            {
                exclusions.Add(new Exclusion(relative, $"{PathGuard.Describe(kind)} não é seguido"));
                continue;
            }

            if (entry is DirectoryInfo sub)
            {
                if (ExcludedDirectoryNames.Contains(sub.Name))
                {
                    exclusions.Add(new Exclusion(relative + "/", "diretório de build/cache/VCS"));
                    continue;
                }

                // o diretório foi verificado acima (não vinculado) antes de descer
                if (!Walk(root, sub, files, exclusions, errors, maxFileBytes, budget))
                {
                    return false;
                }
            }
            else if (entry is FileInfo file)
            {
                Consider(root, file, files, exclusions, errors, maxFileBytes);
            }
        }

        return true;
    }

    private static void Consider(string root, FileInfo file, List<SelectedFile> files, List<Exclusion> exclusions, List<string> errors, long maxFileBytes)
    {
        var relative = Relative(root, file.FullName);
        var kind = PathGuard.Classify(file);
        if (kind != ReparseKind.None)
        {
            exclusions.Add(new Exclusion(relative, $"{PathGuard.Describe(kind)} não é seguido"));
            return;
        }

        var (decision, reason) = Classify(relative);
        if (decision == PathDecision.Error)
        {
            errors.Add($"{reason}: {relative}");
            return;
        }

        if (decision == PathDecision.Exclude)
        {
            exclusions.Add(new Exclusion(relative, reason));
            return;
        }

        if (file.Length > maxFileBytes)
        {
            errors.Add($"arquivo maior que {maxFileBytes} bytes: {relative}");
            return;
        }

        files.Add(new SelectedFile(relative, file.FullName, file.Length));
    }

    /// <summary>
    /// Classifica um caminho relativo (separador '/') de arquivo comum pelas mesmas regras nos modos git e sistema de
    /// arquivos: incluir, excluir com motivo ou erro (material criptográfico).
    /// </summary>
    public static (PathDecision Decision, string Reason) Classify(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\', StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            return (PathDecision.Exclude, "caminho inválido");
        }

        var segments = relative.Split('/');
        if (segments.Any(s => s.Length == 0 || s is "." or ".."))
        {
            return (PathDecision.Exclude, "caminho inválido");
        }

        if (segments[..^1].Any(ExcludedDirectoryNames.Contains))
        {
            return (PathDecision.Exclude, "diretório de build/cache/VCS");
        }

        if (segments.Length == 1 ? !AllowedRootFiles.Contains(relative) : !AllowedDirectories.Contains(segments[0]))
        {
            return (PathDecision.Exclude, "fora da allowlist");
        }

        var extension = Path.GetExtension(relative);
        if (SecretExtensions.Contains(extension))
        {
            return (PathDecision.Error, "possível material criptográfico encontrado e NÃO empacotado");
        }

        if (ExcludedExtensions.Contains(extension))
        {
            return (PathDecision.Exclude, $"extensão excluída ({extension})");
        }

        return ImageExtensions.Contains(extension)
            ? (PathDecision.Exclude, "imagem não selecionada (seleção explícita e controle de metadados não implementados)")
            : (PathDecision.Include, string.Empty);
    }

    /// <summary>
    /// Verdadeiro se um caminho relativo (separador '/') pertence à allowlist e não cai em nenhuma regra de exclusão.
    /// Usado para validar nomes vindos do git (diff e lista de alterações).
    /// </summary>
    public static bool IsAllowedRelativePath(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\', StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            return false;
        }

        var segments = relative.Split('/');
        if (segments.Any(s => s.Length == 0 || s is "." or ".." || ExcludedDirectoryNames.Contains(s)))
        {
            return false;
        }

        var extension = Path.GetExtension(relative);
        if (ExcludedExtensions.Contains(extension) || SecretExtensions.Contains(extension) || ImageExtensions.Contains(extension))
        {
            return false;
        }

        return segments.Length == 1 ? AllowedRootFiles.Contains(relative) : AllowedDirectories.Contains(segments[0]);
    }

    internal static bool IsReparsePoint(FileSystemInfo info) => PathGuard.Classify(info) != ReparseKind.None;

    /// <summary>Limite de itens enumerados (KGC-013).</summary>
    private sealed class EnumerationBudget(int max)
    {
        private int _count;

        public int Remaining => Math.Max(0, max - _count);

        public void Exhaust(List<string> errors)
        {
            if (_count <= max)
            {
                _count = max + 1;
                errors.Add($"enumeração interrompida: mais de {max} itens sob a allowlist (limite de enumeração)");
            }
        }

        public bool Take(List<string> errors)
        {
            if (++_count <= max)
            {
                return true;
            }

            if (_count == max + 1)
            {
                errors.Add($"enumeração interrompida: mais de {max} itens sob a allowlist (limite de enumeração)");
            }

            return false;
        }
    }

    internal static string Relative(string root, string full)
    {
        var relative = Path.GetRelativePath(root, full);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Caminho fora da raiz do projeto.");
        }

        return relative.Replace(Path.DirectorySeparatorChar, '/');
    }
}
