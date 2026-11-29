namespace KGC.Domain.Sessions;

/// <summary>
/// Definição formal das transições permitidas da sessão. É a referência conceitual da Fase 0;
/// a persistência da máquina de estados é escopo da Fase 2.
/// </summary>
public static class SessionStateTransitions
{
    private static readonly Dictionary<SessionState, SessionState[]> Allowed = new()
    {
        // Cancelamento antes de qualquer mutação volta a Idle: não há nada a restaurar.
        [SessionState.Idle] = [SessionState.Detecting],
        [SessionState.Detecting] = [SessionState.Planning, SessionState.Idle],
        [SessionState.Planning] = [SessionState.AwaitingConsent, SessionState.Active, SessionState.Idle],
        [SessionState.AwaitingConsent] = [SessionState.Applying, SessionState.Idle],

        // A partir de Applying pode haver mutação: cancelamento sempre passa por Restoring.
        [SessionState.Applying] = [SessionState.Active, SessionState.Degraded, SessionState.Restoring, SessionState.RecoveryRequired],
        [SessionState.Active] = [SessionState.Restoring, SessionState.Degraded, SessionState.RecoveryRequired],
        [SessionState.Degraded] = [SessionState.Active, SessionState.Restoring, SessionState.RecoveryRequired],
        [SessionState.Restoring] = [SessionState.Restored, SessionState.RecoveryRequired, SessionState.Failed],
        [SessionState.RecoveryRequired] = [SessionState.Restoring, SessionState.Failed],

        // Failed bloqueia mutações; só sai por nova reconciliação explícita.
        [SessionState.Failed] = [SessionState.RecoveryRequired],
        [SessionState.Restored] = [SessionState.Idle],
    };

    /// <summary>Estados nos quais o KGC pode ter mutado o sistema e ainda não restaurou.</summary>
    public static IReadOnlySet<SessionState> MayHoldMutations { get; } = new HashSet<SessionState>
    {
        SessionState.Applying,
        SessionState.Active,
        SessionState.Degraded,
        SessionState.Restoring,
        SessionState.RecoveryRequired,
        SessionState.Failed,
    };

    /// <summary>Estados nos quais novas mutações são proibidas.</summary>
    public static IReadOnlySet<SessionState> MutationsBlocked { get; } = new HashSet<SessionState>
    {
        SessionState.Restoring,
        SessionState.RecoveryRequired,
        SessionState.Failed,
        SessionState.Restored,
    };

    public static bool IsAllowed(SessionState from, SessionState to) =>
        Allowed.TryGetValue(from, out var targets) && Array.IndexOf(targets, to) >= 0;

    public static IReadOnlyList<SessionState> NextStates(SessionState from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];
}
