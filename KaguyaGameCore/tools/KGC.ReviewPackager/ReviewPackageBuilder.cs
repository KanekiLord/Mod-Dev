using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml;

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
/// Monta o pacote de revisão (ADR 0009). Todos os canais — fontes, nomes de arquivo, resumo, diff, lista de
/// alterações, evidências e exclusões — passam pelos mesmos critérios de privacidade e segredo (KGC-001).
/// XML e JSON são redigidos estruturalmente e validados (KGC-002). Contagem e bytes agregados são limitados
/// durante a leitura, hashes são calculados por stream e a saída parcial é validada e removida em qualquer
/// falha (KGC-007). Nunca sobrescreve um pacote existente. Mensagens nunca ecoam conteúdo sensível.
/// </summary>
public static partial class ReviewPackageBuilder
{
    private const string ToolName = "KGC.ReviewPackager 2";
    private const string OmittedName = "<nome omitido: contém padrão sensível>";

    private static readonly HashSet<string> TextEvidence = new(StringComparer.OrdinalIgnoreCase) { ".log", ".txt", ".csv", ".md" };
    private static readonly HashSet<string> XmlEvidence = new(StringComparer.OrdinalIgnoreCase) { ".xml", ".trx" };
    private static readonly HashSet<string> JsonEvidence = new(StringComparer.OrdinalIgnoreCase) { ".json" };

    private static readonly IReadOnlyList<string> ExcludedCategories =
    [
        "ZIPs anteriores e arquivos compactados",
        ".git/, .vs/, .idea/, .vscode/",
        "bin/, obj/, TestResults/, artifacts/, packages/, node_modules/",
        "binários (.exe, .dll, .pdb, .nupkg)",
        "logs e relatórios fora de evidence/ (.log, .trx)",
        "dumps (.dmp, .mdmp) e journals (.journal)",
        "imagens (sem seleção explícita e controle de metadados)",
        "links simbólicos, junctions e reparse points (inclusive raízes e resumo)",
        "material criptográfico (.pfx, .p12, .pem, .key, .snk): bloqueia a geração",
        "segredos de alta confiança e dados pessoais em qualquer canal: bloqueiam a geração (diff: excluído com justificativa)",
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
        var context = new BuildContext(sanitizer, options);

        // 2. Fontes (nomes e conteúdo avaliados)
        var (sources, selectedExclusions, selectionErrors) = SourceSelector.Select(root, options.MaxFileBytes);
        context.Errors.AddRange(selectionErrors.Select(context.SafeText));
        foreach (var exclusion in selectedExclusions)
        {
            context.AddExclusion(exclusion.RelativePath, exclusion.Reason);
        }

        foreach (var file in sources)
        {
            if (!context.CheckName(file.RelativePath) || !context.TryReadBounded(file.FullPath, file.RelativePath, out var bytes))
            {
                continue;
            }

            var text = Encoding.UTF8.GetString(bytes);
            if (context.CheckContent(file.RelativePath, text, "fonte"))
            {
                context.Add(file.RelativePath, bytes);
            }
        }

        // 3. Resumo: precisa estar em docs/reviews/ do projeto, sem links, e passa pelos mesmos critérios
        AddSummary(root, options.SummaryFile, context);

        // 4. Evidências
        if (options.EvidenceDirectory is { } evidenceDir && Directory.Exists(evidenceDir))
        {
            CollectEvidence(root, Path.GetFullPath(evidenceDir), context);
        }
        else
        {
            warnings.Add("diretório de evidências ausente: pacote sem evidence/");
        }

        // 5. Alterações (diff e lista validados; se não validáveis, excluídos com justificativa)
        AddChanges(git, options.BaseCommit, context);

        if (context.Errors.Count > 0)
        {
            return new PackageResult(false, null, null, 0, context.Exclusions, context.Errors, warnings);
        }

        // 6. Exclusões, árvore e manifesto (entradas geradas também contam no orçamento)
        var exclusionText = new StringBuilder("# Exclusões aplicadas (caminhos relativos à raiz do projeto; nomes sensíveis omitidos)\n");
        foreach (var exclusion in context.Exclusions)
        {
            exclusionText.Append(exclusion.RelativePath).Append(" — ").Append(exclusion.Reason).Append('\n');
        }

        context.Add("REVIEW_EXCLUSIONS.txt", Encoding.UTF8.GetBytes(exclusionText.ToString()));
        var treePaths = context.Entries.Keys.Append("REVIEW_TREE.txt").Append("REVIEW_MANIFEST.json").Order(StringComparer.Ordinal).ToList();
        context.Add("REVIEW_TREE.txt", Encoding.UTF8.GetBytes(RenderTree(options.PackageName, treePaths)));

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
            [.. context.Entries.Select(e => new ManifestFile(e.Key, e.Value.LongLength, Sha256Hex(e.Value)))],
            context.TestSummary(),
            ExcludedCategories,
            context.Exclusions,
            ToolName);
        context.Add("REVIEW_MANIFEST.json", JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions));

        if (context.Errors.Count > 0)
        {
            return new PackageResult(false, null, null, 0, context.Exclusions, context.Errors, warnings);
        }

        // 7. Publicação: arquivo parcial → verificação → nome final. Qualquer falha remove a saída parcial.
        return Publish(zipPath, options, context, manifest, warnings);

        PackageResult Fail(string message) => new(false, null, null, 0, [], [message], warnings);
    }

    private static PackageResult Publish(string zipPath, PackagerOptions options, BuildContext context, ReviewManifest manifest, List<string> warnings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(zipPath)!);
        var partial = zipPath + ".partial";
        var hashPartial = zipPath + ".sha256.partial";
        var published = false;
        try
        {
            File.Delete(partial);
            File.Delete(hashPartial);
            WriteZip(partial, options.PackageName, context.Entries, options.CreatedUtc);

            var size = new FileInfo(partial).Length;
            if (size > options.MaxZipBytes)
            {
                return Failure([$"ZIP com {size} bytes excede o limite de {options.MaxZipBytes}; divisão em partes ainda não implementada — não omitir fontes"]);
            }

            var verification = Verify(partial, options.PackageName, manifest);
            if (verification.Count > 0)
            {
                return Failure(verification);
            }

            string zipHash;
            using (var stream = File.OpenRead(partial))
            {
                zipHash = Convert.ToHexStringLower(SHA256.HashData(stream));
            }

            File.WriteAllText(hashPartial, $"{zipHash}  {Path.GetFileName(zipPath)}\n", new UTF8Encoding(false));
            File.Move(partial, zipPath, overwrite: false);
            File.Move(hashPartial, zipPath + ".sha256", overwrite: false);
            published = true;
            return new PackageResult(true, zipPath, zipHash, context.Entries.Count, context.Exclusions, [], warnings);
        }
        finally
        {
            File.Delete(partial);
            File.Delete(hashPartial);
            if (!published && File.Exists(zipPath) && !File.Exists(zipPath + ".sha256"))
            {
                File.Delete(zipPath); // ZIP sem hash externo não é entrega válida
            }
        }

        PackageResult Failure(IReadOnlyList<string> errors) => new(false, null, null, 0, context.Exclusions, errors, warnings);
    }

    /// <summary>Reabre o ZIP e confere caminhos, conjunto de entradas, tamanho e SHA-256 (por stream) de cada arquivo.</summary>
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
                problems.Add("entrada com caminho inválido no ZIP");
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

            using var stream = new CountingStream(entry.Open());
            var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
            if (stream.BytesRead != file.Size || hash != file.Sha256)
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

    /// <summary>Decodifica UTF-8 removendo o BOM (Windows PowerShell 5.1 e XDocument gravam BOM por padrão).</summary>
    internal static string DecodeUtf8(byte[] bytes) =>
        bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3) : Encoding.UTF8.GetString(bytes);

    private static void AddSummary(string root, string summaryFile, BuildContext context)
    {
        var summary = Path.GetFullPath(summaryFile);
        var reviewsRoot = Path.Combine(root, "docs", "reviews") + Path.DirectorySeparatorChar;
        if (!summary.StartsWith(reviewsRoot, StringComparison.Ordinal) || !File.Exists(summary))
        {
            context.Errors.Add("REVIEW_SUMMARY.md de origem precisa existir dentro de docs/reviews/ do projeto");
            return;
        }

        if (HasReparseBetween(root, summary))
        {
            context.Errors.Add("REVIEW_SUMMARY.md de origem (ou um diretório no caminho) é link/reparse point");
            return;
        }

        if (context.TryReadBounded(summary, "REVIEW_SUMMARY.md", out var bytes) &&
            context.CheckContent("REVIEW_SUMMARY.md", Encoding.UTF8.GetString(bytes), "resumo"))
        {
            context.Add("REVIEW_SUMMARY.md", bytes);
        }
    }

    private static void CollectEvidence(string projectRoot, string evidenceRoot, BuildContext context)
    {
        var rootInfo = new DirectoryInfo(evidenceRoot);
        if (SourceSelector.IsReparsePoint(rootInfo) ||
            (evidenceRoot.StartsWith(projectRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal) && HasReparseBetween(projectRoot, evidenceRoot)))
        {
            context.Errors.Add("diretório de evidências (ou um diretório no caminho) é link/reparse point");
            return;
        }

        var junit = new Dictionary<string, string>(StringComparer.Ordinal);
        var ctrf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(evidenceRoot, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }).Order(StringComparer.Ordinal))
        {
            var info = new FileInfo(path);
            var relative = "evidence/" + SourceSelector.Relative(evidenceRoot, path);
            if (SourceSelector.IsReparsePoint(info) || HasReparseBetween(evidenceRoot, path))
            {
                context.AddExclusion(relative, "link simbólico/reparse point não é seguido");
                continue;
            }

            if (SourceSelector.ImageExtensions.Contains(info.Extension))
            {
                context.AddExclusion(relative, "imagem não selecionada (seleção explícita e controle de metadados não implementados)");
                continue;
            }

            var kind = TextEvidence.Contains(info.Extension) ? "text" : XmlEvidence.Contains(info.Extension) ? "xml" : JsonEvidence.Contains(info.Extension) ? "json" : null;
            if (kind is null)
            {
                context.AddExclusion(relative, $"extensão não permitida em evidências ({info.Extension})");
                continue;
            }

            if (!context.CheckName(relative) || !context.TryReadBounded(path, relative, out var raw))
            {
                continue;
            }

            var text = DecodeUtf8(raw);
            string sanitized;
            string? error = null;
            switch (kind)
            {
                case "xml" when StructuredRedactor.TryRedactXml(text, context.Sanitizer.Sanitize, out var xml, out error):
                    sanitized = xml;
                    break;
                case "json" when StructuredRedactor.TryRedactJson(text, context.Sanitizer.Sanitize, out var json, out error):
                    sanitized = json;
                    break;
                case "text":
                    sanitized = context.Sanitizer.Sanitize(text);
                    break;
                default:
                    context.Errors.Add($"{relative}: {error}; evidência inválida impede a publicação");
                    continue;
            }

            if (!context.CheckContent(relative, sanitized, "evidência", allowSanitizedMarkers: true))
            {
                continue;
            }

            context.Add(relative, Encoding.UTF8.GetBytes(sanitized));
            var directory = relative[..relative.LastIndexOf('/')];
            if (relative.EndsWith(".junit.xml", StringComparison.OrdinalIgnoreCase))
            {
                junit[directory] = sanitized;
            }
            else if (relative.EndsWith(".ctrf.json", StringComparison.OrdinalIgnoreCase))
            {
                ctrf[directory] = sanitized;
                context.CtrfReports.Add((relative, sanitized));
            }
        }

        // JUnit e CTRF da mesma execução precisam relatar as mesmas contagens (KGC-002).
        foreach (var (directory, junitText) in junit)
        {
            if (ctrf.TryGetValue(directory, out var ctrfText) && !CountsMatch(junitText, ctrfText, out var detail))
            {
                context.Errors.Add($"{directory}: contagens JUnit e CTRF divergem ({detail})");
            }
        }
    }

    private static bool CountsMatch(string junitXml, string ctrfJson, out string detail)
    {
        try
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(new StringReader(junitXml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            {
                doc.Load(reader);
            }

            var rootNode = doc.DocumentElement!;
            int Attr(XmlNode node, string name) => int.TryParse(node.Attributes?[name]?.Value, out var v) ? v : 0;
            var suites = rootNode.Name == "testsuites" ? rootNode.SelectNodes("testsuite")!.Cast<XmlNode>().ToList() : [rootNode];
            var jTests = rootNode.Name == "testsuites" ? Attr(rootNode, "tests") : suites.Sum(s => Attr(s, "tests"));
            var jFailed = suites.Sum(s => Attr(s, "failures") + Attr(s, "errors"));
            var jSkipped = suites.Sum(s => Attr(s, "skipped"));

            using var json = JsonDocument.Parse(ctrfJson);
            var summary = json.RootElement.GetProperty("results").GetProperty("summary");
            var cTests = summary.GetProperty("tests").GetInt32();
            var cFailed = summary.GetProperty("failed").GetInt32();
            var cSkipped = summary.GetProperty("skipped").GetInt32();

            detail = $"JUnit {jTests}/{jFailed}/{jSkipped} × CTRF {cTests}/{cFailed}/{cSkipped} (total/falhas/ignorados)";
            return jTests == cTests && jFailed == cFailed && jSkipped == cSkipped;
        }
        catch (Exception ex) when (ex is XmlException or JsonException or KeyNotFoundException or InvalidOperationException or System.Xml.XPath.XPathException)
        {
            detail = "relatório ilegível";
            return false;
        }
    }

    private static void AddChanges(GitInfo git, string? baseCommit, BuildContext context)
    {
        if (!git.IsAvailable || baseCommit is null)
        {
            context.Add("changes/changed-files.txt", Encoding.UTF8.GetBytes("Diff não disponível: git ausente ou commit base não informado. O manifesto por hash é a referência.\n"));
            return;
        }

        if (!git.CommitExists(baseCommit))
        {
            context.Errors.Add($"commit base {baseCommit} não existe no repositório");
            return;
        }

        var pathspecs = SourceSelector.AllowedDirectories.Concat(SourceSelector.AllowedRootFiles).ToList();
        var names = git.ChangedNames(baseCommit, pathspecs);
        var diff = git.Diff(baseCommit, pathspecs);
        var changed = git.ChangedFiles(baseCommit, pathspecs);
        var reasons = new List<string>();

        if (names is null || diff is null || changed is null)
        {
            reasons.Add("git não produziu diff/lista de alterações");
        }
        else
        {
            if (names.Any(n => !SourceSelector.IsAllowedRelativePath(n)))
            {
                reasons.Add("o histórico toca caminho fora da allowlist ou com extensão excluída");
            }

            if (names.Any(n => SecretScanner.FindSecret(n) is not null || context.Sanitizer.ContainsPersonalData(n)))
            {
                reasons.Add("nome de arquivo do histórico contém padrão sensível");
            }

            if (SecretScanner.FindSecret(diff) is { } finding)
            {
                reasons.Add($"diff contém {finding} (linha adicionada ou removida)");
            }

            if (context.Sanitizer.ContainsPersonalData(diff))
            {
                reasons.Add("diff contém caminho local, usuário, máquina ou e-mail");
            }
        }

        if (reasons.Count > 0)
        {
            var note = "# changes/ excluído\n\nO diff e a lista de alterações não passaram na validação de privacidade e não foram incluídos.\n" +
                       "A referência de conteúdo é o manifesto por hash (REVIEW_MANIFEST.json).\n\nMotivos (sem conteúdo):\n" +
                       string.Concat(reasons.Distinct().Select(r => $"- {r}\n"));
            context.AddExclusion("changes/diff.patch", "falhou na validação de privacidade (ver changes/DIFF_EXCLUDED.md)");
            context.AddExclusion("changes/changed-files.txt", "falhou na validação de privacidade (ver changes/DIFF_EXCLUDED.md)");
            context.Add("changes/DIFF_EXCLUDED.md", Encoding.UTF8.GetBytes(note));
            return;
        }

        context.Add("changes/diff.patch", Encoding.UTF8.GetBytes(diff!));
        context.Add("changes/changed-files.txt", Encoding.UTF8.GetBytes(changed!));
    }

    private static bool HasReparseBetween(string ancestor, string path)
    {
        var stop = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ancestor));
        var current = Path.GetDirectoryName(Path.GetFullPath(path));
        if (SourceSelector.IsReparsePoint(new FileInfo(path)))
        {
            return true;
        }

        while (current is not null && current.Length > stop.Length && current.StartsWith(stop, StringComparison.Ordinal))
        {
            if (SourceSelector.IsReparsePoint(new DirectoryInfo(current)))
            {
                return true;
            }

            current = Path.GetDirectoryName(current);
        }

        return false;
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

    /// <summary>Estado de uma geração: entradas, orçamento agregado, erros e exclusões já sanitizados.</summary>
    private sealed class BuildContext(EvidenceSanitizer sanitizer, PackagerOptions options)
    {
        private long _bytes;
        private bool _budgetExceeded;

        public EvidenceSanitizer Sanitizer { get; } = sanitizer;

        public SortedDictionary<string, byte[]> Entries { get; } = new(StringComparer.Ordinal);

        public List<string> Errors { get; } = [];

        public List<Exclusion> Exclusions { get; } = [];

        public List<(string Path, string Content)> CtrfReports { get; } = [];

        /// <summary>Nome seguro para mensagens e listas: omitido se contiver segredo; sanitizado se contiver dado pessoal.</summary>
        public string SafeText(string text) => SecretScanner.FindSecret(text) is not null ? OmittedName : Sanitizer.Sanitize(text);

        public void AddExclusion(string relative, string reason) => Exclusions.Add(new Exclusion(SafeText(relative), reason));

        public bool CheckName(string relative)
        {
            if (SecretScanner.FindSecret(relative) is not null || Sanitizer.ContainsPersonalData(relative))
            {
                Errors.Add($"{SafeText(relative)}: nome de arquivo contém segredo, usuário, máquina, caminho local ou e-mail");
                return false;
            }

            return true;
        }

        public bool CheckContent(string relative, string text, string channel, bool allowSanitizedMarkers = false)
        {
            if (SecretScanner.FindSecret(text) is { } finding)
            {
                Errors.Add($"{SafeText(relative)} ({channel}): {finding}");
                return false;
            }

            if (!allowSanitizedMarkers && Sanitizer.ContainsPersonalData(text))
            {
                Errors.Add($"{SafeText(relative)} ({channel}): contém caminho local, usuário, máquina ou e-mail; corrija a origem (fontes e resumo não são redigidos automaticamente)");
                return false;
            }

            if (allowSanitizedMarkers && Sanitizer.ContainsPersonalData(text))
            {
                Errors.Add($"{SafeText(relative)} ({channel}): dado pessoal persiste após a sanitização");
                return false;
            }

            return true;
        }

        /// <summary>Lê um arquivo respeitando o limite por arquivo e o orçamento agregado, ANTES de carregar o conteúdo.</summary>
        public bool TryReadBounded(string fullPath, string relative, out byte[] bytes)
        {
            bytes = [];
            if (_budgetExceeded)
            {
                return false;
            }

            var length = new FileInfo(fullPath).Length;
            if (length > options.MaxFileBytes)
            {
                Errors.Add($"{SafeText(relative)}: arquivo maior que {options.MaxFileBytes} bytes");
                return false;
            }

            if (_bytes + length > options.MaxTotalBytes || Entries.Count + 1 > options.MaxTotalFiles)
            {
                // Rejeitado antes de carregar o conteúdo (KGC-007).
                ExceedBudget($"leitura interrompida: limite agregado de {options.MaxTotalFiles} arquivos / {options.MaxTotalBytes} bytes seria excedido");
                return false;
            }

            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.SequentialScan);
            using var buffer = new MemoryStream((int)length);
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (buffer.Length + read > options.MaxFileBytes)
                {
                    Errors.Add($"{SafeText(relative)}: arquivo cresceu durante a leitura além do limite");
                    return false;
                }

                buffer.Write(chunk, 0, read);
            }

            bytes = buffer.ToArray();
            return true;
        }

        public void Add(string relative, byte[] bytes)
        {
            if (_budgetExceeded)
            {
                return;
            }

            if (!Entries.ContainsKey(relative) && Entries.Count + 1 > options.MaxTotalFiles)
            {
                ExceedBudget($"pacote excede o limite agregado de {options.MaxTotalFiles} arquivos");
                return;
            }

            var previous = Entries.TryGetValue(relative, out var old) ? old.LongLength : 0;
            if (_bytes - previous + bytes.LongLength > options.MaxTotalBytes)
            {
                ExceedBudget($"pacote excede o limite agregado de {options.MaxTotalBytes} bytes");
                return;
            }

            _bytes += bytes.LongLength - previous;
            Entries[relative] = bytes;
        }

        public TestSummary TestSummary()
        {
            int total = 0, passed = 0, failed = 0, skipped = 0, other = 0;
            var sources = new List<string>();
            foreach (var (path, content) in CtrfReports)
            {
                try
                {
                    using var doc = JsonDocument.Parse(content);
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

        private void ExceedBudget(string message)
        {
            if (!_budgetExceeded)
            {
                _budgetExceeded = true;
                Errors.Add(message);
            }
        }
    }

    /// <summary>Stream somente leitura que conta os bytes lidos (verificação sem carregar a entrada inteira).</summary>
    private sealed class CountingStream(Stream inner) : Stream
    {
        public long BytesRead { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => BytesRead; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            BytesRead += read;
            return read;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
