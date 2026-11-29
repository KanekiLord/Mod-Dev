using KGC.Domain.Sessions;

namespace KGC.UnitTests.Domain;

[Trait("Category", "Unit")]
public sealed class SessionStateTransitionsTests
{
    [Fact]
    public void FluxoNominal_EhPermitido()
    {
        SessionState[] path =
        [
            SessionState.Idle, SessionState.Detecting, SessionState.Planning, SessionState.AwaitingConsent,
            SessionState.Applying, SessionState.Active, SessionState.Restoring, SessionState.Restored, SessionState.Idle,
        ];

        for (var i = 0; i < path.Length - 1; i++)
        {
            Assert.True(SessionStateTransitions.IsAllowed(path[i], path[i + 1]), $"{path[i]} → {path[i + 1]}");
        }
    }

    [Theory]
    [InlineData(SessionState.Idle, SessionState.Active)]
    [InlineData(SessionState.Idle, SessionState.Applying)]
    [InlineData(SessionState.Planning, SessionState.Applying)]
    [InlineData(SessionState.Applying, SessionState.Idle)]
    [InlineData(SessionState.Active, SessionState.Idle)]
    [InlineData(SessionState.Active, SessionState.Restored)]
    [InlineData(SessionState.Restored, SessionState.Applying)]
    [InlineData(SessionState.Failed, SessionState.Idle)]
    [InlineData(SessionState.Failed, SessionState.Applying)]
    [InlineData(SessionState.RecoveryRequired, SessionState.Active)]
    public void TransicoesInseguras_SaoNegadas(SessionState from, SessionState to) =>
        Assert.False(SessionStateTransitions.IsAllowed(from, to));

    [Theory]
    [InlineData(SessionState.Detecting)]
    [InlineData(SessionState.Planning)]
    [InlineData(SessionState.AwaitingConsent)]
    public void CancelamentoAntesDeMutar_VoltaAIdle(SessionState state) =>
        Assert.True(SessionStateTransitions.IsAllowed(state, SessionState.Idle));

    [Fact]
    public void EstadoComPossivelMutacao_NuncaVaiDiretoParaIdle()
    {
        foreach (var state in SessionStateTransitions.MayHoldMutations)
        {
            Assert.False(SessionStateTransitions.IsAllowed(state, SessionState.Idle), state.ToString());
        }
    }

    [Fact]
    public void TodoEstado_AlcancaUmEstadoSeguro()
    {
        foreach (var start in Enum.GetValues<SessionState>())
        {
            var visited = new HashSet<SessionState>();
            var queue = new Queue<SessionState>([start]);
            while (queue.Count > 0)
            {
                var s = queue.Dequeue();
                if (visited.Add(s))
                {
                    foreach (var next in SessionStateTransitions.NextStates(s))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            Assert.True(visited.Contains(SessionState.Idle) || visited.Contains(SessionState.Restored), start.ToString());
        }
    }

    [Fact]
    public void EstadosDeRecuperacao_BloqueiamMutacoes()
    {
        Assert.Contains(SessionState.RecoveryRequired, SessionStateTransitions.MutationsBlocked);
        Assert.Contains(SessionState.Failed, SessionStateTransitions.MutationsBlocked);
        Assert.Contains(SessionState.Restoring, SessionStateTransitions.MutationsBlocked);
        Assert.DoesNotContain(SessionState.Applying, SessionStateTransitions.MutationsBlocked);
    }
}
