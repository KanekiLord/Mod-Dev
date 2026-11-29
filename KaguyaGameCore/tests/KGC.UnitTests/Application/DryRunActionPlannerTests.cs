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

    [Fact]
    public void JogoNaoCadastrado_NenhumaAcaoNoJogo()
    {
        var plan = Plan(TestData.Profile(ProfileMode.Leve, gamePath: null), TestData.Game());

        Assert.Equal(GameDetectionStatus.NotRegistered, plan.Detection.Status);
        Assert.Empty(plan.Actions);
    }

    [Fact]
    public void JogoNaoEmExecucao_NenhumaAcaoNoJogo()
    {
        var plan = Plan(TestData.Profile(ProfileMode.Leve, rules: []), TestData.Browser());

        Assert.Equal(GameDetectionStatus.NotRunning, plan.Detection.Status);
        Assert.Empty(plan.Actions);
    }

    [Fact]
    public void DuasInstanciasDoJogo_Ambiguo_NenhumaAcaoNoJogo()
    {
        var plan = Plan(TestData.Profile(ProfileMode.Leve), TestData.Game(), TestData.Proc(5001, "jogo.exe", TestData.GamePath));

        Assert.Equal(GameDetectionStatus.Ambiguous, plan.Detection.Status);
        Assert.Null(plan.Detection.Game);
        Assert.Empty(plan.Actions);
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
        var plan = Plan(TestData.Profile(), TestData.Browser());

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
        var plan = Plan(TestData.Profile(), TestData.Browser(current));

        Assert.Equal(expected, Assert.Single(plan.Actions).Disposition);
    }

    [Fact]
    public void EcoQoS_ComEstadoLegivel_PreservaBitsDesconhecidos()
    {
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: new PowerThrottlingState(0x4, 0x4));

        var action = Assert.Single(Plan(TestData.Profile(), sync).Actions);

        Assert.Equal(PlanDisposition.EligibleAfterConsent, action.Disposition);
        Assert.Equal(new PowerThrottlingState(0x5, 0x5), action.Proposal.DesiredState);
    }

    [Fact]
    public void EcoQoS_ComEstadoIlegivel_Descartado()
    {
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: null);

        Assert.Equal(PlanDisposition.SkippedByPlanner, Assert.Single(Plan(TestData.Profile(), sync).Actions).Disposition);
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

        var action = Assert.Single(Plan(profile, TestData.Proc(6000, "Discord.exe", discordPath)).Actions);

        Assert.Equal(PlanDisposition.BlockedByPolicy, action.Disposition);
        Assert.Equal(DenialReason.PreservedApp, action.Decision!.Reason);
    }
}
