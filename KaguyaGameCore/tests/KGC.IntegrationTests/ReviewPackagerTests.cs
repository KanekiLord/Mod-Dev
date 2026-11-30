using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using KGC.ReviewPackager;

namespace KGC.IntegrationTests;

/// <summary>Testes do empacotador em diretórios temporários próprios (nunca no projeto real).</summary>
[Trait("Category", "Integration")]
public sealed class ReviewPackagerTests : IDisposable
{
    private static readonly DateTimeOffset Created = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    // E-mail sintético montado por concatenação: a fonte não pode conter endereço literal (o empacotador bloquearia).
    private const string SyntheticEmail = "pessoa" + "@" + "exemplo-teste.com.br";
    private readonly string _work = Path.Combine(Path.GetTempPath(), "kgc-packager-test-" + Guid.NewGuid().ToString("N"));

    public ReviewPackagerTests()
    {
        Directory.CreateDirectory(_work);
        Root = Path.Combine(_work, "KaguyaGameCore");
        Evidence = Path.Combine(_work, "evidence");
        Output = Path.Combine(_work, "out");
        Summary = Path.Combine(Root, "docs", "reviews", "Fase_00_Rev_01", "REVIEW_SUMMARY.md");

        foreach (var file in new[] { "KaguyaGameCore.sln", "global.json", "Directory.Packages.props", "CLAUDE.md", "README.md", ".gitignore" })
        {
            Write(Path.Combine(Root, file), "conteúdo de " + file);
        }

        Write(Path.Combine(Root, "Directory.Build.props"), "<Project><PropertyGroup><Version>0.0.1</Version></PropertyGroup></Project>");
        Write(Path.Combine(Root, "src", "KGC.Domain", "A.cs"), "namespace A;");
        Write(Path.Combine(Root, "src", "KGC.Domain", "bin", "Debug", "A.dll"), "binário");
        Write(Path.Combine(Root, "src", "KGC.Domain", "obj", "x.json"), "{}");
        Write(Path.Combine(Root, "tests", "T.cs"), "namespace T;");
        Write(Path.Combine(Root, "tools", "P.cs"), "namespace P;");
        Write(Path.Combine(Root, "docs", "ROADMAP.md"), "# Roadmap");
        Write(Path.Combine(Root, "docs", "antigo.zip"), "zip");
        Write(Path.Combine(Root, "scripts", "build.ps1"), "dotnet build");
        Write(Path.Combine(Root, "artifacts", "review", "KGC_Fase_00_Rev_00.zip"), "anterior");
        Write(Path.Combine(Root, "segredo-fora-da-allowlist.txt"), "não deve ir");
        Write(Summary, "# Resumo");
    }

    private string Root { get; }

    private string Evidence { get; }

    private string Output { get; }

    private string Summary { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_work, recursive: true);
        }
        catch (IOException)
        {
            // Melhor esforço: diretório temporário do próprio teste.
        }
    }

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    private PackagerOptions Options(string revision = "01") => new()
    {
        ProjectRoot = Root,
        Phase = "00",
        Revision = revision,
        OutputDirectory = Output,
        EvidenceDirectory = Evidence,
        SummaryFile = Summary,
        GitExecutable = null,
        CreatedUtc = Created,
    };

    private EvidenceSanitizer Sanitizer() => new(Root, _work, "/home/pessoa-teste", "pessoateste", "MAQUINA-TESTE", null);

    private static Dictionary<string, byte[]> ReadZip(string zip)
    {
        using var archive = ZipFile.OpenRead(zip);
        return archive.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var s = e.Open();
            using var m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        });
    }

    [Fact]
    public void GeraZipVerificado_ComRaizUnica_ManifestoCorreto_EEvidenciasSanitizadas()
    {
        Write(Path.Combine(Evidence, "build.log"), $"Compilando {Root}/src em MAQUINA-TESTE por pessoateste <{SyntheticEmail}>\nhome /home/pessoa-teste/.nuget");
        Write(Path.Combine(Evidence, "dump.bin"), "não permitido");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        Assert.Equal(Path.Combine(Output, "KGC_Fase_00_Rev_01.zip"), result.ZipPath);
        var hashLine = File.ReadAllText(result.ZipPath + ".sha256");
        Assert.Equal($"{result.Sha256}  KGC_Fase_00_Rev_01.zip\n", hashLine);
        Assert.Equal(ReviewPackageBuilder.Sha256Hex(File.ReadAllBytes(result.ZipPath!)), result.Sha256);

        var entries = ReadZip(result.ZipPath!);
        Assert.All(entries.Keys, k => Assert.StartsWith("KGC_Fase_00_Rev_01/", k, StringComparison.Ordinal));

        var manifest = JsonSerializer.Deserialize<JsonElement>(entries["KGC_Fase_00_Rev_01/REVIEW_MANIFEST.json"]);
        var files = manifest.GetProperty("files").EnumerateArray().ToList();
        Assert.DoesNotContain(files, f => f.GetProperty("path").GetString() == "REVIEW_MANIFEST.json");
        Assert.Equal(entries.Count - 1, files.Count);
        foreach (var f in files)
        {
            var bytes = entries["KGC_Fase_00_Rev_01/" + f.GetProperty("path").GetString()];
            Assert.Equal(ReviewPackageBuilder.Sha256Hex(bytes), f.GetProperty("sha256").GetString());
            Assert.Equal(bytes.LongLength, f.GetProperty("size").GetInt64());
        }

        Assert.Equal("0.0.1", manifest.GetProperty("projectVersion").GetString());
        Assert.Equal(JsonValueKind.Null, manifest.GetProperty("commit").ValueKind);
        Assert.Equal("NOT_RUN", manifest.GetProperty("testSummary").GetProperty("status").GetString());

        var log = Encoding.UTF8.GetString(entries["KGC_Fase_00_Rev_01/evidence/build.log"]);
        Assert.DoesNotContain(Root, log, StringComparison.Ordinal);
        Assert.DoesNotContain("pessoateste", log, StringComparison.Ordinal);
        Assert.DoesNotContain("MAQUINA-TESTE", log, StringComparison.Ordinal);
        Assert.DoesNotContain(SyntheticEmail, log, StringComparison.Ordinal);
        Assert.Contains("<EMAIL>", log, StringComparison.Ordinal);
        Assert.DoesNotContain("/home/pessoa-teste", log, StringComparison.Ordinal);
        Assert.Contains("<KGC_ROOT>/src", log, StringComparison.Ordinal);

        foreach (var required in new[] { "REVIEW_SUMMARY.md", "REVIEW_TREE.txt", "REVIEW_EXCLUSIONS.txt", "changes/changed-files.txt", "src/KGC.Domain/A.cs", "CLAUDE.md" })
        {
            Assert.Contains("KGC_Fase_00_Rev_01/" + required, entries.Keys);
        }
    }

    [Fact]
    public void Sanitizador_CasaCaminhoInteiro_NaoPrefixoDeOutraPalavra()
    {
        // Regressão: home "/root" não pode casar com "</RootNamespace>" nem com "/rootfs".
        var sanitizer = new EvidenceSanitizer(Root, null, "/root", "root", "vm", null);
        const string Text = "<RootNamespace>X</RootNamespace> /rootfs/a /root/.nuget/x /root";

        Assert.Equal("<RootNamespace>X</RootNamespace> /rootfs/a <HOME>/.nuget/x <HOME>", sanitizer.Sanitize(Text));
        Assert.False(sanitizer.ContainsPersonalData(Text)); // conta genérica: home não é dado pessoal
        Assert.True(Sanitizer().ContainsPersonalData("/home/pessoa-teste/x")); // conta pessoal: é
    }

    [Fact]
    public void ExcluiBuildCacheZipsArtefatosEForaDaAllowlist_EReporta()
    {
        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());
        Assert.True(result.Success, string.Join("; ", result.Errors));

        var names = ReadZip(result.ZipPath!).Keys.ToList();
        Assert.DoesNotContain(names, n => n.Contains("/bin/", StringComparison.Ordinal) || n.Contains("/obj/", StringComparison.Ordinal));
        Assert.DoesNotContain(names, n => n.EndsWith(".zip", StringComparison.Ordinal) || n.Contains("artifacts", StringComparison.Ordinal));
        Assert.DoesNotContain(names, n => n.Contains("segredo-fora-da-allowlist", StringComparison.Ordinal));
        Assert.Contains(result.Exclusions, e => e.RelativePath == "src/KGC.Domain/bin/");
        Assert.Contains(result.Exclusions, e => e.RelativePath == "docs/antigo.zip");
    }

    [Fact]
    public void LinksSimbolicos_NaoSaoSeguidos()
    {
        var outside = Path.Combine(_work, "fora");
        Write(Path.Combine(outside, "pessoal.txt"), "dados pessoais");
        try
        {
            File.CreateSymbolicLink(Path.Combine(Root, "docs", "link-arquivo.md"), Path.Combine(outside, "pessoal.txt"));
            Directory.CreateSymbolicLink(Path.Combine(Root, "src", "link-dir"), outside);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            Assert.Skip($"Criação de links simbólicos indisponível neste ambiente: {ex.GetType().Name}");
        }

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var names = ReadZip(result.ZipPath!).Keys.ToList();
        Assert.DoesNotContain(names, n => n.Contains("link-", StringComparison.Ordinal) || n.Contains("pessoal", StringComparison.Ordinal));
        Assert.Contains(result.Exclusions, e => e.RelativePath == "docs/link-arquivo.md");
        Assert.Contains(result.Exclusions, e => e.RelativePath == "src/link-dir");
    }

    [Fact]
    public void SegredoNaFonte_BloqueiaGeracao_SemZip()
    {
        Write(Path.Combine(Root, "src", "Config.cs"), "const string T = \"ghp_" + new string('a', 36) + "\";");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("Config.cs", StringComparison.Ordinal));
        Assert.False(File.Exists(Path.Combine(Output, "KGC_Fase_00_Rev_01.zip")));
    }

    [Fact]
    public void DadoPessoalNaFonte_BloqueiaGeracao()
    {
        Write(Path.Combine(Root, "docs", "notas.md"), "contato: " + SyntheticEmail);

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("notas.md", StringComparison.Ordinal));
    }

    [Fact]
    public void NomeDeEvidenciaComUsuarioOuMaquina_BloqueiaGeracao()
    {
        Write(Path.Combine(Evidence, "test-results", "pessoateste_MAQUINA-TESTE_2026.ctrf.json"), "{}");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("<USER>_<HOST>", StringComparison.Ordinal));
    }

    [Fact]
    public void MaterialCriptografico_BloqueiaGeracao()
    {
        Write(Path.Combine(Root, "tools", "assinatura.pfx"), "x");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("assinatura.pfx", StringComparison.Ordinal));
    }

    [Fact]
    public void RevisaoExistente_NuncaEhSobrescrita()
    {
        Assert.True(ReviewPackageBuilder.Build(Options(), Sanitizer()).Success);
        var firstHash = File.ReadAllText(Path.Combine(Output, "KGC_Fase_00_Rev_01.zip.sha256"));

        var second = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(second.Success);
        Assert.Equal(firstHash, File.ReadAllText(Path.Combine(Output, "KGC_Fase_00_Rev_01.zip.sha256")));
    }

    [Fact]
    public void ArquivoObrigatorioAusente_FalhaSemOmitirEmSilencio()
    {
        File.Delete(Path.Combine(Root, "CLAUDE.md"));

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("CLAUDE.md", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0", "01")]
    [InlineData("00", "1")]
    [InlineData("../00", "01")]
    public void FaseOuRevisaoInvalida_Rejeitada(string phase, string revision)
    {
        var result = ReviewPackageBuilder.Build(Options() with { Phase = phase, Revision = revision }, Sanitizer());

        Assert.False(result.Success);
    }

    [Theory]
    [InlineData(10, 10, 0, "PASS")]
    [InlineData(10, 9, 1, "FAIL")]
    public void ResumoDeTestes_LidoDeRelatorioCtrfReal(int total, int passed, int failed, string status)
    {
        Write(
            Path.Combine(Evidence, "test-results", "KGC.UnitTests.ctrf.json"),
            $$"""{ "results": { "tool": { "name": "xunit" }, "summary": { "tests": {{total}}, "passed": {{passed}}, "failed": {{failed}}, "skipped": 0, "pending": 0, "other": 0 } } }""");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var manifest = JsonSerializer.Deserialize<JsonElement>(ReadZip(result.ZipPath!)["KGC_Fase_00_Rev_01/REVIEW_MANIFEST.json"]);
        var summary = manifest.GetProperty("testSummary");
        Assert.Equal(status, summary.GetProperty("status").GetString());
        Assert.Equal(total, summary.GetProperty("total").GetInt32());
        Assert.Equal(failed, summary.GetProperty("failed").GetInt32());
    }

    [Fact]
    public void Verificacao_DetectaAdulteracao()
    {
        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());
        Assert.True(result.Success);
        var manifestBytes = ReadZip(result.ZipPath!)["KGC_Fase_00_Rev_01/REVIEW_MANIFEST.json"];
        var manifest = JsonSerializer.Deserialize<ReviewManifest>(manifestBytes, WebJson)!;

        using (var archive = ZipFile.Open(result.ZipPath!, ZipArchiveMode.Update))
        {
            var entry = archive.GetEntry("KGC_Fase_00_Rev_01/src/KGC.Domain/A.cs")!;
            entry.Delete();
            using var writer = new StreamWriter(archive.CreateEntry("KGC_Fase_00_Rev_01/src/KGC.Domain/A.cs").Open());
            writer.Write("namespace Adulterado;");
            archive.CreateEntry("KGC_Fase_00_Rev_01/../fora.txt");
        }

        var problems = ReviewPackageBuilder.Verify(result.ZipPath!, "KGC_Fase_00_Rev_01", manifest);

        Assert.Contains(problems, p => p.Contains("A.cs", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("caminho inválido", StringComparison.Ordinal));
    }

    [Fact]
    public void Git_ArvoreSuja_RecusaEmpacotar_ECommitLimpoEhRegistrado()
    {
        if (!TryGit(Root, "init", "-q"))
        {
            Assert.Skip("git indisponível neste ambiente.");
        }

        Assert.True(TryGit(Root, "add", "-A"));
        Assert.True(TryGit(Root, "-c", "user.name=kgc-teste", "-c", "user.email=kgc-teste@invalid", "commit", "-q", "-m", "base"));
        Write(Path.Combine(Root, "src", "Novo.cs"), "namespace Novo;");

        var dirty = ReviewPackageBuilder.Build(Options() with { GitExecutable = "git" }, Sanitizer());
        Assert.False(dirty.Success);
        Assert.Contains(dirty.Errors, e => e.Contains("não commitadas", StringComparison.Ordinal));

        Assert.True(TryGit(Root, "add", "-A"));
        Assert.True(TryGit(Root, "-c", "user.name=kgc-teste", "-c", "user.email=kgc-teste@invalid", "commit", "-q", "-m", "novo"));
        var clean = ReviewPackageBuilder.Build(Options() with { GitExecutable = "git" }, Sanitizer());

        Assert.True(clean.Success, string.Join("; ", clean.Errors));
        var manifest = JsonSerializer.Deserialize<JsonElement>(ReadZip(clean.ZipPath!)["KGC_Fase_00_Rev_01/REVIEW_MANIFEST.json"]);
        Assert.Matches("^[0-9a-f]{40}$", manifest.GetProperty("commit").GetString());
        Assert.False(manifest.GetProperty("workingTreeDirty").GetBoolean());
    }

    private static bool TryGit(string cwd, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo("git") { WorkingDirectory = cwd, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args)
            {
                psi.ArgumentList.Add(a);
            }

            using var p = Process.Start(psi)!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
