using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace KGC.ReviewPackager;

/// <summary>Resultado de uma geração.</summary>
public sealed record PackageResult(
    bool Success,
    string? ZipPath,
    string? Sha256,
    int FileCount,
    IReadOnlyList<Exclusion> Exclusions,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Monta o pacote de revisão: fontes por allowlist, evidências sanitizadas, diff git, manifesto com
/// SHA-256, árvore e ZIP com raiz única. Verifica o ZIP antes de declarar sucesso. Nunca sobrescreve
/// um pacote existente.
/// </summary>
public static partial class ReviewPackageBuilder
{
    private const string ToolName = "KGC.ReviewPackager 1";

    private static readonly HashSet<string> EvidenceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".log", ".txt", ".json", ".xml", ".trx", ".csv", ".md", ".html", ".png",
    };

    private static readonly IReadOnlyList<string> ExcludedCategories =
    [
        "ZIPs anteriores e arquivos compactados",
        ".git/, .vs/, .idea/, .vscode/",
        "bin/, obj/, TestResults/, artifacts/, packages/, node_modules/",
        "binários (.exe, .dll, .pdb, .nupkg)",
        "logs e relatórios fora de evidence/ (.log, .trx)",
        "dumps (.dmp, .mdmp) e journals (.journal)",
        "links simbólicos, junctions e reparse points",
        "material criptográfico (.pfx, .p12, .pem, .key, .snk): bloqueia a geração",
        "qualquer arquivo fora da allowlist (src/, tests/, tools/, docs/, scripts/ e arquivos de raiz listados)",
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    [GeneratedRegex("^[0-9]{2}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex TwoDigits();

    [GeneratedRegex("<Version>([^<]+)</Version>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex VersionElement();

    [GeneratedRegex("^[0-9a-fA-F]{7,40}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex CommitPattern();

    public static PackageResult Build(PackagerOptions options, EvidenceSanitizer? sanitizer = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!TwoDigits().IsMatch(options.Phase) || !TwoDigits().IsMatch(options.Revision))
        {
            return Fail("fase e revisão precisam ter exatamente dois dígitos");
        }

        if (options.BaseCommit is not null && !CommitPattern().IsMatch(options.BaseCommit))
        {
            return Fail("commit base inválido (esperado hash hexadecimal)");
        }

        var root = Path.GetFullPath(options.ProjectRoot);
        if (!File.Exists(Path.Combine(root, "KaguyaGameCore.sln")))
        {
            return Fail("a raiz informada não contém KaguyaGameCore.sln");
        }

        var outputDir = Path.GetFullPath(options.OutputDirectory);
        var zipPath = Path.Combine(outputDir, options.PackageName + ".zip");
        if (File.Exists(zipPath) || File.Exists(zipPath + ".sha256"))
        {
            return Fail($"{options.PackageName}.zip já existe: revisões entregues nunca são sobrescritas; use nova revisão");
        }

        // 1. Git (somente leitura)
        var git = new GitInfo(options.GitExecutable, root);
        string? commit = null, repoRoot = null;
        bool? dirty = null;
        if (git.IsAvailable)
        {
            commit = git.HeadCommit();
            repoRoot = git.RepositoryRoot();
            dirty = git.IsDirty();
            if (dirty == true && !options.AllowDirty)
            {
                return Fail("há alterações não commitadas sob a raiz do projeto; faça commit antes de empacotar (ou use --allow-dirty, registrado no manifesto)");
            }

            if (dirty == true)
            {
                warnings.Add("pacote gerado com alterações não commitadas (workingTreeDirty=true)");
            }
        }
        else
        {
            warnings.Add("git indisponível: commit=null e diff não gerado; usar manifesto por hash");
        }

        sanitizer ??= EvidenceSanitizer.ForCurrentEnvironment(root, repoRoot);

        // 2. Fontes
        var (sources, selectedExclusions, selectionErrors) = SourceSelector.Select(root, options.MaxFileBytes);
        var exclusions = selectedExclusions.ToList();
        errors.AddRange(selectionErrors);

        var entries = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var file in sources)
        {
            var bytes = File.ReadAllBytes(file.FullPath);
            var text = Encoding.UTF8.GetString(bytes);
            if (SecretScanner.FindSecret(text) is { } finding)
            {
                errors.Add($"{file.RelativePath}: {finding}");
                continue;
            }

            if (sanitizer.ContainsPersonalData(text))
            {
                errors.Add($"{file.RelativePath}: contém caminho local, usuário, máquina ou e-mail; corrija a fonte (fontes não são redigidas automaticamente)");
                continue;
            }

            entries[file.RelativePath] = bytes;
        }

        // 3. Resumo
        if (!File.Exists(options.SummaryFile))
        {
            errors.Add("REVIEW_SUMMARY.md de origem não encontrado");
        }
        else
        {
            entries["REVIEW_SUMMARY.md"] = Encoding.UTF8.GetBytes(sanitizer.Sanitize(File.ReadAllText(options.SummaryFile, Encoding.UTF8)));
        }

        // 4. Evidências
        var evidenceFiles = new List<string>();
        if (options.EvidenceDirectory is { } evidenceDir && Directory.Exists(evidenceDir))
        {
            CollectEvidence(Path.GetFullPath(evidenceDir), sanitizer, entries, exclusions, errors, evidenceFiles, options.MaxFileBytes);
        }
        else
        {
            warnings.Add("diretório de evidências ausente: pacote sem evidence/");
        }

        // 5. Alterações
        if (git.IsAvailable && options.BaseCommit is { } baseCommit)
        {
            if (!git.CommitExists(baseCommit))
            {
                errors.Add($"commit base {baseCommit} não existe no repositório");
            }
            else
            {
                entries["changes/diff.patch"] = Encoding.UTF8.GetBytes(git.Diff(baseCommit) ?? string.Empty);
                entries["changes/changed-files.txt"] = Encoding.UTF8.GetBytes(git.ChangedFiles(baseCommit) ?? string.Empty);
            }
        }
        else
        {
            entries["changes/changed-files.txt"] = Encoding.UTF8.GetBytes("Diff não disponível: git ausente ou commit base não informado.\n");
        }

        if (errors.Count > 0)
        {
            return new PackageResult(false, null, null, 0, exclusions, errors, warnings);
        }

        // 6. Exclusões, árvore e manifesto
        var exclusionText = new StringBuilder("# Exclusões aplicadas (caminhos relativos à raiz do projeto)\n");
        foreach (var exclusion in exclusions)
        {
            exclusionText.Append(exclusion.RelativePath).Append(" — ").Append(exclusion.Reason).Append('\n');
        }

        entries["REVIEW_EXCLUSIONS.txt"] = Encoding.UTF8.GetBytes(exclusionText.ToString());

        var treePaths = entries.Keys.Append("REVIEW_TREE.txt").Append("REVIEW_MANIFEST.json").Order(StringComparer.Ordinal).ToList();
        entries["REVIEW_TREE.txt"] = Encoding.UTF8.GetBytes(RenderTree(options.PackageName, treePaths));

        var testSummary = SummarizeTests(entries, evidenceFiles);
        var manifest = new ReviewManifest(
            SchemaVersion: 1,
            options.Phase,
            options.Revision,
            options.PackageName,
            ReadProjectVersion(root),
            options.CreatedUtc,
            commit,
            options.BaseCommit,
            dirty,
            [.. entries.Select(e => new ManifestFile(e.Key, e.Value.LongLength, Sha256Hex(e.Value)))],
            testSummary,
            ExcludedCategories,
            exclusions,
            ToolName);
        entries["REVIEW_MANIFEST.json"] = JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions);

        // 7. ZIP (arquivo parcial → verificação → nome final)
        Directory.CreateDirectory(outputDir);
        var partial = zipPath + ".partial";
        File.Delete(partial);
        WriteZip(partial, options.PackageName, entries, options.CreatedUtc);

        var size = new FileInfo(partial).Length;
        if (size > options.MaxZipBytes)
        {
            File.Delete(partial);
            return new PackageResult(false, null, null, 0, exclusions, [$"ZIP com {size} bytes excede o limite de {options.MaxZipBytes}; divisão em partes ainda não implementada — não omitir fontes"], warnings);
        }

        var verification = Verify(partial, options.PackageName, manifest);
        if (verification.Count > 0)
        {
            File.Delete(partial);
            return new PackageResult(false, null, null, 0, exclusions, verification, warnings);
        }

        File.Move(partial, zipPath, overwrite: false);
        var zipHash = Sha256Hex(File.ReadAllBytes(zipPath));
        File.WriteAllText(zipPath + ".sha256", $"{zipHash}  {Path.GetFileName(zipPath)}\n", new UTF8Encoding(false));

        return new PackageResult(true, zipPath, zipHash, entries.Count, exclusions, [], warnings);

        PackageResult Fail(string message) => new(false, null, null, 0, [], [message], warnings);
    }

    /// <summary>Reabre o ZIP e confere caminhos, conjunto de entradas e SHA-256 de cada arquivo.</summary>
    public static List<string> Verify(string zipPath, string packageName, ReviewManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var problems = new List<string>();
        var expected = manifest.Files.ToDictionary(f => f.Path, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var prefix = packageName + "/";

        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName;
            if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Contains('\\', StringComparison.Ordinal) ||
                name.Split('/').Any(s => s is ".." or "." || s.Length == 0) || Path.IsPathRooted(name))
            {
                problems.Add($"entrada com caminho inválido: {name}");
                continue;
            }

            var relative = name[prefix.Length..];
            if (!seen.Add(relative))
            {
                problems.Add($"entrada duplicada: {relative}");
                continue;
            }

            if (relative == "REVIEW_MANIFEST.json")
            {
                continue;
            }

            if (!expected.TryGetValue(relative, out var file))
            {
                problems.Add($"entrada fora do manifesto: {relative}");
                continue;
            }

            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            if (buffer.Length != file.Size || Sha256Hex(buffer.ToArray()) != file.Sha256)
            {
                problems.Add($"hash ou tamanho divergente: {relative}");
            }
        }

        foreach (var missing in expected.Keys.Where(k => !seen.Contains(k)))
        {
            problems.Add($"arquivo do manifesto ausente no ZIP: {missing}");
        }

        if (!seen.Contains("REVIEW_MANIFEST.json"))
        {
            problems.Add("REVIEW_MANIFEST.json ausente no ZIP");
        }

        return problems;
    }

    public static string Sha256Hex(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static void CollectEvidence(string evidenceRoot, EvidenceSanitizer sanitizer, SortedDictionary<string, byte[]> entries, List<Exclusion> exclusions, List<string> errors, List<string> evidenceFiles, long maxFileBytes)
    {
        foreach (var path in Directory.EnumerateFiles(evidenceRoot, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }).Order(StringComparer.Ordinal))
        {
            var info = new FileInfo(path);
            var relative = "evidence/" + SourceSelector.Relative(evidenceRoot, path);
            if (sanitizer.ContainsPersonalData(relative))
            {
                errors.Add($"nome de arquivo de evidência contém usuário, máquina ou caminho local: {sanitizer.Sanitize(relative)}");
                continue;
            }

            if (SourceSelector.IsReparsePoint(info) || (info.Directory is { } d && AnyReparseAncestor(d, evidenceRoot)))
            {
                exclusions.Add(new Exclusion(relative, "link simbólico/reparse point não é seguido"));
                continue;
            }

            if (!EvidenceExtensions.Contains(info.Extension))
            {
                exclusions.Add(new Exclusion(relative, $"extensão não permitida em evidências ({info.Extension})"));
                continue;
            }

            if (info.Length > maxFileBytes)
            {
                errors.Add($"{relative}: evidência maior que {maxFileBytes} bytes");
                continue;
            }

            if (info.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
            {
                entries[relative] = File.ReadAllBytes(path);
                evidenceFiles.Add(relative);
                continue;
            }

            var sanitized = sanitizer.Sanitize(File.ReadAllText(path, Encoding.UTF8));
            if (SecretScanner.FindSecret(sanitized) is { } finding)
            {
                errors.Add($"{relative}: {finding}");
                continue;
            }

            entries[relative] = Encoding.UTF8.GetBytes(sanitized);
            evidenceFiles.Add(relative);
        }
    }

    private static bool AnyReparseAncestor(DirectoryInfo dir, string stopAt)
    {
        for (var current = dir; current is not null && current.FullName.Length > stopAt.Length; current = current.Parent)
        {
            if (SourceSelector.IsReparsePoint(current))
            {
                return true;
            }
        }

        return false;
    }

    private static TestSummary SummarizeTests(SortedDictionary<string, byte[]> entries, List<string> evidenceFiles)
    {
        int total = 0, passed = 0, failed = 0, skipped = 0, other = 0;
        var sources = new List<string>();
        foreach (var path in evidenceFiles.Where(p => p.EndsWith(".ctrf.json", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using var doc = JsonDocument.Parse(entries[path]);
                var summary = doc.RootElement.GetProperty("results").GetProperty("summary");
                total += summary.GetProperty("tests").GetInt32();
                passed += summary.GetProperty("passed").GetInt32();
                failed += summary.GetProperty("failed").GetInt32();
                skipped += summary.GetProperty("skipped").GetInt32();
                other += (summary.TryGetProperty("pending", out var pending) ? pending.GetInt32() : 0) +
                         (summary.TryGetProperty("other", out var o) ? o.GetInt32() : 0);
                sources.Add(path);
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                sources.Add(path + " (ilegível)");
            }
        }

        var status = sources.Count == 0 ? "NOT_RUN" : failed > 0 || total == 0 ? "FAIL" : "PASS";
        return new TestSummary(status, total, passed, failed, skipped, other, sources);
    }

    private static string ReadProjectVersion(string root)
    {
        var props = Path.Combine(root, "Directory.Build.props");
        var match = VersionElement().Match(File.ReadAllText(props));
        return match.Success ? match.Groups[1].Value : "desconhecida";
    }

    private static string RenderTree(string packageName, IReadOnlyList<string> paths)
    {
        var sb = new StringBuilder(packageName).Append("/\n");
        var printedDirs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var parts = path.Split('/');
            for (var i = 0; i < parts.Length - 1; i++)
            {
                var dir = string.Join('/', parts[..(i + 1)]);
                if (printedDirs.Add(dir))
                {
                    sb.Append(new string(' ', (i + 1) * 2)).Append(parts[i]).Append("/\n");
                }
            }

            sb.Append(new string(' ', parts.Length * 2)).Append(parts[^1]).Append('\n');
        }

        return sb.ToString();
    }

    private static void WriteZip(string path, string packageName, SortedDictionary<string, byte[]> entries, DateTimeOffset timestamp)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach (var (relative, bytes) in entries)
        {
            var entry = archive.CreateEntry($"{packageName}/{relative}", CompressionLevel.Optimal);
            entry.LastWriteTime = timestamp;
            using var entryStream = entry.Open();
            entryStream.Write(bytes);
        }
    }
}
