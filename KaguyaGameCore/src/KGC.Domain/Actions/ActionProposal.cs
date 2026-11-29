using KGC.Domain.Processes;

namespace KGC.Domain.Actions;

/// <summary>
/// Proposta de ação. Uma proposta é apenas intenção: não implica autorização, consentimento
/// ou execução. Toda proposta passa pela <see cref="Safety.ISafetyPolicy"/>.
/// </summary>
public sealed record ActionProposal
{
    public required Guid Id { get; init; }

    public required ActionKind Kind { get; init; }

    /// <summary>Processo alvo; nulo para ações globais.</summary>
    public ProcessIdentity? TargetProcess { get; init; }

    /// <summary>Descrição do alvo para exibição (sem dados pessoais).</summary>
    public required string TargetDisplay { get; init; }

    public required string Justification { get; init; }

    public required ActionState ObservedState { get; init; }

    public required ActionState DesiredState { get; init; }

    public required ActionScope Scope { get; init; }

    public required RiskLevel Risk { get; init; }

    public required IReadOnlyList<string> Preconditions { get; init; }

    public required bool RequiresConsent { get; init; }

    public required bool RequiresElevation { get; init; }

    public required RollbackCapability Rollback { get; init; }
}
