using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Application;

/// <summary>
/// Contrato que todo IActionExecutor deverá cumprir (Fase 3 aplicará os mesmos cenários ao adaptador
/// real em VM autorizada). Aqui valida o adaptador falso usado pelos testes de integração das fases 2–3.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FakeProcessSystemContractTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Fact]
    public async Task PidReutilizado_NaoTocaNoOutroProcesso()
    {
        var system = new FakeProcessSystem();
        var browser = TestData.Browser();
        system.Add(browser);
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal);
        system.ReusePid(browser.Identity.Pid, "outro.exe", @"C:\KGC-Fixture\Outro\outro.exe");

        var result = await system.ApplyAsync(proposal, Ct);

        Assert.Equal(ActionOutcome.TargetGone, result.Outcome);
        Assert.Equal(PriorityClass.Normal, system.PriorityOf(browser.Identity.Pid));
    }

    [Fact]
    public async Task AcessoNegado_EhResultadoEsperado_NaoExcecao()
    {
        var system = new FakeProcessSystem { InjectedErrorCode = 5 };
        var browser = TestData.Browser();
        system.Add(browser);

        var result = await system.ApplyAsync(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), Ct);

        Assert.Equal(ActionOutcome.Denied, result.Outcome);
        Assert.Equal(5, result.ErrorCode);
    }

    [Fact]
    public async Task CompareAndRestore_PreservaAlteracaoPosteriorDoUsuario()
    {
        var system = new FakeProcessSystem();
        var browser = TestData.Browser();
        system.Add(browser);
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal);
        await system.ApplyAsync(proposal, Ct);
        system.ExternalSetPriority(browser.Identity.Pid, PriorityClass.AboveNormal);

        var result = await system.RestoreAsync(proposal, new PriorityState(PriorityClass.BelowNormal), new PriorityState(PriorityClass.Normal), Ct);

        Assert.Equal(ActionOutcome.Conflict, result.Outcome);
        Assert.Equal(PriorityClass.AboveNormal, system.PriorityOf(browser.Identity.Pid));
    }

    [Fact]
    public async Task RollbackRepetido_EhSeguro()
    {
        var system = new FakeProcessSystem();
        var browser = TestData.Browser();
        system.Add(browser);
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal);
        await system.ApplyAsync(proposal, Ct);

        var first = await system.RestoreAsync(proposal, new PriorityState(PriorityClass.BelowNormal), new PriorityState(PriorityClass.Normal), Ct);
        var second = await system.RestoreAsync(proposal, new PriorityState(PriorityClass.BelowNormal), new PriorityState(PriorityClass.Normal), Ct);

        Assert.Equal(ActionOutcome.Restored, first.Outcome);
        Assert.Equal(ActionOutcome.AlreadyRestored, second.Outcome);
        Assert.Equal(PriorityClass.Normal, system.PriorityOf(browser.Identity.Pid));
    }

    [Fact]
    public async Task AlvoEncerrado_RestauracaoNaoTocaNada()
    {
        var system = new FakeProcessSystem();
        var browser = TestData.Browser();
        system.Add(browser);
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal);
        await system.ApplyAsync(proposal, Ct);
        system.Terminate(browser.Identity.Pid);

        var result = await system.RestoreAsync(proposal, new PriorityState(PriorityClass.BelowNormal), new PriorityState(PriorityClass.Normal), Ct);

        Assert.Equal(ActionOutcome.TargetGone, result.Outcome);
    }
}
