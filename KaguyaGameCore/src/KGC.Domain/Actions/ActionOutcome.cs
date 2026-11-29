namespace KGC.Domain.Actions;

/// <summary>Resultado de uma tentativa de aplicar ou restaurar uma ação.</summary>
public enum ActionOutcome
{
    Applied,
    Skipped,
    Unsupported,
    Denied,
    Failed,
    Conflict,
    Restored,
    AlreadyRestored,
    TargetGone,
}

/// <summary>Resultado concreto, sempre baseado em leitura real do estado (read-back).</summary>
/// <param name="ProposalId">Proposta de origem.</param>
/// <param name="Outcome">Classificação do resultado.</param>
/// <param name="ErrorCode">Código Win32/HRESULT quando houver.</param>
/// <param name="AtUtc">Instante do resultado.</param>
/// <param name="ObservedAfter">Estado lido após a operação; nulo se não foi possível ler.</param>
/// <param name="Evidence">Evidência técnica sanitizada (sem dados pessoais).</param>
/// <param name="Message">Mensagem compreensível em pt-BR.</param>
public sealed record ActionResult(
    Guid ProposalId,
    ActionOutcome Outcome,
    int? ErrorCode,
    DateTimeOffset AtUtc,
    ActionState? ObservedAfter,
    string? Evidence,
    string Message);
