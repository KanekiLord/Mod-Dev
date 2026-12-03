using System.Text.Json;
using KGC.Cli;

namespace KGC.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class CliEndToEndTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var code = KgcCli.Run(args, stdout, stderr);
        return (code, stdout.ToString(), stderr.ToString());
    }

    [Fact]
    public void Doctor_Json_DeclaraSomenteLeitura_ESemDadosPessoais()
    {
        var (code, output, _) = Run("doctor", "--json");

        Assert.Equal(KgcCli.ExitOk, code);
        using var doc = JsonDocument.Parse(output);
        var safety = doc.RootElement.GetProperty("safety");
        Assert.Equal("SomenteLeitura", safety.GetProperty("mode").GetString());
        Assert.Equal(0, safety.GetProperty("mutatingAdaptersRegistered").GetInt32());
        AssertNoWholeWord(Environment.MachineName, output);
        if (Environment.UserName is not ("root" or "runner"))
        {
            AssertNoWholeWord(Environment.UserName, output);
        }
    }

    private static void AssertNoWholeWord(string word, string text)
    {
        // Mesma regra do sanitizador de evidências: nomes com menos de 3 caracteres não são verificáveis sem falso positivo.
        if (word.Length >= 3)
        {
            Assert.DoesNotMatch($@"(?i)(?<![\p{{L}}\p{{N}}]){System.Text.RegularExpressions.Regex.Escape(word)}(?![\p{{L}}\p{{N}}])", text);
        }
    }

    [Fact]
    public void Plan_SemDryRun_EhRecusado()
    {
        var (code, _, err) = Run("plan", "--snapshot", Fixture("snapshot-sessao-minecraft.json"), "--profile", Fixture("profile-minecraft-gamer.json"));

        Assert.Equal(KgcCli.ExitUsage, code);
        Assert.Contains("--dry-run", err, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_DryRun_FixturePrincipal_ResultadoEsperado()
    {
        var (code, output, err) = Run("plan", "--dry-run", "--json", "--snapshot", Fixture("snapshot-sessao-minecraft.json"), "--profile", Fixture("profile-minecraft-gamer.json"));

        Assert.True(code == KgcCli.ExitOk, err);
        using var doc = JsonDocument.Parse(output);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("isDryRun").GetBoolean());
        Assert.True(root.GetProperty("sessionConfirmed").GetBoolean());
        Assert.True(root.GetProperty("inputIsSynthetic").GetBoolean());
        Assert.Equal("Confirmed", root.GetProperty("gameDetection").GetString());
        Assert.Equal(5000, root.GetProperty("gamePid").GetInt32());

        var summary = root.GetProperty("summary");
        Assert.Equal(0, summary.GetProperty("actionsExecuted").GetInt32());
        Assert.Equal(3, summary.GetProperty("eligibleAfterConsent").GetInt32());
        Assert.Equal(1, summary.GetProperty("blockedByPolicy").GetInt32());
        Assert.Equal(1, summary.GetProperty("skippedByPlanner").GetInt32());
        Assert.Equal(1, summary.GetProperty("noChangeNeeded").GetInt32());
        Assert.Equal(0, summary.GetProperty("informationalOnly").GetInt32());

        var actions = root.GetProperty("actions").EnumerateArray().ToList();
        var blocked = Assert.Single(actions, a => a.GetProperty("disposition").GetString() == "BlockedByPolicy");
        Assert.Equal(6000, blocked.GetProperty("pid").GetInt32());
        Assert.Equal("PreservedApp", blocked.GetProperty("denialReason").GetString());

        // Nenhuma proposta para processos críticos, elevados, anti-cheat, KGC ou o outro javaw.exe.
        int[] neverTargeted = [4, 700, 712, 900, 1200, 3000, 5100, 6100, 7300, 7400, 7500, 7600];
        Assert.DoesNotContain(actions, a => neverTargeted.Contains(a.GetProperty("pid").GetInt32()));
    }

    [Fact]
    public void Plan_DryRun_JogoAusente_ZeroElegiveis_SomenteInformativas_KGC008()
    {
        var (code, output, _) = Run("plan", "--dry-run", "--json", "--snapshot", Fixture("snapshot-sessao-minecraft.json"), "--profile", Fixture("profile-jogo-ausente.json"));

        Assert.Equal(KgcCli.ExitOk, code);
        using var doc = JsonDocument.Parse(output);
        var root = doc.RootElement;
        Assert.Equal(2, root.GetProperty("schemaVersion").GetInt32());
        Assert.False(root.GetProperty("sessionConfirmed").GetBoolean());
        Assert.Equal("NotRunning", root.GetProperty("gameDetection").GetString());
        var summary = root.GetProperty("summary");
        Assert.Equal(0, summary.GetProperty("eligibleAfterConsent").GetInt32());
        Assert.Equal(3, summary.GetProperty("informationalOnly").GetInt32());
        Assert.Equal(summary.GetProperty("total").GetInt32(), summary.GetProperty("informationalOnly").GetInt32());
    }

    [Fact]
    public void Plan_DryRun_CandidatoSemClassificacaoPositiva_SessaoNaoConfirmada_KGC014()
    {
        var snapshot = File.ReadAllText(Fixture("snapshot-sessao-minecraft.json"))
            .Replace("\"parentPid\": 4900, \"verifiedCategory\": \"UserApplication\"", "\"parentPid\": 4900, \"verifiedCategory\": \"Unverified\"", StringComparison.Ordinal);
        Assert.Contains("\"parentPid\": 4900, \"verifiedCategory\": \"Unverified\"", snapshot, StringComparison.Ordinal);
        var path = Path.Combine(Path.GetTempPath(), $"kgc-snapshot-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, snapshot);
            var (code, output, _) = Run("plan", "--dry-run", "--json", "--snapshot", path, "--profile", Fixture("profile-minecraft-gamer.json"));

            Assert.Equal(KgcCli.ExitOk, code);
            using var doc = JsonDocument.Parse(output);
            Assert.Equal("CandidateNotAuthorizable", doc.RootElement.GetProperty("gameDetection").GetString());
            Assert.False(doc.RootElement.GetProperty("sessionConfirmed").GetBoolean());
            Assert.Equal(0, doc.RootElement.GetProperty("summary").GetProperty("eligibleAfterConsent").GetInt32());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Plan_DryRun_ModoDiagnostico_TudoBloqueado()
    {
        var (code, output, _) = Run("plan", "--dry-run", "--json", "--snapshot", Fixture("snapshot-sessao-minecraft.json"), "--profile", Fixture("profile-diagnostico.json"));

        Assert.Equal(KgcCli.ExitOk, code);
        using var doc = JsonDocument.Parse(output);
        Assert.All(
            doc.RootElement.GetProperty("actions").EnumerateArray().Where(a => a.GetProperty("disposition").GetString() != "NoChangeNeeded"),
            a => Assert.Equal("DiagnosticMode", a.GetProperty("denialReason").GetString()));
        Assert.Equal(0, doc.RootElement.GetProperty("summary").GetProperty("eligibleAfterConsent").GetInt32());
    }

    [Fact]
    public void Plan_PerfilPerigoso_EhRejeitadoComCodigo1()
    {
        var (code, _, err) = Run("plan", "--dry-run", "--snapshot", Fixture("snapshot-sessao-minecraft.json"), "--profile", Fixture("profile-invalido-high.json"));

        Assert.Equal(KgcCli.ExitInvalidInput, code);
        Assert.Contains("gamePriority", err, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_ArquivoInexistente_EhErroDeEntrada()
    {
        var (code, _, _) = Run("plan", "--dry-run", "--snapshot", Fixture("nao-existe.json"), "--profile", Fixture("profile-minecraft-gamer.json"));

        Assert.Equal(KgcCli.ExitInvalidInput, code);
    }

    [Fact]
    public void ComandoInexistente_EhErroDeUso()
    {
        var (code, _, _) = Run("restore");

        Assert.Equal(KgcCli.ExitUsage, code);
    }

    [Fact]
    public void Plan_Texto_MostraAvisoDeEntradaSintetica()
    {
        var (code, output, _) = Run("plan", "--dry-run", "--snapshot", Fixture("snapshot-sessao-minecraft.json"), "--profile", Fixture("profile-minecraft-gamer.json"));

        Assert.Equal(KgcCli.ExitOk, code);
        Assert.Contains("entrada sintética", output, StringComparison.Ordinal);
        Assert.Contains("executadas: 0", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Doctor_Json_Fase1_DeclaraEscopoDoInteropESondagens()
    {
        var (code, output, _) = Run("doctor", "--json");

        Assert.Equal(KgcCli.ExitOk, code);
        using var doc = JsonDocument.Parse(output);
        var root = doc.RootElement;
        Assert.Equal(2, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("01-diagnostico", root.GetProperty("phase").GetString());
        Assert.Contains("PROCESS_QUERY_LIMITED_INFORMATION", root.GetProperty("safety").GetProperty("nativeInteropScope").GetString(), StringComparison.Ordinal);
        var probes = root.GetProperty("probes").EnumerateArray().ToList();
        Assert.NotEmpty(probes);
        if (!OperatingSystem.IsWindows())
        {
            Assert.All(probes, p => Assert.Equal("NaoExecutado", p.GetProperty("status").GetString()));
            Assert.Equal(JsonValueKind.Null, root.GetProperty("safety").GetProperty("elevated").ValueKind);
        }
    }

    [Theory]
    [InlineData("inventory")]
    [InlineData("sensors")]
    public void ComandosReais_ForaDoWindows_SaoIndisponiveisComCodigo3(string command)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "verifica o comportamento fora do Windows");
        var (code, output, err) = Run(command, "--json");

        Assert.Equal(KgcCli.ExitUnsupportedPlatform, code);
        Assert.Empty(output);
        Assert.Contains("exige", err, StringComparison.Ordinal);
    }

    [Fact]
    public void PlanLive_ForaDoWindows_EhIndisponivelComCodigo3()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "verifica o comportamento fora do Windows");
        var (code, _, err) = Run("plan", "--dry-run", "--live", "--profile", Fixture("profile-minecraft-gamer.json"));

        Assert.Equal(KgcCli.ExitUnsupportedPlatform, code);
        Assert.Contains("--live exige Windows", err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Plan_ExigeExatamenteUmaOrigem(bool withSnapshot, bool withLive)
    {
        var args = new List<string> { "plan", "--dry-run", "--profile", Fixture("profile-minecraft-gamer.json") };
        if (withSnapshot)
        {
            args.AddRange(["--snapshot", Fixture("snapshot-sessao-minecraft.json")]);
        }

        if (withLive)
        {
            args.Add("--live");
        }

        var (code, _, err) = Run([.. args]);

        Assert.Equal(KgcCli.ExitUsage, code);
        Assert.Contains("exatamente uma origem", err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("100")]
    [InlineData("20000")]
    public void Sensors_IntervaloForaDaFaixa_EhErroDeUso(string value)
    {
        var (code, _, err) = Run("sensors", "--interval-ms", value);

        Assert.Equal(KgcCli.ExitUsage, code);
        Assert.Contains("--interval-ms", err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("100")]
    [InlineData("10001")]
    public void Inventory_IntervaloDeCpuForaDaFaixa_EhErroDeUso(string value)
    {
        var (code, _, err) = Run("inventory", "--cpu-interval-ms", value);

        Assert.Equal(KgcCli.ExitUsage, code);
        Assert.Contains("--cpu-interval-ms", err, StringComparison.Ordinal);
    }
}
