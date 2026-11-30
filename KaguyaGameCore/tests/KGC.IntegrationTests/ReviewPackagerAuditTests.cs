using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using KGC.ReviewPackager;

namespace KGC.IntegrationTests;

/// <summary>
/// Testes de aceite dos achados KGC-001, KGC-002 e KGC-007 (auditoria da Fase 00 Rev 01).
/// Segredos e dados pessoais são fictícios e montados em tempo de execução: a fonte não contém valores literais.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ReviewPackagerAuditTests : IDisposable
{
    private static readonly DateTimeOffset Created = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly string FakeSecret = "ghp_" + new string('k', 36);
    private static readonly string SyntheticEmail = "auditoria" + "@" + "exemplo-teste.com.br";
    private readonly string _work = Path.Combine(Path.GetTempPath(), "kgc-audit-test-" + Guid.NewGuid().ToString("N"));

    public ReviewPackagerAuditTests()
    {
        Root = Path.Combine(_work, "KaguyaGameCore");
        Evidence = Path.Combine(_work, "evidence");
        Output = Path.Combine(_work, "out");
        Summary = Path.Combine(Root, "docs", "reviews", "Fase_00_Rev_02", "REVIEW_SUMMARY.md");
        foreach (var file in new[] { "KaguyaGameCore.sln", "global.json", "Directory.Packages.props", "CLAUDE.md", "README.md", ".gitignore" })
        {
            Write(Path.Combine(Root, file), "conteúdo de " + file);
        }

        Write(Path.Combine(Root, "Directory.Build.props"), "<Project><PropertyGroup><Version>0.0.2</Version></PropertyGroup></Project>");
        Write(Path.Combine(Root, "src", "A.cs"), "namespace A;");
        Write(Path.Combine(Root, "tests", "T.cs"), "namespace T;");
        Write(Path.Combine(Root, "tools", "P.cs"), "namespace P;");
        Write(Path.Combine(Root, "docs", "ROADMAP.md"), "# Roadmap");
        Write(Path.Combine(Root, "scripts", "build.sh"), "dotnet build");
        Write(Summary, "# Resumo da revisão");
        Directory.CreateDirectory(Evidence);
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
        }
    }

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    private PackagerOptions Options(string? git = null, string? baseCommit = null, string? output = null) => new()
    {
        ProjectRoot = Root,
        Phase = "00",
        Revision = "02",
        OutputDirectory = output ?? Output,
        EvidenceDirectory = Evidence,
        SummaryFile = Summary,
        GitExecutable = git,
        BaseCommit = baseCommit,
        CreatedUtc = Created,
    };

    private EvidenceSanitizer Sanitizer() => new(Root, _work, "/home/pessoa-auditoria", "pessoaauditoria", "MAQUINA-AUDITORIA", null);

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

    private static string Entry(Dictionary<string, byte[]> zip, string relative) => Encoding.UTF8.GetString(zip["KGC_Fase_00_Rev_02/" + relative]);

    /// <summary>Nenhum byte do pacote (conteúdo ou nome) nem as mensagens contêm o segredo.</summary>
    private static void AssertSecretNotTransferred(PackageResult result)
    {
        Assert.All(result.Errors, e => Assert.DoesNotContain(FakeSecret[..8], e, StringComparison.Ordinal));
        Assert.All(result.Exclusions, e => Assert.DoesNotContain(FakeSecret[..8], e.RelativePath + e.Reason, StringComparison.Ordinal));
        if (result.ZipPath is not null)
        {
            foreach (var (name, bytes) in ReadZip(result.ZipPath))
            {
                Assert.DoesNotContain(FakeSecret[..8], name, StringComparison.Ordinal);
                Assert.DoesNotContain(FakeSecret[..8], Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
            }
        }
    }

    private void AssertNoArtifacts() =>
        Assert.True(!Directory.Exists(Output) || Directory.GetFiles(Output).Length == 0, "nenhum artefato (nem parcial) pode restar");

    // ---------------- KGC-001 ----------------

    [Fact]
    public void Kgc001_SegredoEmLinhaHistoricaDoDiff_DiffExcluidoComJustificativa_SemTransferir()
    {
        Write(Path.Combine(Root, "src", "Antigo.cs"), $"// chave = {FakeSecret}\nnamespace Antigo;");
        if (!Git("init", "-q"))
        {
            Assert.Skip("git indisponível neste ambiente.");
        }

        Commit("base com segredo");
        var baseCommit = GitOutput("rev-parse", "HEAD");
        Write(Path.Combine(Root, "src", "Antigo.cs"), "namespace Antigo;");
        Commit("segredo removido");

        var result = ReviewPackageBuilder.Build(Options("git", baseCommit), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var zip = ReadZip(result.ZipPath!);
        Assert.DoesNotContain("KGC_Fase_00_Rev_02/changes/diff.patch", zip.Keys);
        Assert.DoesNotContain("KGC_Fase_00_Rev_02/changes/changed-files.txt", zip.Keys);
        var note = Entry(zip, "changes/DIFF_EXCLUDED.md");
        Assert.Contains("padrão de segredo", note, StringComparison.Ordinal);
        Assert.Contains("manifesto por hash", note, StringComparison.Ordinal);
        Assert.Contains(result.Exclusions, e => e.RelativePath == "changes/diff.patch");
        AssertSecretNotTransferred(result);
    }

    [Fact]
    public void Kgc001_DiffLimpo_EhIncluido()
    {
        if (!Git("init", "-q"))
        {
            Assert.Skip("git indisponível neste ambiente.");
        }

        Commit("base");
        var baseCommit = GitOutput("rev-parse", "HEAD");
        Write(Path.Combine(Root, "src", "Novo.cs"), "namespace Novo;");
        Write(Path.Combine(Root, "fora-da-allowlist.txt"), "não entra no diff");
        Commit("novo");

        var result = ReviewPackageBuilder.Build(Options("git", baseCommit), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var zip = ReadZip(result.ZipPath!);
        Assert.Contains("src/Novo.cs", Entry(zip, "changes/diff.patch"), StringComparison.Ordinal);
        Assert.DoesNotContain("fora-da-allowlist", Entry(zip, "changes/diff.patch"), StringComparison.Ordinal);
        Assert.Contains("src/Novo.cs", Entry(zip, "changes/changed-files.txt"), StringComparison.Ordinal);
    }

    [Fact]
    public void Kgc001_SegredoNoNomeDeArquivoDeFonte_Bloqueia_SemEcoar()
    {
        Write(Path.Combine(Root, "src", $"config-{FakeSecret}.cs"), "namespace C;");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("nome omitido", StringComparison.Ordinal));
        AssertSecretNotTransferred(result);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc001_SegredoNoNomeDeEvidenciaExcluida_NaoEcoaNaListaDeExclusoes()
    {
        Write(Path.Combine(Evidence, $"dump-{FakeSecret}.bin"), "binário");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        Assert.Contains(result.Exclusions, e => e.RelativePath.Contains("nome omitido", StringComparison.Ordinal));
        AssertSecretNotTransferred(result);
    }

    [Fact]
    public void Kgc001_SegredoNoResumo_Bloqueia_SemEcoar()
    {
        Write(Summary, $"# Resumo\nToken usado: {FakeSecret}");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("REVIEW_SUMMARY.md", StringComparison.Ordinal) || e.Contains("docs/reviews", StringComparison.Ordinal));
        AssertSecretNotTransferred(result);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc001_DadoPessoalNoResumo_Bloqueia()
    {
        Write(Summary, $"# Resumo\nContato: {SyntheticEmail}\nCaminho: /home/pessoa-auditoria/projeto");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.All(result.Errors, e => Assert.DoesNotContain(SyntheticEmail, e, StringComparison.Ordinal));
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc001_ResumoForaDeDocsReviews_Rejeitado()
    {
        var outside = Path.Combine(_work, "resumo-externo.md");
        Write(outside, "# Resumo");

        var result = ReviewPackageBuilder.Build(Options() with { SummaryFile = outside }, Sanitizer());

        Assert.False(result.Success);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc001_ImagemNaoSelecionada_ExcluidaDeFontesEEvidencias()
    {
        File.WriteAllBytes(Path.Combine(Root, "docs", "captura.png"), [0x89, 0x50, 0x4E, 0x47]);
        Directory.CreateDirectory(Path.Combine(Evidence, "screenshots"));
        File.WriteAllBytes(Path.Combine(Evidence, "screenshots", "tela.png"), [0x89, 0x50, 0x4E, 0x47]);

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        Assert.DoesNotContain(ReadZip(result.ZipPath!).Keys, k => k.EndsWith(".png", StringComparison.Ordinal));
        Assert.Contains(result.Exclusions, e => e.RelativePath == "docs/captura.png" && e.Reason.Contains("imagem não selecionada", StringComparison.Ordinal));
        Assert.Contains(result.Exclusions, e => e.RelativePath == "evidence/screenshots/tela.png");
    }

    public static TheoryData<string> LinkedInputs() => ["raiz", "evidencias", "resumo", "diretorio-do-resumo"];

    [Theory]
    [MemberData(nameof(LinkedInputs))]
    public void Kgc001_EntradasVinculadas_SaoRecusadas_SemTransferirDados(string which)
    {
        var outside = Path.Combine(_work, "fora");
        Write(Path.Combine(outside, "pessoal.md"), "dados de fora do projeto");
        var options = Options();
        try
        {
            switch (which)
            {
                case "raiz":
                    var linkRoot = Path.Combine(_work, "raiz-vinculada");
                    Directory.CreateSymbolicLink(linkRoot, Root);
                    options = options with { ProjectRoot = linkRoot, SummaryFile = Path.Combine(linkRoot, "docs", "reviews", "Fase_00_Rev_02", "REVIEW_SUMMARY.md") };
                    break;
                case "evidencias":
                    var linkEvidence = Path.Combine(_work, "evidencias-vinculadas");
                    Directory.CreateSymbolicLink(linkEvidence, outside);
                    options = options with { EvidenceDirectory = linkEvidence };
                    break;
                case "resumo":
                    File.Delete(Summary);
                    File.CreateSymbolicLink(Summary, Path.Combine(outside, "pessoal.md"));
                    break;
                default:
                    var reviews = Path.Combine(Root, "docs", "reviews", "vinculado");
                    Directory.CreateSymbolicLink(reviews, outside);
                    options = options with { SummaryFile = Path.Combine(reviews, "pessoal.md") };
                    break;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            Assert.Skip($"links simbólicos indisponíveis: {ex.GetType().Name}");
        }

        var result = ReviewPackageBuilder.Build(options, Sanitizer());

        Assert.False(result.Success);
        AssertNoArtifacts();
    }

    // ---------------- KGC-002 ----------------

    private void WriteReports(string module, int tests, int failures, int skipped, string suiteName)
    {
        var dir = Path.Combine(Evidence, "test-results", module, "net10.0_x64");
        var junit = new XDocument(new XElement(
            "testsuites",
            new XAttribute("tests", tests),
            new XAttribute("failures", failures),
            new XAttribute("errors", 0),
            new XElement(
                "testsuite",
                new XAttribute("name", suiteName),
                new XAttribute("tests", tests),
                new XAttribute("failures", failures),
                new XAttribute("errors", 0),
                new XAttribute("skipped", skipped),
                new XAttribute("hostname", "MAQUINA-AUDITORIA"),
                new XElement("testcase", new XAttribute("name", "Caso(status: \"PASS\", texto: 'ação & <teste>')")),
                new XElement("system-out", $"executado em {Root}/tests por pessoaauditoria"))));
        Directory.CreateDirectory(dir);
        junit.Save(Path.Combine(dir, "tests.junit.xml"));
        Write(
            Path.Combine(dir, "tests.ctrf.json"),
            $$"""{ "results": { "tool": { "name": "xunit" }, "summary": { "tests": {{tests}}, "passed": {{tests - failures - skipped}}, "failed": {{failures}}, "skipped": {{skipped}}, "pending": 0, "other": 0 }, "extra": { "filePath": "{{Root}}/tests/{{module}}.dll", "contato": "{{SyntheticEmail}}" } } }""");
    }

    [Fact]
    public void Kgc002_JUnitRedigido_EhXmlValido_PreservaCaracteresEspeciais_EContagensBatemComCtrf()
    {
        WriteReports("KGC.UnitTests", 10, 0, 1, $"{Root}/tests/KGC.UnitTests/bin/KGC.UnitTests.dll");
        WriteReports("KGC.IntegrationTests", 5, 1, 0, $"{Root}/tests/KGC.IntegrationTests/bin/KGC.IntegrationTests.dll");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var zip = ReadZip(result.ZipPath!);
        foreach (var module in new[] { "KGC.UnitTests", "KGC.IntegrationTests" })
        {
            var xmlText = Entry(zip, $"evidence/test-results/{module}/net10.0_x64/tests.junit.xml");
            var xml = XDocument.Parse(xmlText); // lança se inválido
            var suite = xml.Root!.Element("testsuite")!;
            Assert.StartsWith("<KGC_ROOT>/tests/", suite.Attribute("name")!.Value, StringComparison.Ordinal);
            Assert.Equal("<HOST>", suite.Attribute("hostname")!.Value);
            Assert.Equal("Caso(status: \"PASS\", texto: 'ação & <teste>')", suite.Element("testcase")!.Attribute("name")!.Value);
            Assert.DoesNotContain(Root, xmlText, StringComparison.Ordinal);
            Assert.DoesNotContain("pessoaauditoria", xmlText, StringComparison.Ordinal);

            using var ctrf = JsonDocument.Parse(Entry(zip, $"evidence/test-results/{module}/net10.0_x64/tests.ctrf.json"));
            Assert.Equal(int.Parse(xml.Root.Attribute("tests")!.Value, System.Globalization.CultureInfo.InvariantCulture), ctrf.RootElement.GetProperty("results").GetProperty("summary").GetProperty("tests").GetInt32());
            Assert.StartsWith("<KGC_ROOT>/tests/", ctrf.RootElement.GetProperty("results").GetProperty("extra").GetProperty("filePath").GetString(), StringComparison.Ordinal);
            Assert.Equal("<EMAIL>", ctrf.RootElement.GetProperty("results").GetProperty("extra").GetProperty("contato").GetString());
        }

        using var manifest = JsonDocument.Parse(Entry(zip, "REVIEW_MANIFEST.json"));
        Assert.Equal(15, manifest.RootElement.GetProperty("testSummary").GetProperty("total").GetInt32());
        Assert.Equal("FAIL", manifest.RootElement.GetProperty("testSummary").GetProperty("status").GetString());
    }

    [Fact]
    public void Kgc002_ContagensJUnitECtrfDivergentes_ImpedemPublicacao()
    {
        WriteReports("KGC.UnitTests", 10, 0, 0, "suite");
        Write(
            Path.Combine(Evidence, "test-results", "KGC.UnitTests", "net10.0_x64", "tests.ctrf.json"),
            """{ "results": { "summary": { "tests": 9, "passed": 9, "failed": 0, "skipped": 0 } } }""");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("divergem", StringComparison.Ordinal));
        AssertNoArtifacts();
    }

    [Theory]
    [InlineData("<testsuites><testsuite></testsuites>")]
    [InlineData("<?xml version=\"1.0\"?><!DOCTYPE t [<!ENTITY x SYSTEM \"file:///etc/hostname\">]><testsuites>&x;</testsuites>")]
    public void Kgc002_XmlInvalidoOuComDtd_ImpedePublicacao(string xml)
    {
        Write(Path.Combine(Evidence, "relatorio.xml"), xml);

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("relatorio.xml", StringComparison.Ordinal));
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc002_EvidenciaUtf8ComBom_EhAceitaEPublicadaSemBom()
    {
        // Regressão: Windows PowerShell 5.1 (Set-Content -Encoding utf8) e XDocument.Save gravam BOM.
        File.WriteAllText(Path.Combine(Evidence, "environment.json"), $$"""{ "raiz": "{{Root}}" }""", new UTF8Encoding(true));

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var bytes = ReadZip(result.ZipPath!)["KGC_Fase_00_Rev_02/evidence/environment.json"];
        Assert.NotEqual(0xEF, bytes[0]);
        using var doc = JsonDocument.Parse(bytes);
        Assert.Equal("<KGC_ROOT>", doc.RootElement.GetProperty("raiz").GetString());
    }

    [Fact]
    public void Kgc002_JsonInvalido_ImpedePublicacao()
    {
        Write(Path.Combine(Evidence, "environment.json"), "{ \"a\": 1, }");

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc002_RedatorXml_EscapaMarcadoresEmAtributos()
    {
        Assert.True(StructuredRedactor.TryRedactXml("<a b=\"/x/raiz/y\">/x/raiz</a>", t => t.Replace("/x/raiz", "<KGC_ROOT>", StringComparison.Ordinal), out var xml, out var error), error);

        var doc = XDocument.Parse(xml);
        Assert.Equal("<KGC_ROOT>/y", doc.Root!.Attribute("b")!.Value);
        Assert.Equal("<KGC_ROOT>", doc.Root.Value);
        Assert.Contains("&lt;KGC_ROOT&gt;", xml, StringComparison.Ordinal);
    }

    // ---------------- KGC-007 ----------------

    [Fact]
    public void Kgc007_AcumuloAcimaDoLimiteDeBytes_RejeitadoAntesDaPublicacao_SemParciais()
    {
        for (var i = 0; i < 40; i++)
        {
            Write(Path.Combine(Evidence, $"log-{i:D2}.log"), new string('x', 1000));
        }

        var result = ReviewPackageBuilder.Build(Options() with { MaxTotalBytes = 20_000 }, Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("limite agregado", StringComparison.Ordinal));
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc007_AcumuloAcimaDoLimiteDeArquivos_Rejeitado()
    {
        for (var i = 0; i < 30; i++)
        {
            Write(Path.Combine(Evidence, $"n-{i:D2}.txt"), "x");
        }

        var result = ReviewPackageBuilder.Build(Options() with { MaxTotalFiles = 20 }, Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("limite agregado", StringComparison.Ordinal));
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc007_ZipAcimaDoLimite_NenhumArtefatoParcialResta()
    {
        var result = ReviewPackageBuilder.Build(Options() with { MaxZipBytes = 100 }, Sanitizer());

        Assert.False(result.Success);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc007_PacoteValido_TemChecksumReproduzivel()
    {
        Write(Path.Combine(Evidence, "build.log"), $"build em {Root}");

        var first = ReviewPackageBuilder.Build(Options(output: Path.Combine(_work, "out-a")), Sanitizer());
        var second = ReviewPackageBuilder.Build(Options(output: Path.Combine(_work, "out-b")), Sanitizer());

        Assert.True(first.Success && second.Success, string.Join("; ", first.Errors.Concat(second.Errors)));
        Assert.Equal(first.Sha256, second.Sha256);
        Assert.Equal(File.ReadAllBytes(first.ZipPath!), File.ReadAllBytes(second.ZipPath!));
    }

    // ---------------- auxiliares git ----------------

    private void Commit(string message)
    {
        Assert.True(Git("add", "-A"));
        Assert.True(Git("-c", "user.name=kgc-teste", "-c", "user.email=kgc-teste@invalid", "commit", "-q", "-m", message));
    }

    private bool Git(params string[] args) => RunGit(args).Code == 0;

    private string GitOutput(params string[] args) => RunGit(args).Out.Trim();

    private (int Code, string Out) RunGit(string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo("git") { WorkingDirectory = Root, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args)
            {
                psi.ArgumentList.Add(a);
            }

            using var p = Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, output);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return (-1, string.Empty);
        }
    }
}
