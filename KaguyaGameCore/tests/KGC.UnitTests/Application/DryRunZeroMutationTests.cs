using KGC.Application.Detection;
using KGC.Application.Planning;
using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Safety;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Application;

/// <summary>Prova, com o adaptador falso, que o caminho dry-run nunca chama operações mutantes.</summary>
[Trait("Category", "Unit")]
[Trait("Category", "Safety")]
public sealed class DryRunZeroMutationTests
{
    [Fact]
    public async Task PlanDryRun_NaoChamaNenhumaOperacaoMutante_ENaoAlteraEstado()
    {
        var system = new FakeProcessSystem();
        system.Add(TestData.Game());
        system.Add(TestData.Browser());
        system.Add(TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: new PowerThrottlingState(0, 0)));

        var planner = new DryRunActionPlanner(new ManualPathGameDetector(), new DefaultSafetyPolicy(), new FakeClock());
        var useCase = new PlanDryRunUseCase(system, planner);

        var plan = await useCase.ExecuteAsync(TestData.Profile(), [], [], TestContext.Current.CancellationToken);

        Assert.Equal(3, plan.Actions.Count(a => a.Disposition == PlanDisposition.EligibleAfterConsent));
        Assert.Equal(1, system.CaptureCalls);
        Assert.Equal(0, system.MutationCalls);
        Assert.Equal(PriorityClass.Normal, system.PriorityOf(5000));
        Assert.Equal(PriorityClass.Normal, system.PriorityOf(7000));
    }

    [Fact]
    public void CasoDeUsoDryRun_NaoRecebePortaMutante()
    {
        var parameterTypes = typeof(PlanDryRunUseCase).GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType)
            .ToList();
        var plannerParameters = typeof(DryRunActionPlanner).GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType);

        Assert.DoesNotContain(parameterTypes.Concat(plannerParameters), t => t == typeof(KGC.Application.Ports.IActionExecutor) || t == typeof(KGC.Application.Ports.IPowerPlanAdapter));
    }
}
