namespace KGC.Domain.Actions;

/// <summary>
/// Tipos de ação que o executor poderá aplicar. Somente ações REVERSÍVEIS são representáveis (Plano Mestre v1.1
/// §4.3, KGC-006): fechar aplicativos não é uma ação, é sugestão informativa para o usuário executar por conta
/// própria. Nenhuma ação é executada nas Fases 0–2.
/// </summary>
public enum ActionKind
{
    SetProcessPriority,
    SetProcessEcoQoS,
    SetPowerPlan,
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

/// <summary>
/// Capacidade de reverter a ação. Ações irreversíveis não são representáveis (KGC-006); as garantias reais
/// de cada restauração por API estão em docs/adr/0005-journal-e-recuperacao.md.
/// </summary>
public enum RollbackCapability
{
    /// <summary>Restauração compare-and-restore do estado anterior observado, sujeita à tabela de reconciliação.</summary>
    CompareAndRestore,
}
