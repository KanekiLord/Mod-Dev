using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using KGC.ReviewPackager;

namespace KGC.IntegrationTests;

/// <summary>Testes de aceite dos achados KGC-009, KGC-010, KGC-011 e KGC-013 (plano de correção da Rev 03).</summary>
[Trait("Category", "Integration")]
public sealed class ReviewPackagerRev03Tests : PackagerTestBase
{
    private const string ExternalSentinel = "VALOR-EXTERNO-SINTETICO-9F3A";

    // ======================= KGC-009 =======================

    [Fact]
    public void Kgc009_FonteObrigatoriaVinculada_ModoArquivos_ImpedeGeracao_ValorExternoAusente()
    {
        var outside = Path.Combine(Work, "fora", "Directory.Build.props");
        Write(outside, $"<Project><PropertyGroup><Version>{ExternalSentinel}</Version></PropertyGroup></Project>");
        File.Delete(Path.Combine(Root, "Directory.Build.props"));
        SkipWithoutSymlinks(() => File.CreateSymbolicLink(Path.Combine(Root, "Directory.Build.props"), outside));

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("obrigatório", StringComparison.Ordinal) && e.Contains("Directory.Build.props", StringComparison.Ordinal));
        AssertValueAbsent(result, ExternalSentinel);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc009_FonteObrigatoriaVinculada_Versionada_ImpedeGeracao_ValorExternoAusente()
    {
        var outside = Path.Combine(Work, "fora", "Directory.Build.props");
        Write(outside, $"<Project><PropertyGroup><Version>{ExternalSentinel}</Version></PropertyGroup></Project>");
        File.Delete(Path.Combine(Root, "Directory.Build.props"));
        SkipWithoutSymlinks(() => File.CreateSymbolicLink(Path.Combine(Root, "Directory.Build.props"), outside));
        InitGitOrSkip();
        Commit("link versionado");

        var result = ReviewPackageBuilder.Build(Options("git"), Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("obrigatório", StringComparison.Ordinal));
        AssertValueAbsent(result, ExternalSentinel);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc009_DiretorioDeEvidenciasVinculado_Recusado()
    {
        var outside = Path.Combine(Work, "fora-evidencias");
        Write(Path.Combine(outside, "build.log"), ExternalSentinel);
        var linked = Path.Combine(Work, "evidencias-vinculadas");
        SkipWithoutSymlinks(() => Directory.CreateSymbolicLink(linked, outside));

        var result = ReviewPackageBuilder.Build(Options() with { EvidenceDirectory = linked }, Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("evidências", StringComparison.Ordinal) && e.Contains("link simbólico", StringComparison.Ordinal));
        AssertValueAbsent(result, ExternalSentinel);
        AssertNoArtifacts();
    }

    [Theory]
    [InlineData("raiz")]
    [InlineData("evidencias")]
    [InlineData("destino")]
    public void Kgc009_AncestralVinculado_Recusado(string which)
    {
        var real = Path.Combine(Work, "real");
        var alias = Path.Combine(Work, "alias");
        Directory.CreateDirectory(real);
        SkipWithoutSymlinks(() => Directory.CreateSymbolicLink(alias, real));
        var options = Options();
        switch (which)
        {
            case "raiz":
                Directory.Move(Root, Path.Combine(real, "KaguyaGameCore"));
                var viaAlias = Path.Combine(alias, "KaguyaGameCore");
                options = options with { ProjectRoot = viaAlias, SummaryFile = Path.Combine(viaAlias, "docs", "reviews", "Fase_00_Rev_03", "REVIEW_SUMMARY.md") };
                break;
            case "evidencias":
                Write(Path.Combine(real, "ev", "build.log"), "log");
                options = options with { EvidenceDirectory = Path.Combine(alias, "ev") };
                break;
            default:
                options = options with { OutputDirectory = Path.Combine(alias, "out") };
                break;
        }

        var result = ReviewPackageBuilder.Build(options, Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("ancestral", StringComparison.Ordinal));
        Assert.False(Directory.Exists(Path.Combine(real, "out")));
    }

    [Fact]
    public void Kgc009_SubdiretorioVinculadoNasEvidencias_NaoEhPercorrido()
    {
        var outside = Path.Combine(Work, "fora-sub");
        Write(Path.Combine(outside, "segredo.log"), ExternalSentinel);
        Write(Path.Combine(Evidence, "build.log"), "build ok");
        SkipWithoutSymlinks(() => Directory.CreateSymbolicLink(Path.Combine(Evidence, "sub-vinculado"), outside));

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        Assert.Contains(result.Exclusions, e => e.RelativePath == "evidence/sub-vinculado" && e.Reason.Contains("link simbólico", StringComparison.Ordinal));
        AssertValueAbsent(result, ExternalSentinel);
    }

    [Fact]
    public void Kgc009_SnapshotDoCommit_IgnoraArvoreDeTrabalho_EVersaoVemDaEntradaValidada()
    {
        InitGitOrSkip();
        Commit("base");
        var commit = GitOutput("rev-parse", "HEAD");
        Write(Path.Combine(Root, "Directory.Build.props"), $"<Project><PropertyGroup><Version>{ExternalSentinel}</Version></PropertyGroup></Project>");
        Write(Path.Combine(Root, "src", "NaoCommitado.cs"), ExternalSentinel);

        var result = ReviewPackageBuilder.Build(Options("git") with { AllowDirty = true }, Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var zip = ReadZip(result.ZipPath!);
        using var manifest = JsonDocument.Parse(Entry(zip, "REVIEW_MANIFEST.json"));
        Assert.Equal("git-commit", manifest.RootElement.GetProperty("sourceSnapshot").GetString());
        Assert.Equal(commit, manifest.RootElement.GetProperty("commit").GetString());
        Assert.Equal("0.0.3", manifest.RootElement.GetProperty("projectVersion").GetString());
        AssertValueAbsent(result, ExternalSentinel);
    }

    [Fact]
    public void Kgc009_SnapshotExigido_SemGit_Recusado()
    {
        var result = ReviewPackageBuilder.Build(Options() with { RequireGitSnapshot = true }, Sanitizer());

        Assert.False(result.Success);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc009_LinkSimbolico_ClassificadoComoTal()
    {
        var target = Path.Combine(Work, "alvo");
        Directory.CreateDirectory(target);
        var link = Path.Combine(Work, "link");
        SkipWithoutSymlinks(() => Directory.CreateSymbolicLink(link, target));

        Assert.Equal(ReparseKind.SymbolicLink, PathGuard.Classify(new DirectoryInfo(link)));
        Assert.Equal(ReparseKind.None, PathGuard.Classify(new DirectoryInfo(target)));
    }

    [Fact]
    public void Kgc009_JunctionNativa_ClassificadaSeparadamente_SomenteWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("NOT_RUN: junction nativa (IO_REPARSE_TAG_MOUNT_POINT) só existe no Windows; validar na primeira execução no Windows.");
        }

        var target = Path.Combine(Work, "alvo-junction");
        Directory.CreateDirectory(target);
        var junction = Path.Combine(Work, "junction");
        var created = BoundedProcess.Run("cmd.exe", Work, ["/c", "mklink", "/J", junction, target], 4096, TimeSpan.FromSeconds(20));
        Assert.True(created.Succeeded, created.Diagnostic);

        Assert.Equal(ReparseKind.Junction, PathGuard.Classify(new DirectoryInfo(junction)));
        Assert.Equal(PathGuard.Describe(ReparseKind.Junction), PathGuard.FindLinkedComponent(Path.Combine(junction, "x"))?.Kind is { } kind ? PathGuard.Describe(kind) : null);
    }

    // ======================= KGC-010 =======================

    [Fact]
    public void Kgc010_ExecucoesIntercaladas_NoMesmoDestino_UmUnicoParIntegro_ConcorrenteRecusada()
    {
        using var aHoldsLock = new ManualResetEventSlim();
        using var releaseA = new ManualResetEventSlim();
        PackageResult? resultA = null;
        var threadA = new Thread(() =>
        {
            resultA = ReviewPackageBuilder.Build(
                Options() with
                {
                    StepHook = step =>
                    {
                        if (step == PublishStep.LockAcquired)
                        {
                            aHoldsLock.Set();
                            releaseA.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
                        }
                    },
                },
                Sanitizer());
        });
        threadA.Start();
        Assert.True(aHoldsLock.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));

        var resultB = ReviewPackageBuilder.Build(Options(), Sanitizer());
        releaseA.Set();
        threadA.Join();

        Assert.False(resultB.Success);
        Assert.Contains(resultB.Errors, e => e.Contains("em andamento", StringComparison.Ordinal));
        Assert.True(resultA!.Success, string.Join("; ", resultA.Errors));
        Assert.Equal([$"{PackageName}.zip", $"{PackageName}.zip.sha256"], OutputFiles());
        Assert.Equal(PublicationState.Complete, Publication.Inspect(Output, PackageName).State);
    }

    public static TheoryData<PublishStep> InterruptibleSteps() =>
    [
        PublishStep.ZipPartialWritten, PublishStep.Verified, PublishStep.HashPartialWritten,
        PublishStep.MarkerWritten, PublishStep.ZipRenamed, PublishStep.HashRenamed,
    ];

    private (string ForeignPartial, string OtherZip, string OtherSidecar) PlaceForeignFiles()
    {
        Directory.CreateDirectory(Output);
        var foreignPartial = Path.Combine(Output, $"{PackageName}.zip.outraexecucao.partial");
        var otherZip = Path.Combine(Output, "KGC_Fase_00_Rev_02.zip");
        var otherSidecar = otherZip + ".sha256";
        File.WriteAllText(foreignPartial, "parcial de outra execução");
        File.WriteAllText(otherZip, "revisão anterior");
        File.WriteAllText(otherSidecar, "hash da revisão anterior");
        return (foreignPartial, otherZip, otherSidecar);
    }

    private static void AssertForeignIntact((string ForeignPartial, string OtherZip, string OtherSidecar) files)
    {
        Assert.Equal("parcial de outra execução", File.ReadAllText(files.ForeignPartial));
        Assert.Equal("revisão anterior", File.ReadAllText(files.OtherZip));
        Assert.Equal("hash da revisão anterior", File.ReadAllText(files.OtherSidecar));
    }

    [Theory]
    [MemberData(nameof(InterruptibleSteps))]
    public void Kgc010_InterrupcaoEmCadaEtapa_PreservaOutros_EEstadoIdentificavel(PublishStep step)
    {
        var foreign = PlaceForeignFiles();

        Assert.Throws<SimulatedCrashException>(() => ReviewPackageBuilder.Build(
            Options() with { StepHook = s => { if (s == step) { throw new SimulatedCrashException(); } } },
            Sanitizer()));

        AssertForeignIntact(foreign);
        var inspection = Publication.Inspect(Output, PackageName);
        var expected = step < PublishStep.MarkerWritten ? PublicationState.Absent : PublicationState.Incomplete;
        Assert.Equal(expected, inspection.State);
        Assert.Contains($"{PackageName}.zip.outraexecucao.partial", inspection.ForeignPartials);

        // Nova execução: só prossegue se o estado for Absent; nunca apaga arquivos de outras execuções.
        var retry = ReviewPackageBuilder.Build(Options(), Sanitizer());
        Assert.Equal(expected == PublicationState.Absent, retry.Success);
        AssertForeignIntact(foreign);
    }

    [Theory]
    [MemberData(nameof(InterruptibleSteps))]
    public void Kgc010_FalhaDeES_EmCadaEtapa_LimpaSomenteOQueCriou(PublishStep step)
    {
        var foreign = PlaceForeignFiles();
        var before = OutputFiles();

        var result = ReviewPackageBuilder.Build(
            Options() with { StepHook = s => { if (s == step) { throw new IOException("falha sintética"); } } },
            Sanitizer());

        Assert.False(result.Success);
        AssertForeignIntact(foreign);
        var state = Publication.Inspect(Output, PackageName).State;
        if (step < PublishStep.ZipRenamed)
        {
            Assert.Equal(PublicationState.Absent, state);
            Assert.Equal(before, OutputFiles()); // nenhum resto desta execução
        }
        else
        {
            Assert.Equal(PublicationState.Incomplete, state);
        }
    }

    [Fact]
    public void Kgc010_SidecarAdulterado_EhCorrupt_ERevisaoContinuaImutavel()
    {
        var first = ReviewPackageBuilder.Build(Options(), Sanitizer());
        Assert.True(first.Success);
        File.WriteAllText(Path.Combine(Output, $"{PackageName}.zip.sha256"), "0000  outro.zip\n");

        Assert.Equal(PublicationState.Corrupt, Publication.Inspect(Output, PackageName).State);
        var second = ReviewPackageBuilder.Build(Options(), Sanitizer());
        Assert.False(second.Success);
        Assert.Contains(second.Errors, e => e.Contains("Corrupt", StringComparison.Ordinal));
    }

    // ======================= KGC-011 =======================

    private static string FixtureReport(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", "reports", "xunit-amostra", name);

    private void WritePair(string module, JsonObject ctrf, System.Xml.Linq.XDocument? junit)
    {
        var dir = Path.Combine(Evidence, "test-results", module);
        Directory.CreateDirectory(dir);
        Write(Path.Combine(dir, "tests.ctrf.json"), ctrf.ToJsonString());
        junit?.Save(Path.Combine(dir, "tests.junit.xml"));
    }

    [Fact]
    public void Kgc011_RelatorioRealDoXunit_ComCasoIgnorado_TotaisPorStatusConferidos()
    {
        var dir = Path.Combine(Evidence, "test-results", "Amostra");
        Directory.CreateDirectory(dir);
        File.Copy(FixtureReport("sample.ctrf.json"), Path.Combine(dir, "tests.ctrf.json"));
        File.Copy(FixtureReport("sample.junit.xml"), Path.Combine(dir, "tests.junit.xml"));

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        using var manifest = JsonDocument.Parse(Entry(ReadZip(result.ZipPath!), "REVIEW_MANIFEST.json"));
        var summary = manifest.RootElement.GetProperty("testSummary");
        Assert.Equal("FAIL", summary.GetProperty("status").GetString()); // há um caso reprovado intencional
        Assert.Equal(3, summary.GetProperty("total").GetInt32());
        Assert.Equal(1, summary.GetProperty("passed").GetInt32());
        Assert.Equal(1, summary.GetProperty("failed").GetInt32());
        Assert.Equal(1, summary.GetProperty("skipped").GetInt32());
        var pair = Assert.Single(manifest.RootElement.GetProperty("testReports").GetProperty("pairs").EnumerateArray());
        Assert.Equal("evidence/test-results/Amostra", pair.GetProperty("id").GetString());
        Assert.Contains(manifest.RootElement.GetProperty("testReports").GetProperty("plannedAbsentFormats").EnumerateArray(), f => f.GetProperty("format").GetString() == "trx");
    }

    public static TheoryData<string> Defects() =>
    [
        "ctrf-sem-lista-de-casos", "ctrf-soma-inconsistente", "ctrf-contagem-negativa", "ctrf-lista-difere-do-total",
        "ctrf-status-difere", "ctrf-sem-identificacao-de-suite", "ctrf-ilegivel", "ctrf-duplicado", "junit-ausente",
        "junit-casos-difere", "par-de-suites-diferentes", "trx-declarado-ausente-presente", "junit-sem-atributo",
    ];

    [Theory]
    [MemberData(nameof(Defects))]
    public void Kgc011_RelatorioInvalidoOuInconsistente_NuncaProduzPass_ImpedePublicacao(string defect)
    {
        var ctrf = ReportFactory.Ctrf("suite.dll", 3, 0, 1);
        var junit = ReportFactory.Junit("suite.dll", 3, 0, 1);
        var summary = ctrf["results"]!["summary"]!;
        switch (defect)
        {
            case "ctrf-sem-lista-de-casos": ctrf["results"]!.AsObject().Remove("tests"); break;
            case "ctrf-soma-inconsistente": summary["tests"] = 5; break;
            case "ctrf-contagem-negativa": summary["skipped"] = -1; summary["passed"] = 5; break;
            case "ctrf-lista-difere-do-total": ctrf["results"]!["tests"]!.AsArray().RemoveAt(0); break;
            case "ctrf-status-difere": ctrf["results"]!["tests"]![0]!["status"] = "skipped"; break;
            case "ctrf-sem-identificacao-de-suite": ctrf["results"]!["extra"]!.AsObject().Remove("suites"); break;
            case "par-de-suites-diferentes": junit = ReportFactory.Junit("outra.dll", 3, 0, 1); break;
            case "junit-casos-difere": junit.Root!.Element("testsuite")!.SetAttributeValue("tests", 5); junit.Root.SetAttributeValue("tests", 5); break;
            case "junit-sem-atributo": junit.Root!.Element("testsuite")!.SetAttributeValue("skipped", null); break;
            case "junit-ausente": junit = null; break;
        }

        WritePair("Modulo", ctrf, junit);
        switch (defect)
        {
            case "ctrf-ilegivel":
                Write(Path.Combine(Evidence, "test-results", "Modulo", "tests.ctrf.json"), "{ \"results\": ");
                break;
            case "ctrf-duplicado":
                Write(Path.Combine(Evidence, "test-results", "Modulo", "copia.ctrf.json"), ctrf.ToJsonString());
                break;
            case "trx-declarado-ausente-presente":
                Write(Path.Combine(Evidence, "test-results", "Modulo", "tests.trx"), "<TestRun />");
                break;
        }

        var result = ReviewPackageBuilder.Build(Options(), Sanitizer());

        Assert.False(result.Success);
        Assert.NotEmpty(result.Errors);
        AssertNoArtifacts();
    }

    [Fact]
    public void Kgc011_AusenciaPlanejadaDeJUnit_DeclaradaNoManifesto()
    {
        WritePair("Modulo", ReportFactory.Ctrf("suite.dll", 2, 0, 0), junit: null);

        var result = ReviewPackageBuilder.Build(
            Options() with { PlannedAbsentReportFormats = [new("trx", "não produzido"), new("junit", "ausência planejada sintética")] },
            Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        using var manifest = JsonDocument.Parse(Entry(ReadZip(result.ZipPath!), "REVIEW_MANIFEST.json"));
        Assert.Contains(manifest.RootElement.GetProperty("testReports").GetProperty("plannedAbsentFormats").EnumerateArray(), f => f.GetProperty("format").GetString() == "junit");
        Assert.Equal("PASS", manifest.RootElement.GetProperty("testSummary").GetProperty("status").GetString());
    }

    [Fact]
    public void Kgc011_ResumoComErroDeValidacao_EhInvalid_NuncaPass()
    {
        var pairs = new[] { new ReportPair("m", "m/tests.ctrf.json", "m/tests.junit.xml", 5, 5, 0, 0, 0, 0) };

        Assert.Equal("PASS", TestReportValidator.Summarize(pairs, []).Status);
        Assert.Equal("INVALID", TestReportValidator.Summarize(pairs, ["qualquer erro"]).Status);
        Assert.Equal("NOT_RUN", TestReportValidator.Summarize([], []).Status);
    }

    // ======================= KGC-013 =======================

    private static void SkipOnWindows()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("teste usa /bin/sh; equivalente Windows NOT_RUN.");
        }
    }

    [Fact]
    public void Kgc013_SaidaIlimitada_ParaNoLimite_ProcessoEncerrado()
    {
        SkipOnWindows();
        var clock = Stopwatch.StartNew();

        var result = BoundedProcess.Run("/bin/sh", Work, ["-c", "yes saida-sintetica"], maxStdOutBytes: 100_000, TimeSpan.FromSeconds(20));

        Assert.Equal(BoundedRunStatus.OutputLimitExceeded, result.Status);
        Assert.True(result.StdOut.Length <= 100_000);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), $"demorou {clock.Elapsed}");
    }

    [Fact]
    public void Kgc013_PrazoExpirado_ProcessoEncerrado()
    {
        SkipOnWindows();
        var clock = Stopwatch.StartNew();

        var result = BoundedProcess.Run("/bin/sh", Work, ["-c", "sleep 30"], 1000, TimeSpan.FromSeconds(1));

        Assert.Equal(BoundedRunStatus.TimedOut, result.Status);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"demorou {clock.Elapsed}");
    }

    [Fact]
    public void Kgc013_StderrVolumoso_NaoBloqueia_NemEhMaterializado()
    {
        SkipOnWindows();

        var result = BoundedProcess.Run("/bin/sh", Work, ["-c", "head -c 3000000 /dev/zero 1>&2; echo fim"], 1000, TimeSpan.FromSeconds(20));

        Assert.Equal(BoundedRunStatus.Completed, result.Status);
        Assert.Equal("fim\n", System.Text.Encoding.UTF8.GetString(result.StdOut));
        Assert.True(result.StdErrBytes > 0);
    }

    [Fact]
    public void Kgc013_DiffAcimaDoLimite_ExcluidoComDiagnostico_ProtocoloPreservado()
    {
        InitGitOrSkip();
        Commit("base");
        var baseCommit = GitOutput("rev-parse", "HEAD");
        Write(Path.Combine(Root, "src", "Grande.cs"), string.Concat(Enumerable.Repeat("// linha sintética de diff grande\n", 2000)));
        Commit("grande");

        var result = ReviewPackageBuilder.Build(Options("git", baseCommit) with { GitMaxOutputBytes = 8_000 }, Sanitizer());

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var zip = ReadZip(result.ZipPath!);
        var note = Entry(zip, "changes/DIFF_EXCLUDED.md");
        Assert.Contains("excedeu o limite", note, StringComparison.Ordinal);
        Assert.DoesNotContain($"{PackageName}/changes/diff.patch", zip.Keys);
        Assert.Contains($"{PackageName}/REVIEW_MANIFEST.json", zip.Keys);
        Assert.Contains($"{PackageName}/REVIEW_SUMMARY.md", zip.Keys);
    }

    [Fact]
    public void Kgc013_ListagemDoCommitAcimaDoLimite_DiagnosticoExplicito_SemArtefatos()
    {
        InitGitOrSkip();
        Commit("base");

        var result = ReviewPackageBuilder.Build(Options("git") with { GitMaxOutputBytes = 200 }, Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("ls-tree", StringComparison.Ordinal) && e.Contains("excedeu o limite", StringComparison.Ordinal));
        AssertNoArtifacts();
    }

    [Theory]
    [InlineData("arquivos")]
    [InlineData("git")]
    [InlineData("evidencias")]
    public void Kgc013_CatalogoGrande_EnumeracaoInterrompidaNoLimite(string mode)
    {
        for (var i = 0; i < 150; i++)
        {
            Write(Path.Combine(mode == "evidencias" ? Evidence : Path.Combine(Root, "src", "muitos"), $"f{i:D3}.{(mode == "evidencias" ? "log" : "cs")}"), "x");
        }

        string? git = null;
        if (mode == "git")
        {
            InitGitOrSkip();
            Commit("muitos");
            git = "git";
        }

        var result = ReviewPackageBuilder.Build(Options(git) with { MaxEnumeratedEntries = 100 }, Sanitizer());

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("limite de enumeração", StringComparison.Ordinal) || e.Contains("enumeração", StringComparison.Ordinal));
        AssertNoArtifacts();
    }
}
