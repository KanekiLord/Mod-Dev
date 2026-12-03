using System.Security.Cryptography;
using System.Text.Json;
using KGC.ReviewPackager;

namespace KGC.IntegrationTests;

/// <summary>Ressalvas do parecer da Fase 00 Rev 03 tratadas na entrega da Fase 1 (KGC-016, 017, 018, 021).</summary>
[Trait("Category", "Integration")]
public sealed class ReviewPackagerRessalvasRev03Tests : PackagerTestBase
{
    // ---------------- KGC-016 ----------------

    [Fact]
    public void Kgc016_ManifestoRegistraHashDosBytesBrutosLidosDeCadaEvidencia()
    {
        var log = Path.Combine(Evidence, "build.log");
        Write(log, $"compilando em {Root}/src");
        var rawHash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(log)));

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var zip = ReadZip(result.ZipPath!);
        using var manifest = JsonDocument.Parse(Entry(zip, "REVIEW_MANIFEST.json"));
        var source = Assert.Single(manifest.RootElement.GetProperty("evidenceSources").EnumerateArray());
        Assert.Equal("evidence/build.log", source.GetProperty("path").GetString());
        Assert.Equal(rawHash, source.GetProperty("rawSha256").GetString());
        Assert.DoesNotContain(Root, Entry(zip, "evidence/build.log"), StringComparison.Ordinal); // publicado é o redigido
    }

    // ---------------- KGC-017 ----------------

    [Fact]
    public void Kgc017_EnumeracaoParaNoLimite_AntesDeMaterializarODiretorio()
    {
        var dir = Path.Combine(Work, "catalogo");
        Directory.CreateDirectory(dir);
        for (var i = 0; i < 500; i++)
        {
            File.WriteAllText(Path.Combine(dir, $"f{i:D3}.txt"), "x");
        }

        var (limited, exceeded) = BoundedEnumeration.Take(new DirectoryInfo(dir), 10);
        var (all, allExceeded) = BoundedEnumeration.Take(new DirectoryInfo(dir), 600);

        Assert.True(exceeded);
        Assert.Equal(10, limited.Count); // nunca mais que o limite em memória
        Assert.False(allExceeded);
        Assert.Equal(500, all.Count);
        Assert.Equal(all.Select(e => e.Name).Order(StringComparer.Ordinal), all.Select(e => e.Name)); // ordenado depois
    }

    // ---------------- KGC-018 ----------------

    private void WritePair(string module, int passed, int failed, int skipped)
    {
        var dir = Path.Combine(Evidence, "test-results", module);
        Directory.CreateDirectory(dir);
        Write(Path.Combine(dir, "tests.ctrf.json"), ReportFactory.Ctrf($"{module}.dll", passed, failed, skipped).ToJsonString());
        ReportFactory.Junit($"{module}.dll", passed, failed, skipped).Save(Path.Combine(dir, "tests.junit.xml"));
    }

    [Theory]
    [InlineData("todos-ignorados")]
    [InlineData("um-modulo-todo-ignorado")]
    public void Kgc018_SuiteIntegralmenteIgnorada_NuncaEhPass(string caso)
    {
        WritePair("A", 0, 0, 4);
        if (caso == "um-modulo-todo-ignorado")
        {
            WritePair("B", 5, 0, 0);
        }

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors)); // relatórios válidos são publicados...
        using var manifest = JsonDocument.Parse(Entry(ReadZip(result.ZipPath!), "REVIEW_MANIFEST.json"));
        Assert.Equal("INCONCLUSIVE", manifest.RootElement.GetProperty("testSummary").GetProperty("status").GetString()); // ...sem PASS
    }

    public static TheoryData<string> MalformedCtrf() =>
    [
        "[]",
        "{ \"results\": [] }",
        "{ \"results\": { \"tool\": \"xunit\" } }",
        "{ \"results\": { \"tool\": { \"name\": 7 } } }",
        "{ \"results\": { \"tool\": { \"name\": \"x\" }, \"summary\": [] } }",
        "{ \"results\": { \"tool\": { \"name\": \"x\" }, \"summary\": { \"tests\": 1.5, \"passed\": 1, \"failed\": 0, \"skipped\": 0, \"pending\": 0, \"other\": 0 }, \"tests\": [] } }",
        "{ \"results\": { \"tool\": { \"name\": \"x\" }, \"summary\": { \"tests\": 1, \"passed\": 1, \"failed\": 0, \"skipped\": 0, \"pending\": 0, \"other\": 0 }, \"tests\": [ 3 ], \"extra\": { \"suites\": [ { \"filePath\": \"a.dll\" } ] } } }",
        "{ \"results\": { \"tool\": { \"name\": \"x\" }, \"summary\": { \"tests\": 1, \"passed\": 1, \"failed\": 0, \"skipped\": 0, \"pending\": 0, \"other\": 0 }, \"tests\": [ { \"name\": \"t\", \"status\": \"passed\" } ], \"extra\": \"x\" } }",
        "{ \"results\": { \"tool\": { \"name\": \"x\" }, \"summary\": { \"tests\": 1, \"passed\": 1, \"failed\": 0, \"skipped\": 0, \"pending\": 0, \"other\": 0 }, \"tests\": [ { \"name\": \"t\", \"status\": \"passed\" } ], \"extra\": { \"suites\": [ \"a.dll\" ] } } }",
        "{ \"results\": { \"tool\": { \"name\": \"x\" }, \"summary\": { \"tests\": 1, \"passed\": 1, \"failed\": 0, \"skipped\": 0, \"pending\": 0, \"other\": 0 }, \"tests\": [ { \"name\": \"t\", \"status\": \"passed\" } ], \"extra\": { \"suites\": [ { \"filePath\": 3 } ] } } }",
        "{ \"results\": { \"tool\": { \"name\": \"x\" }, \"summary\": { \"tests\": 1, \"passed\": 1, \"failed\": 0, \"skipped\": 0, \"pending\": 0, \"other\": 0 }, \"tests\": [ { \"name\": \"t\", \"status\": \"passed\" } ], \"extra\": { \"suites\": [ { \"filePath\": \"a.dll\" }, { \"filePath\": \"a.dll\" } ] } } }",
    ];

    [Theory]
    [MemberData(nameof(MalformedCtrf))]
    public void Kgc018_FormasInvalidasDeCtrf_ErroExplicito_SemExcecao(string ctrf)
    {
        var junit = ReportFactory.Junit("a.dll", 1, 0, 0).ToString();

        var (pairs, errors) = TestReportValidator.Validate([("m/tests.ctrf.json", ctrf), ("m/tests.junit.xml", junit)], []);

        Assert.Empty(pairs);
        Assert.Contains(errors, e => e.Contains("CTRF inválido", StringComparison.Ordinal));
        Assert.Equal("INVALID", TestReportValidator.Summarize(pairs, errors).Status);
    }

    [Fact]
    public void Kgc018_JUnitComSuiteDuplicada_Invalido()
    {
        var junit = ReportFactory.Junit("a.dll", 1, 0, 0);
        junit.Root!.Add(new System.Xml.Linq.XElement(junit.Root.Element("testsuite")!));
        junit.Root.SetAttributeValue("tests", 2);
        var ctrf = ReportFactory.Ctrf("a.dll", 2, 0, 0);

        var (_, errors) = TestReportValidator.Validate([("m/tests.ctrf.json", ctrf.ToJsonString()), ("m/tests.junit.xml", junit.ToString())], []);

        Assert.Contains(errors, e => e.Contains("JUnit inválido", StringComparison.Ordinal));
    }

    // ---------------- KGC-021 ----------------

    [Fact]
    public void Kgc021_TravaDeArquivoNoDestino_RecusaGeracaoConcorrente_DeOutraSessaoOuGrafia()
    {
        Directory.CreateDirectory(Output);
        // Simula outra geração (outra sessão do Windows ou outra grafia do caminho) que NÃO compartilha o mutex nomeado,
        // mas usa o mesmo diretório: a trava do arquivo de coordenação vale para o objeto de arquivo.
        using (new FileStream(Path.Combine(Output, Publication.LockFileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var blocked = ReviewPackageBuilder.Build(Options(), Sanitizer());

            Assert.False(blocked.Success);
            Assert.Contains(blocked.Errors, e => e.Contains("em andamento", StringComparison.Ordinal));
        }

        var after = ReviewPackageBuilder.Build(Options(), Sanitizer());
        Assert.True(after.Success, string.Join("; ", after.Errors));
        Assert.Equal(PublicationState.Complete, Publication.Inspect(Output, PackageName).State);
    }
}
