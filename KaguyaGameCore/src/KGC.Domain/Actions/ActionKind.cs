namespace KGC.Domain.Actions;

/// <summary>Tipos de ação conhecidos pelo planejador. Nenhum deles é executado na Fase 0.</summary>
public enum ActionKind
{
    SetProcessPriority,
    SetProcessEcoQoS,
    SetPowerPlan,
    CloseApplication,
}

/// <summary>Escopo do efeito de uma ação.</summary>
public enum ActionScope
{
    /// <summary>Afeta somente a instância de processo alvo.</summary>
    Process,

    /// <summary>Afeta o sistema inteiro (por exemplo, plano de energia); exige serialização.</summary>
    Global,
}

/// <summary>Risco qualitativo da ação.</summary>
public enum RiskLevel
{
    Low,
    Medium,
    High,
}

/// <summary>Capacidade de reverter a ação.</summary>
public enum RollbackCapability
{
    /// <summary>Restauração compare-and-restore do estado anterior observado.</summary>
    CompareAndRestore,

    /// <summary>Não reversível integralmente (por exemplo, encerrar aplicativo).</summary>
    NotReversible,
}
