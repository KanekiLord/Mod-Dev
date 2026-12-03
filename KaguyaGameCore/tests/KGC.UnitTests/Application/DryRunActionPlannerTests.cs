using KGC.Application.Detection;
using KGC.Application.Planning;
using KGC.Application.Ports;
using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;
using KGC.Domain.Safety;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Application;

[Trait("Category", "Unit")]
public sealed class DryRunActionPlannerTests
{
    private static readonly DryRunActionPlanner Planner = new(new ManualPathGameDetector(), new DefaultSafetyPolicy(), new FakeClock());

    private static ActionPlan Plan(GameProfile profile, params ProcessSnapshot[] processes) =>
        Planner.Plan(new PlanningRequest(profile, new InventorySnapshot(new DateTimeOffset(TestData.T0), "teste", true, TestData.UserSession, processes), [], []));

    [Fact]
    public void TodoPlano_EhDryRun_ETodaPropostaExigeConsentimentoERollback()
    {
        var plan = Plan(TestData.Profile(), TestData.Game(), TestData.Browser());

        Assert.True(plan.IsDryRun);
        Assert.NotEmpty(plan.Actions);
        Assert.All(plan.Actions, a =>
        {
            Assert.True(a.Proposal.RequiresConsent);
            Assert.False(a.Proposal.RequiresElevation);
            Assert.Equal(RollbackCapability.CompareAndRestore, a.Proposal.Rollback);
            Assert.NotEmpty(a.Proposal.Preconditions);
        });
    }

    public static TheoryData<string> SemSessaoConfirmada() => ["nao-cadastrado", "parado", "ambiguo"];

    private static ActionPlan PlanSemSessao(string caso)
    {
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: new PowerThrottlingState(0, 0));
        return caso switch
        {
            "nao-cadastrado" => Plan(TestData.Profile(gamePath: null), TestData.Game(), TestData.Browser(), sync),
            "parado" => Plan(TestData.Profile(), TestData.Browser(), sync),
            _ => Plan(TestData.Profile(), TestData.Game(), TestData.Proc(5001, "jogo.exe", TestData.GamePath), TestData.Browser(), sync),
        };
    }

    [Theory]
    [MemberData(nameof(SemSessaoConfirmada))]
    public void SemSessaoConfirmada_ZeroAcoesElegiveis_SomenteSugestoesInformativas(string caso)
    {
        var plan = PlanSemSessao(caso);

        Assert.False(plan.SessionConfirmed);
        Assert.Null(plan.Detection.Game);
        Assert.DoesNotContain(plan.Actions, a => a.Disposition == PlanDisposition.EligibleAfterConsent);
        Assert.Equal(2, plan.Actions.Count(a => a.Disposition == PlanDisposition.InformationalOnly));
        Assert.All(plan.Actions, a => Assert.Equal(PlanDisposition.InformationalOnly, a.Disposition));
        Assert.Contains(plan.Notes, n => n.Contains("sugestões informativas", StringComparison.Ordinal));
    }

    public static TheoryData<string> CandidatosNaoConfirmaveis() => ["outra-sessao", "dono-desconhecido", "sem-classificacao"];

    [Theory]
    [MemberData(nameof(CandidatosNaoConfirmaveis))]
    public void CandidatoPorCaminhoNaoAutorizavel_ZeroElegiveis_SessaoNaoConfirmada(string caso)
    {
        var candidate = caso switch
        {
            "outra-sessao" => TestData.Proc(5000, "jogo.exe", TestData.GamePath, session: 2),
            "dono-desconhecido" => TestData.Proc(5000, "jogo.exe", TestData.GamePath, owner: ProcessOwnerKind.Unknown),
            _ => TestData.Proc(5000, "jogo.exe", TestData.GamePath, category: ProcessCategory.Unverified),
        };

        var plan = Plan(TestData.Profile(), candidate, TestData.Browser());

        Assert.Equal(GameDetectionStatus.CandidateNotAuthorizable, plan.Detection.Status);
        Assert.Null(plan.Detection.Confirmation);
        Assert.Single(plan.Detection.Candidates);
        Assert.False(plan.SessionConfirmed);
        Assert.DoesNotContain(plan.Actions, a => a.Disposition == PlanDisposition.EligibleAfterConsent);
    }

    [Fact]
    public void ConfirmacaoDoPlano_EhAMesmaUsadaPelaPolitica()
    {
        var plan = Plan(TestData.Profile(), TestData.Game(), TestData.Browser());

        Assert.True(plan.SessionConfirmed);
        Assert.NotNull(plan.Detection.Confirmation);
        Assert.Equal(plan.Detection.Confirmation!.Game, plan.Detection.Game);
        Assert.Equal("perfil-teste", plan.Detection.Confirmation.ProfileId);
    }

    /// <summary>Detector alternativo que devolve um resultado fixo (KGC-019).</summary>
    private sealed class FixedDetector(GameDetectionResult result) : IGameDetector
    {
        public GameDetectionResult Detect(GameProfile profile, InventorySnapshot snapshot) => result;
    }

    public static TheoryData<string> RetornosIncoerentes() =>
    [
        "confirmado-sem-confirmacao", "parado-com-confirmacao", "jogo-ausente-do-instantaneo", "instantaneo-nao-autorizavel", "outro-perfil",
    ];

    [Theory]
    [MemberData(nameof(RetornosIncoerentes))]
    public void RetornoIncoerenteDeDetectorAlternativo_NaoEhPromovido(string caso)
    {
        var profile = TestData.Profile();
        var game = TestData.Game();
        var processes = new List<ProcessSnapshot> { game, TestData.Browser() };
        var confirmation = TestData.Confirm(profile, game.Identity);
        GameDetectionResult result;
        switch (caso)
        {
            case "confirmado-sem-confirmacao":
                result = new(GameDetectionStatus.Confirmed, null, [game.Identity], "x");
                break;
            case "parado-com-confirmacao":
                result = new(GameDetectionStatus.NotRunning, confirmation, [], "x");
                break;
            case "jogo-ausente-do-instantaneo":
                processes.RemoveAt(0);
                result = new(GameDetectionStatus.Confirmed, confirmation, [game.Identity], "x");
                break;
            case "instantaneo-nao-autorizavel":
                processes[0] = game with { VerifiedCategory = ProcessCategory.Unverified };
                result = new(GameDetectionStatus.Confirmed, confirmation, [game.Identity], "x");
                break;
            default:
                result = new(GameDetectionStatus.Confirmed, TestData.Confirm(profile with { Id = "outro" }, game.Identity), [game.Identity], "x");
                break;
        }

        var planner = new DryRunActionPlanner(new FixedDetector(result), new DefaultSafetyPolicy(), new FakeClock());
        var plan = planner.Plan(new PlanningRequest(profile, new InventorySnapshot(new DateTimeOffset(TestData.T0), "teste", true, TestData.UserSession, processes), [], []));

        Assert.Equal(GameDetectionStatus.Inconsistent, plan.Detection.Status);
        Assert.Null(plan.Detection.Confirmation);
        Assert.False(plan.SessionConfirmed);
        Assert.DoesNotContain(plan.Actions, a => a.Disposition == PlanDisposition.EligibleAfterConsent);
    }

    [Fact]
    public void RetornoCoerenteDeDetectorAlternativo_EhAceito()
    {
        var profile = TestData.Profile();
        var game = TestData.Game();
        var result = new GameDetectionResult(GameDetectionStatus.Confirmed, TestData.Confirm(profile, game.Identity), [game.Identity], "ok");
        var planner = new DryRunActionPlanner(new FixedDetector(result), new DefaultSafetyPolicy(), new FakeClock());

        var plan = planner.Plan(new PlanningRequest(profile, new InventorySnapshot(new DateTimeOffset(TestData.T0), "teste", true, TestData.UserSession, [game, TestData.Browser()]), [], []));

        Assert.True(plan.SessionConfirmed);
        Assert.Contains(plan.Actions, a => a.Disposition == PlanDisposition.EligibleAfterConsent);
    }

    [Fact]
    public void SessaoConfirmada_MantemRotaDasRegrasPermitidas()
    {
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: new PowerThrottlingState(0, 0));

        var plan = Plan(TestData.Profile(), TestData.Game(), TestData.Browser(), sync);

        Assert.True(plan.SessionConfirmed);
        Assert.Equal(3, plan.Actions.Count(a => a.Disposition == PlanDisposition.EligibleAfterConsent));
        Assert.DoesNotContain(plan.Actions, a => a.Disposition == PlanDisposition.InformationalOnly);
    }

    [Fact]
    public void JogoNaoCadastrado_StatusDeteccao()
    {
        Assert.Equal(GameDetectionStatus.NotRegistered, PlanSemSessao("nao-cadastrado").Detection.Status);
        Assert.Equal(GameDetectionStatus.NotRunning, PlanSemSessao("parado").Detection.Status);
        Assert.Equal(GameDetectionStatus.Ambiguous, PlanSemSessao("ambiguo").Detection.Status);
    }

    [Fact]
    public void JogoConfirmado_PropoeAboveNormal_Elegivel()
    {
        var game = TestData.Game();
        var plan = Plan(TestData.Profile(ProfileMode.Leve), game);

        var action = Assert.Single(plan.Actions);
        Assert.Equal(ActionKind.SetProcessPriority, action.Proposal.Kind);
        Assert.Equal(new PriorityState(PriorityClass.Normal), action.Proposal.ObservedState);
        Assert.Equal(new PriorityState(PriorityClass.AboveNormal), action.Proposal.DesiredState);
        Assert.Equal(PlanDisposition.EligibleAfterConsent, action.Disposition);
        Assert.True(game.Identity.IsSameInstanceAs(action.Proposal.TargetProcess!));
    }

    [Fact]
    public void JogoJaAboveNormal_SemMudanca()
    {
        var plan = Plan(TestData.Profile(ProfileMode.Leve), TestData.Game(PriorityClass.AboveNormal));

        Assert.Equal(PlanDisposition.NoChangeNeeded, Assert.Single(plan.Actions).Disposition);
    }

    [Theory]
    [InlineData(PriorityClass.High)]
    [InlineData(PriorityClass.BelowNormal)]
    public void JogoComPrioridadeDefinidaPeloUsuario_Preservada(PriorityClass current)
    {
        var plan = Plan(TestData.Profile(ProfileMode.Leve), TestData.Game(current));

        Assert.Equal(PlanDisposition.SkippedByPlanner, Assert.Single(plan.Actions).Disposition);
    }

    [Fact]
    public void SegundoPlanoNormal_PropoeBelowNormal()
    {
        var plan = Plan(TestData.Profile(gamePriority: PriorityClass.Normal), TestData.Game(), TestData.Browser());

        var action = Assert.Single(plan.Actions);
        Assert.Equal(new PriorityState(PriorityClass.BelowNormal), action.Proposal.DesiredState);
        Assert.Equal(PlanDisposition.EligibleAfterConsent, action.Disposition);
    }

    [Theory]
    [InlineData(PriorityClass.BelowNormal, PlanDisposition.NoChangeNeeded)]
    [InlineData(PriorityClass.AboveNormal, PlanDisposition.SkippedByPlanner)]
    [InlineData(PriorityClass.High, PlanDisposition.SkippedByPlanner)]
    [InlineData(PriorityClass.Idle, PlanDisposition.SkippedByPlanner)]
    public void SegundoPlanoForaDeNormal_NaoSobrescreve(PriorityClass current, PlanDisposition expected)
    {
        var plan = Plan(TestData.Profile(gamePriority: PriorityClass.Normal), TestData.Game(), TestData.Browser(current));

        Assert.Equal(expected, Assert.Single(plan.Actions).Disposition);
    }

    [Fact]
    public void EcoQoS_ComEstadoLegivel_PreservaBitsDesconhecidos()
    {
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: new PowerThrottlingState(0x4, 0x4));

        var action = Assert.Single(Plan(TestData.Profile(gamePriority: PriorityClass.Normal), TestData.Game(), sync).Actions);

        Assert.Equal(PlanDisposition.EligibleAfterConsent, action.Disposition);
        Assert.Equal(new PowerThrottlingState(0x5, 0x5), action.Proposal.DesiredState);
    }

    [Fact]
    public void EcoQoS_ComEstadoIlegivel_Descartado()
    {
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: null);

        Assert.Equal(PlanDisposition.SkippedByPlanner, Assert.Single(Plan(TestData.Profile(gamePriority: PriorityClass.Normal), TestData.Game(), sync).Actions).Disposition);
    }

    [Fact]
    public void ProcessosNaoAutorizados_NaoGeramPropostas()
    {
        var plan = Plan(
            TestData.Profile(),
            TestData.Proc(900, "svchost.exe", @"C:\Windows\System32\svchost.exe"),
            TestData.Proc(8000, "desconhecido.exe", @"C:\KGC-Fixture\X\desconhecido.exe"));

        Assert.Empty(plan.Actions);
    }

    [Fact]
    public void ModoDiagnostico_PropostasVisiveis_TodasBloqueadas()
    {
        var plan = Plan(TestData.Profile(ProfileMode.Diagnostico), TestData.Game(), TestData.Browser());

        Assert.Equal(2, plan.Actions.Count);
        Assert.All(plan.Actions, a =>
        {
            Assert.Equal(PlanDisposition.BlockedByPolicy, a.Disposition);
            Assert.Equal(DenialReason.DiagnosticMode, a.Decision!.Reason);
        });
    }

    [Fact]
    public void PlanejadorReavaliaPolitica_RegraDoPerfilNaoContornaPreservacao()
    {
        var discordPath = @"C:\KGC-Fixture\Discord\Discord.exe";
        var profile = TestData.Profile(rules: [new BackgroundActionRule(WindowsPath.Parse(discordPath), BackgroundAction.BelowNormalPriority)]);

        var action = Assert.Single(Plan(profile with { GamePriority = PriorityClass.Normal }, TestData.Game(), TestData.Proc(6000, "Discord.exe", discordPath)).Actions);

        Assert.Equal(PlanDisposition.BlockedByPolicy, action.Disposition);
        Assert.Equal(DenialReason.PreservedApp, action.Decision!.Reason);
    }
}
