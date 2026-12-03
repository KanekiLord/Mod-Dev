using KGC.Application.Detection;
using KGC.Application.Inventory;
using KGC.Application.Planning;
using KGC.Application.Ports;
using KGC.Domain.Processes;
using KGC.Domain.Safety;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Application;

/// <summary>
/// Cadeia da Fase 1 com leitor nativo FALSO: inventário verificado → detecção manual por caminho exato → planejador.
/// Prova que o jogo real só é confirmado com identidade e classificação vindas da plataforma, e que o inventário da Fase 1
/// (acesso QueryLimited) nunca torna uma proposta elegível.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Category", "Safety")]
public sealed class LiveInventoryPlanningTests
{
    private static async Task<ActionPlan> PlanAsync(FakeNativeReader reader)
    {
        var classifier = new ProcessClassifier(new ClassificationEnvironment(WindowsPath.Parse(@"C:\Windows"), [WindowsPath.Parse(@"C:\KGC-Fixture\KGC")], TestData.UserSession, reader.CurrentProcessId));
        IProcessInventory inventory = new NativeProcessInventory(new ProcessInventoryAssembler(reader, classifier, new FakeClock()), "windows");
        var planner = new DryRunActionPlanner(new ManualPathGameDetector(), new DefaultSafetyPolicy(), new FakeClock());
        return await new PlanDryRunUseCase(inventory, planner).ExecuteAsync(TestData.Profile(), [], [], TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task JogoNoCaminhoDoPerfil_ComClassificacaoPositiva_EhConfirmado_MasNadaEhElegivelSemDireitoDeAlteracao()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess { Pid = 5000, EnumeratedName = "jogo.exe", Path = TestData.GamePath });
        reader.Add(new FakeNativeProcess { Pid = 7000, EnumeratedName = "navegador.exe", Path = TestData.BrowserPath });

        var plan = await PlanAsync(reader);

        Assert.False(plan.InputIsSynthetic);
        Assert.Equal(GameDetectionStatus.Confirmed, plan.Detection.Status);
        Assert.Equal(5000, plan.Detection.Game!.Pid);
        Assert.True(plan.SessionConfirmed);
        Assert.DoesNotContain(plan.Actions, a => a.Disposition == PlanDisposition.EligibleAfterConsent);
        Assert.Contains(plan.Actions, a => a.Proposal.TargetProcess?.Pid == 5000 && a.Decision?.Reason == DenialReason.InsufficientAccess);
    }

    [Theory]
    [InlineData("elevado")]
    [InlineData("outro-usuario")]
    [InlineData("sessao-0")]
    [InlineData("caminho-ilegivel")]
    public async Task JogoSemTodosOsFatosPositivos_NaoEhConfirmado(string falta)
    {
        var reader = new FakeNativeReader();
        reader.Add(falta switch
        {
            "elevado" => new FakeNativeProcess { Pid = 5000, EnumeratedName = "jogo.exe", Path = TestData.GamePath, Elevated = true },
            "outro-usuario" => new FakeNativeProcess { Pid = 5000, EnumeratedName = "jogo.exe", Path = TestData.GamePath, Owner = ProcessOwnerKind.OtherUser },
            "sessao-0" => new FakeNativeProcess { Pid = 5000, EnumeratedName = "jogo.exe", Path = TestData.GamePath, Session = 0 },
            _ => new FakeNativeProcess { Pid = 5000, EnumeratedName = "jogo.exe", Path = null },
        });

        var plan = await PlanAsync(reader);

        Assert.NotEqual(GameDetectionStatus.Confirmed, plan.Detection.Status);
        Assert.False(plan.SessionConfirmed);
        Assert.DoesNotContain(plan.Actions, a => a.Disposition == PlanDisposition.EligibleAfterConsent);
    }

    [Fact]
    public async Task MesmoNomeEmOutroCaminho_NaoEhOJogo()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess { Pid = 5000, EnumeratedName = "jogo.exe", Path = @"C:\KGC-Fixture\Copia\jogo.exe" });

        var plan = await PlanAsync(reader);

        Assert.Equal(GameDetectionStatus.NotRunning, plan.Detection.Status);
    }
}
