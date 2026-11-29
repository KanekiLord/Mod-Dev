namespace KGC.ReviewPackager;

/// <summary>Arquivo selecionado: caminho relativo com '/', e caminho absoluto de origem.</summary>
public sealed record SelectedFile(string RelativePath, string FullPath, long Size);

/// <summary>Arquivo ou diretório excluído, com motivo.</summary>
public sealed record Exclusion(string RelativePath, string Reason);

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

    /// <summary>Extensões que indicam material criptográfico: a geração falha em vez de excluir em silêncio.</summary>
    private static readonly HashSet<string> SecretExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pfx", ".p12", ".pem", ".key", ".snk", ".keystore", ".jks",
    };

    public static (IReadOnlyList<SelectedFile> Files, IReadOnlyList<Exclusion> Exclusions, IReadOnlyList<string> Errors) Select(string projectRoot, long maxFileBytes)
    {
        var root = Path.GetFullPath(projectRoot);
        var files = new List<SelectedFile>();
        var exclusions = new List<Exclusion>();
        var errors = new List<string>();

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

            if (IsReparsePoint(info))
            {
                errors.Add($"diretório de topo é link/reparse point: {dir}");
                continue;
            }

            Walk(root, info, files, exclusions, errors, maxFileBytes);
        }

        files.Sort((a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        exclusions.Sort((a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        return (files, exclusions, errors);
    }

    private static void Walk(string root, DirectoryInfo dir, List<SelectedFile> files, List<Exclusion> exclusions, List<string> errors, long maxFileBytes)
    {
        IEnumerable<FileSystemInfo> entries;
        try
        {
            entries = dir.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            errors.Add($"não foi possível listar {Relative(root, dir.FullName)} ({ex.GetType().Name})");
            return;
        }

        foreach (var entry in entries)
        {
            var relative = Relative(root, entry.FullName);
            if (IsReparsePoint(entry))
            {
                exclusions.Add(new Exclusion(relative, "link simbólico/junction/reparse point não é seguido"));
                continue;
            }

            if (entry is DirectoryInfo sub)
            {
                if (ExcludedDirectoryNames.Contains(sub.Name))
                {
                    exclusions.Add(new Exclusion(relative + "/", "diretório de build/cache/VCS"));
                    continue;
                }

                Walk(root, sub, files, exclusions, errors, maxFileBytes);
            }
            else if (entry is FileInfo file)
            {
                Consider(root, file, files, exclusions, errors, maxFileBytes);
            }
        }
    }

    private static void Consider(string root, FileInfo file, List<SelectedFile> files, List<Exclusion> exclusions, List<string> errors, long maxFileBytes)
    {
        var relative = Relative(root, file.FullName);
        if (IsReparsePoint(file))
        {
            exclusions.Add(new Exclusion(relative, "link simbólico/reparse point não é seguido"));
            return;
        }

        if (SecretExtensions.Contains(file.Extension))
        {
            errors.Add($"possível material criptográfico encontrado e NÃO empacotado: {relative}");
            return;
        }

        if (ExcludedExtensions.Contains(file.Extension))
        {
            exclusions.Add(new Exclusion(relative, $"extensão excluída ({file.Extension})"));
            return;
        }

        if (file.Length > maxFileBytes)
        {
            errors.Add($"arquivo maior que {maxFileBytes} bytes: {relative}");
            return;
        }

        files.Add(new SelectedFile(relative, file.FullName, file.Length));
    }

    internal static bool IsReparsePoint(FileSystemInfo info) =>
        info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null;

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
