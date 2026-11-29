namespace KGC.Domain.Sessions;

/// <summary>Estados de uma sessão de otimização (ver docs/adr/0011-maquina-de-estados-da-sessao.md).</summary>
public enum SessionState
{
    Idle,
    Detecting,
    Planning,
    AwaitingConsent,
    Applying,
    Active,
    Restoring,
    Restored,
    Degraded,
    RecoveryRequired,
    Failed,
}
