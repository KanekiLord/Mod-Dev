using KGC.Domain.Processes;

namespace KGC.Domain.Actions;

/// <summary>Estado observável de um alvo de ação. Usado para estado anterior, pretendido e lido.</summary>
public abstract record ActionState
{
    /// <summary>Descrição curta para humanos (pt-BR).</summary>
    public abstract string Describe();
}

/// <summary>Classe de prioridade de um processo.</summary>
public sealed record PriorityState(PriorityClass Priority) : ActionState
{
    public override string Describe() => $"prioridade {Priority}";
}

/// <summary>
/// Máscaras de PROCESS_POWER_THROTTLING_STATE (ProcessPowerThrottling).
/// Bits desconhecidos são preservados integralmente em leitura-modificação-escrita.
/// </summary>
public sealed record PowerThrottlingState(uint ControlMask, uint StateMask) : ActionState
{
    /// <summary>PROCESS_POWER_THROTTLING_EXECUTION_SPEED (EcoQoS).</summary>
    public const uint ExecutionSpeed = 0x1;

    /// <summary>EcoQoS explicitamente ligado: o bit está no ControlMask e no StateMask.</summary>
    public bool IsEcoQoSExplicitlyOn => (ControlMask & ExecutionSpeed) != 0 && (StateMask & ExecutionSpeed) != 0;

    /// <summary>Retorna uma cópia com EcoQoS ligado, preservando todos os outros bits.</summary>
    public PowerThrottlingState WithEcoQoSOn() => new(ControlMask | ExecutionSpeed, StateMask | ExecutionSpeed);

    public override string Describe() =>
        $"EcoQoS {(IsEcoQoSExplicitlyOn ? "ligado" : "não forçado")} (control=0x{ControlMask:X8}, state=0x{StateMask:X8})";
}

/// <summary>Plano de energia ativo (GUID do esquema).</summary>
public sealed record PowerPlanState(Guid SchemeGuid) : ActionState
{
    public override string Describe() => $"plano de energia {SchemeGuid}";
}

/// <summary>Estado não observado. Ações cujo estado anterior é desconhecido não podem ser aplicadas.</summary>
public sealed record UnknownState(string Reason) : ActionState
{
    public override string Describe() => $"desconhecido ({Reason})";
}
