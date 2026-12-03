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
/// Monta o pacote de revisão (ADR 0009). Todos os canais — fontes, nomes de arquivo, resumo, diff, lista de
/// alterações, evidências e exclusões — passam pelos mesmos critérios de privacidade e segredo (KGC-001).
/// XML e JSON são redigidos estruturalmente e validados (KGC-002). Contagem e bytes agregados são limitados
/// durante a leitura, hashes são calculados por stream e a saída parcial é validada e removida em qualquer
/// falha (KGC-007). Nunca sobrescreve um pacote existente. Mensagens nunca ecoam conteúdo sensível.
/// </summary>
public static partial class ReviewPackageBuilder
{
    private const string ToolName = "KGC.ReviewPackager 4";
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
        "links simbólicos (inclusive versionados), junctions nativas e reparse points; raízes ou ancestrais vinculados bloqueiam a geração",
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
        var outputDir = Path.GetFullPath(options.OutputDirectory);
        var evidenceDir = options.EvidenceDirectory is null ? null : Path.GetFullPath(options.EvidenceDirectory);

        // Raízes e ancestrais autorizados: nenhum componente vinculado (KGC-009).
        foreach (var (label, path) in new[] { ("raiz do projeto", root), ("destino", outputDir), ("evidências", evidenceDir) })
        {
            if (path is not null && PathGuard.FindLinkedComponent(path) is { } linked)
            {
                return Fail($"{label}: o caminho ou um ancestral é {PathGuard.Describe(linked.Kind)}; informe o caminho canônico");
            }
        }

        if (!File.Exists(Path.Combine(root, "KaguyaGameCore.sln")))
        {
            return Fail("a raiz informada não contém KaguyaGameCore.sln");
        }

        Directory.CreateDirectory(outputDir);
        using var destination = Publication.TryAcquire(outputDir);
        if (destination is null)
        {
            return Fail("outra geração está em andamento para este destino; execução concorrente recusada");
        }

        options.StepHook?.Invoke(PublishStep.LockAcquired);
        var inspection = Publication.Inspect(outputDir, options.PackageName);
        if (inspection.State != PublicationState.Absent)
        {
            return Fail($"{options.PackageName}: estado {inspection.State} ({inspection.Detail}); revisões são imutáveis — use nova revisão");
        }

        if (inspection.ForeignPartials.Count > 0)
        {
            warnings.Add($"{inspection.ForeignPartials.Count} parcial(is) de outra execução preservado(s) no destino");
        }

        // 1. Git (somente leitura, limitado)
        var git = new GitInfo(options.GitExecutable, root, options.GitTimeout);
        string? commit = null, repoRoot = null;
        bool? dirty = null;
        if (git.IsAvailable)
        {
            commit = git.HeadCommit();
            repoRoot = git.RepositoryRoot();
            dirty = git.IsDirty(options.GitMaxOutputBytes);
            if (commit is null || dirty is null)
            {
                return Fail("git não respondeu dentro dos limites (commit/estado da árvore)");
            }

            if (dirty == true && !options.AllowDirty)
            {
                return Fail("há alterações não commitadas sob a raiz do projeto; faça commit antes de empacotar (ou use --allow-dirty, registrado no manifesto)");
            }

            if (dirty == true)
            {
                warnings.Add("árvore com alterações não commitadas: o pacote contém o COMMIT (snapshot), não a árvore de trabalho");
            }
        }
        else if (options.RequireGitSnapshot)
        {
            return Fail("snapshot verificável exigido, mas o git está indisponível");
        }
        else
        {
            warnings.Add("git indisponível: fontes lidas do sistema de arquivos (snapshot não verificável), commit=null, sem diff");
        }

        sanitizer ??= EvidenceSanitizer.ForCurrentEnvironment(root, repoRoot);
        var context = new BuildContext(sanitizer, options);

        // 2. Fontes a partir do snapshot (commit) ou do sistema de arquivos
        var snapshot = commit is not null
            ? SourceSnapshot.FromGit(git, commit, options, context.Remaining)
            : SourceSnapshot.FromFilesystem(root, options);
        context.Errors.AddRange(snapshot.Errors.Select(context.SafeText));
        foreach (var exclusion in snapshot.Exclusions)
        {
            context.AddExclusion(exclusion.RelativePath, exclusion.Reason);
        }

        foreach (var file in snapshot.Files)
        {
            if (!context.CheckName(file.RelativePath) || !context.TryRead(file, out var bytes))
            {
                continue;
            }

            if (context.CheckContent(file.RelativePath, Encoding.UTF8.GetString(bytes), "fonte"))
            {
                context.Add(file.RelativePath, bytes);
            }
        }

        // Arquivo obrigatório ausente OU excluído (por exemplo, link) impede a geração (KGC-009).
        foreach (var required in SourceSelector.RequiredRootFiles.Where(r => !context.Entries.ContainsKey(r)))
        {
            context.Errors.Add($"arquivo obrigatório ausente, excluído ou inválido no snapshot: {required}");
        }

        // 3. Resumo: entrada validada do snapshot em docs/reviews/
        AddSummary(root, options.SummaryFile, context);

        // 4. Evidências
        if (evidenceDir is not null && Directory.Exists(evidenceDir))
        {
            CollectEvidence(evidenceDir, context);
        }
        else
        {
            warnings.Add("diretório de evidências ausente: pacote sem evidence/");
        }

        // 5. Relatórios de teste: cada documento validado antes da agregação (KGC-011)
        var (pairs, reportErrors) = TestReportValidator.Validate(context.Reports, options.PlannedAbsentReportFormats);
        context.Errors.AddRange(reportErrors);

        // 6. Alterações (git limitado; se não validável, excluídas com justificativa)
        AddChanges(git, options.BaseCommit, commit, context);

        if (context.Errors.Count > 0)
        {
            return new PackageResult(false, null, null, 0, context.Exclusions, context.Errors, warnings);
        }

        // 7. Exclusões, árvore e manifesto (entradas geradas também contam no orçamento)
        var exclusionText = new StringBuilder("# Exclusões aplicadas (caminhos relativos à raiz do projeto; nomes sensíveis omitidos)\n");
        foreach (var exclusion in context.Exclusions)
        {
            exclusionText.Append(exclusion.RelativePath).Append(" — ").Append(exclusion.Reason).Append('\n');
        }

        context.Add("REVIEW_EXCLUSIONS.txt", Encoding.UTF8.GetBytes(exclusionText.ToString()));
        var treePaths = context.Entries.Keys.Append("REVIEW_TREE.txt").Append("REVIEW_MANIFEST.json").Order(StringComparer.Ordinal).ToList();
        context.Add("REVIEW_TREE.txt", Encoding.UTF8.GetBytes(RenderTree(options.PackageName, treePaths)));

        var manifest = new ReviewManifest(
            SchemaVersion: 2,
            options.Phase,
            options.Revision,
            options.PackageName,
            ReadProjectVersion(context),
            options.CreatedUtc,
            commit,
            options.BaseCommit,
            dirty,
            snapshot.Kind,
            [.. context.Entries.Select(e => new ManifestFile(e.Key, e.Value.LongLength, Sha256Hex(e.Value)))],
            TestReportValidator.Summarize(pairs, reportErrors),
            new TestReportsSection(["ctrf", "junit"], options.PlannedAbsentReportFormats, pairs),
            context.EvidenceSources,
            ExcludedCategories,
            context.Exclusions,
            ToolName);
        context.Add("REVIEW_MANIFEST.json", JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions));

        if (context.Errors.Count > 0)
        {
            return new PackageResult(false, null, null, 0, context.Exclusions, context.Errors, warnings);
        }

        // 8. Publicação serializada no destino (KGC-010)
        return Publish(outputDir, options, context, manifest, warnings);

        PackageResult Fail(string message) => new(false, null, null, 0, [], [message], warnings);
    }

    private static PackageResult Publish(string outputDir, PackagerOptions options, BuildContext context, ReviewManifest manifest, List<string> warnings)
    {
        var name = options.PackageName;
        var zipPath = Publication.ZipPath(outputDir, name);
        var sidecar = Publication.SidecarPath(outputDir, name);
        var marker = Publication.MarkerPath(outputDir, name);
        var runId = Guid.NewGuid().ToString("N")[..12];
        var zipPartial = $"{zipPath}.{runId}.partial";
        var hashPartial = $"{sidecar}.{runId}.partial";
        var owned = new List<string>();
        var markerOwned = false;
        var zipRenamed = false;
        var crashed = false;
        try
        {
            owned.Add(zipPartial);
            WriteZip(zipPartial, name, context.Entries, options.CreatedUtc);
            options.StepHook?.Invoke(PublishStep.ZipPartialWritten);

            var size = new FileInfo(zipPartial).Length;
            if (size > options.MaxZipBytes)
            {
                return Failure([$"ZIP com {size} bytes excede o limite de {options.MaxZipBytes}; divisão em partes ainda não implementada — não omitir fontes"]);
            }

            var verification = Verify(zipPartial, name, manifest);
            if (verification.Count > 0)
            {
                return Failure(verification);
            }

            options.StepHook?.Invoke(PublishStep.Verified);
            string zipHash;
            using (var stream = File.OpenRead(zipPartial))
            {
                zipHash = Convert.ToHexStringLower(SHA256.HashData(stream));
            }

            owned.Add(hashPartial);
            using (var writer = new FileStream(hashPartial, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                writer.Write(new UTF8Encoding(false).GetBytes($"{zipHash}  {Path.GetFileName(zipPath)}\n"));
            }

            options.StepHook?.Invoke(PublishStep.HashPartialWritten);
            using (var writer = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                writer.Write(new UTF8Encoding(false).GetBytes($"{{\"runId\":\"{runId}\",\"sha256\":\"{zipHash}\"}}\n"));
            }

            markerOwned = true;
            options.StepHook?.Invoke(PublishStep.MarkerWritten);

            File.Move(zipPartial, zipPath, overwrite: false); // ponto sem retorno
            owned.Remove(zipPartial);
            zipRenamed = true;
            options.StepHook?.Invoke(PublishStep.ZipRenamed);

            File.Move(hashPartial, sidecar, overwrite: false);
            owned.Remove(hashPartial);
            options.StepHook?.Invoke(PublishStep.HashRenamed);

            File.Delete(marker);
            markerOwned = false;
            options.StepHook?.Invoke(PublishStep.Completed);
            return new PackageResult(true, zipPath, zipHash, context.Entries.Count, context.Exclusions, [], warnings);
        }
        catch (SimulatedCrashException)
        {
            crashed = true;
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Failure([$"falha de E/S na publicação ({ex.GetType().Name}); estado no destino: {(zipRenamed ? "Incomplete (marcador mantido)" : "inalterado")}"]);
        }
        finally
        {
            if (!crashed)
            {
                foreach (var file in owned)
                {
                    File.Delete(file); // somente arquivos criados por esta execução
                }

                if (markerOwned && !zipRenamed)
                {
                    File.Delete(marker);
                }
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
        // O resumo é uma entrada JÁ VALIDADA do snapshot (commit ou leitura verificada), dentro de docs/reviews/.
        var full = Path.GetFullPath(summaryFile);
        var relative = Path.GetRelativePath(root, full).Replace(Path.DirectorySeparatorChar, '/');
        if (!relative.StartsWith("docs/reviews/", StringComparison.Ordinal) || relative.Split('/').Contains(".."))
        {
            context.Errors.Add("REVIEW_SUMMARY.md de origem precisa estar dentro de docs/reviews/ do projeto");
            return;
        }

        if (!context.Entries.TryGetValue(relative, out var bytes))
        {
            context.Errors.Add("REVIEW_SUMMARY.md de origem ausente do snapshot, excluído (por exemplo, link) ou inválido");
            return;
        }

        context.Add("REVIEW_SUMMARY.md", bytes);
    }

    private static void CollectEvidence(string evidenceRoot, BuildContext context)
    {
        var counter = 0;
        Walk(new DirectoryInfo(evidenceRoot));

        void Walk(DirectoryInfo directory)
        {
            List<FileSystemInfo> entries;
            try
            {
                // Limite aplicado durante a enumeração, antes de materializar/ordenar o diretório (KGC-017).
                var (taken, exceeded) = BoundedEnumeration.Take(directory, Math.Max(0, context.Options.MaxEnumeratedEntries - counter));
                if (exceeded)
                {
                    counter = context.Options.MaxEnumeratedEntries + 1;
                    context.Errors.Add($"enumeração de evidências interrompida: mais de {context.Options.MaxEnumeratedEntries} itens");
                    return;
                }

                entries = taken;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                context.Errors.Add($"não foi possível listar evidências ({ex.GetType().Name})");
                return;
            }

            foreach (var entry in entries)
            {
                if (++counter > context.Options.MaxEnumeratedEntries)
                {
                    context.Errors.Add($"enumeração de evidências interrompida: mais de {context.Options.MaxEnumeratedEntries} itens");
                    return;
                }

                var relative = "evidence/" + SourceSelector.Relative(evidenceRoot, entry.FullName);
                var kind = PathGuard.Classify(entry);
                if (kind != ReparseKind.None)
                {
                    context.AddExclusion(relative, $"{PathGuard.Describe(kind)} não é seguido");
                    continue; // verificação feita ANTES de descer
                }

                if (entry is DirectoryInfo sub)
                {
                    Walk(sub);
                    if (context.Errors.Count > 0 && counter > context.Options.MaxEnumeratedEntries)
                    {
                        return;
                    }
                }
                else if (entry is FileInfo file)
                {
                    AddEvidenceFile(file, relative, context);
                }
            }
        }
    }

    private static void AddEvidenceFile(FileInfo file, string relative, BuildContext context)
    {
        if (SourceSelector.ImageExtensions.Contains(file.Extension))
        {
            context.AddExclusion(relative, "imagem não selecionada (seleção explícita e controle de metadados não implementados)");
            return;
        }

        var kind = TextEvidence.Contains(file.Extension) ? "text" : XmlEvidence.Contains(file.Extension) ? "xml" : JsonEvidence.Contains(file.Extension) ? "json" : null;
        if (kind is null)
        {
            context.AddExclusion(relative, $"extensão não permitida em evidências ({file.Extension})");
            return;
        }

        if (!context.CheckName(relative) || !context.TryRead(new SnapshotFile(relative, file.Length, limit => SourceSnapshot.ReadChecked(file.FullName, limit)), out var raw))
        {
            return;
        }

        // KGC-016: o conteúdo publicado deriva de UMA leitura (deny-write no Windows); o hash dos bytes brutos lidos fica
        // no manifesto para o proprietário conferir contra a evidência local.
        context.EvidenceSources.Add(new EvidenceSource(relative, raw.LongLength, Sha256Hex(raw)));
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
                context.Errors.Add($"{context.SafeText(relative)}: {error}; evidência inválida impede a publicação");
                return;
        }

        if (!context.CheckContent(relative, sanitized, "evidência", allowSanitizedMarkers: true))
        {
            return;
        }

        context.Add(relative, Encoding.UTF8.GetBytes(sanitized));
        if (TestReportValidator.IsReport(relative))
        {
            context.Reports.Add((relative, sanitized));
        }
    }

    private static void AddChanges(GitInfo git, string? baseCommit, string? commit, BuildContext context)
    {
        if (commit is null || baseCommit is null)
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
        var reasons = new List<string>();
        var names = git.ChangedNames(baseCommit, commit, pathspecs, context.GitLimit());
        var diff = names.Ok ? git.Diff(baseCommit, commit, pathspecs, context.GitLimit()) : names;
        var changed = diff.Ok ? git.ChangedFiles(baseCommit, commit, pathspecs, context.GitLimit()) : diff;

        if (!names.Ok || !diff.Ok || !changed.Ok)
        {
            // saída acima do limite, prazo expirado ou erro do git: diagnóstico explícito, protocolo preservado (KGC-013)
            reasons.Add($"saída do git não utilizável: {(!names.Ok ? names : !diff.Ok ? diff : changed).Diagnostic}");
        }
        else
        {
            var nameList = names.Text.Split('\0', StringSplitOptions.RemoveEmptyEntries);
            if (nameList.Any(n => !SourceSelector.IsAllowedRelativePath(n)))
            {
                reasons.Add("o histórico toca caminho fora da allowlist ou com extensão excluída");
            }

            if (nameList.Any(n => SecretScanner.FindSecret(n) is not null || context.Sanitizer.ContainsPersonalData(n)))
            {
                reasons.Add("nome de arquivo do histórico contém padrão sensível");
            }

            if (SecretScanner.FindSecret(diff.Text) is { } finding)
            {
                reasons.Add($"diff contém {finding} (linha adicionada ou removida)");
            }

            if (context.Sanitizer.ContainsPersonalData(diff.Text))
            {
                reasons.Add("diff contém caminho local, usuário, máquina ou e-mail");
            }
        }

        if (reasons.Count > 0)
        {
            var note = "# changes/ excluído\n\nO diff e a lista de alterações não passaram na validação e não foram incluídos.\n" +
                       "A referência de conteúdo é o manifesto por hash (REVIEW_MANIFEST.json) do snapshot do commit.\n\nMotivos (sem conteúdo):\n" +
                       string.Concat(reasons.Distinct().Select(r => $"- {r}\n"));
            context.AddExclusion("changes/diff.patch", "não validável (ver changes/DIFF_EXCLUDED.md)");
            context.AddExclusion("changes/changed-files.txt", "não validável (ver changes/DIFF_EXCLUDED.md)");
            context.Add("changes/DIFF_EXCLUDED.md", Encoding.UTF8.GetBytes(note));
            return;
        }

        context.Add("changes/diff.patch", diff.Bytes);
        context.Add("changes/changed-files.txt", changed.Bytes);
    }

    /// <summary>Versão lida SOMENTE da entrada validada do snapshot (KGC-009), nunca do disco.</summary>
    private static string ReadProjectVersion(BuildContext context)
    {
        if (!context.Entries.TryGetValue("Directory.Build.props", out var props))
        {
            context.Errors.Add("Directory.Build.props ausente do snapshot validado");
            return "desconhecida";
        }

        var match = VersionElement().Match(Encoding.UTF8.GetString(props));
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
    private sealed class BuildContext(EvidenceSanitizer sanitizer, PackagerOptions packagerOptions)
    {
        private readonly PackagerOptions options = packagerOptions;
        private long _bytes;
        private bool _budgetExceeded;

        public EvidenceSanitizer Sanitizer { get; } = sanitizer;

        public PackagerOptions Options => options;

        public SortedDictionary<string, byte[]> Entries { get; } = new(StringComparer.Ordinal);

        public List<string> Errors { get; } = [];

        public List<Exclusion> Exclusions { get; } = [];

        public List<(string Path, string Content)> Reports { get; } = [];

        public List<EvidenceSource> EvidenceSources { get; } = [];

        /// <summary>Bytes ainda disponíveis no orçamento agregado.</summary>
        public long Remaining() => Math.Max(0, options.MaxTotalBytes - _bytes);

        /// <summary>Menor limite restante para uma saída do git (KGC-013).</summary>
        public long GitLimit() => Math.Min(options.GitMaxOutputBytes, Remaining());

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

            if (Sanitizer.ContainsPersonalData(text))
            {
                Errors.Add(allowSanitizedMarkers
                    ? $"{SafeText(relative)} ({channel}): dado pessoal persiste após a sanitização"
                    : $"{SafeText(relative)} ({channel}): contém caminho local, usuário, máquina ou e-mail; corrija a origem (fontes e resumo não são redigidos automaticamente)");
                return false;
            }

            return true;
        }

        /// <summary>Lê respeitando o limite por arquivo e o orçamento agregado; o leitor recebe o MENOR limite restante.</summary>
        public bool TryRead(SnapshotFile file, out byte[] bytes)
        {
            bytes = [];
            if (_budgetExceeded)
            {
                return false;
            }

            if (file.Size > options.MaxFileBytes)
            {
                Errors.Add($"{SafeText(file.RelativePath)}: arquivo maior que {options.MaxFileBytes} bytes");
                return false;
            }

            if (_bytes + file.Size > options.MaxTotalBytes || Entries.Count + 1 > options.MaxTotalFiles)
            {
                // Rejeitado antes de carregar o conteúdo (KGC-007).
                ExceedBudget($"leitura interrompida: limite agregado de {options.MaxTotalFiles} arquivos / {options.MaxTotalBytes} bytes seria excedido");
                return false;
            }

            var read = file.Read(Math.Min(options.MaxFileBytes, Remaining()));
            if (read.Bytes is null)
            {
                Errors.Add($"{SafeText(file.RelativePath)}: {read.Error}");
                return false;
            }

            bytes = read.Bytes;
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
