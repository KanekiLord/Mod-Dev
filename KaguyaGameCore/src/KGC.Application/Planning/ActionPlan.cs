using KGC.Application.Ports;
using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;
using KGC.Domain.Safety;

namespace KGC.Application.Planning;

/// <summary>Entrada do planejamento.</summary>
public sealed record PlanningRequest(
    GameProfile Profile,
    InventorySnapshot Snapshot,
    IReadOnlyList<ProcessIdentity> KgcProcesses,
    IReadOnlyList<string> UserVetoes);

/// <summary>Disposição de uma proposta dentro do plano.</summary>
public enum PlanDisposition
{
    /// <summary>A política permitiria; ainda exige consentimento e revalidação antes de executar.</summary>
    EligibleAfterConsent,

    /// <summary>Negada pela política de segurança.</summary>
    BlockedByPolicy,

    /// <summary>Descartada pelo planejador por falta de condições seguras (por exemplo, estado ilegível).</summary>
    SkippedByPlanner,

    /// <summary>O estado atual já é o desejado.</summary>
    NoChangeNeeded,
}

/// <param name="Proposal">Proposta.</param>
/// <param name="Disposition">Disposição.</param>
/// <param name="Decision">Decisão da política, quando avaliada.</param>
/// <param name="Explanation">Explicação em pt-BR.</param>
public sealed record PlannedAction(ActionProposal Proposal, PlanDisposition Disposition, SafetyDecision? Decision, string Explanation);

/// <summary>
/// Plano de ações. Na Fase 0 todo plano é dry-run: <see cref="IsDryRun"/> é sempre verdadeiro e
/// não existe caminho de código que leve um plano a um executor.
/// </summary>
public sealed record ActionPlan(
    Guid PlanId,
    bool IsDryRun,
    DateTimeOffset CreatedAtUtc,
    string ProfileId,
    ProfileMode Mode,
    bool InputIsSynthetic,
    GameDetectionResult Detection,
    IReadOnlyList<PlannedAction> Actions,
    IReadOnlyList<string> Notes);
