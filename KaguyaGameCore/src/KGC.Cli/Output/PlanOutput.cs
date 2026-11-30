using KGC.Application.Planning;

namespace KGC.Cli.Output;

/// <summary>Contrato JSON de 'kgc plan --dry-run' (schemaVersion 2: sessionConfirmed e informationalOnly, KGC-008).</summary>
internal sealed record PlanOutput(
    int SchemaVersion,
    Guid PlanId,
    bool IsDryRun,
    bool SessionConfirmed,
    bool InputIsSynthetic,
    DateTimeOffset CreatedAtUtc,
    string ProfileId,
    string Mode,
    string GameDetection,
    int? GamePid,
    IReadOnlyList<PlanActionOutput> Actions,
    IReadOnlyList<string> Notes,
    PlanSummaryOutput Summary)
{
    public static PlanOutput From(ActionPlan plan) => new(
        SchemaVersion: 2,
        plan.PlanId,
        plan.IsDryRun,
        plan.SessionConfirmed,
        plan.InputIsSynthetic,
        plan.CreatedAtUtc,
        plan.ProfileId,
        plan.Mode.ToString(),
        plan.Detection.Status.ToString(),
        plan.Detection.Game?.Pid,
        [.. plan.Actions.Select(PlanActionOutput.From)],
        plan.Notes,
        new PlanSummaryOutput(
            plan.Actions.Count,
            plan.Actions.Count(a => a.Disposition == PlanDisposition.EligibleAfterConsent),
            plan.Actions.Count(a => a.Disposition == PlanDisposition.BlockedByPolicy),
            plan.Actions.Count(a => a.Disposition == PlanDisposition.SkippedByPlanner),
            plan.Actions.Count(a => a.Disposition == PlanDisposition.NoChangeNeeded),
            plan.Actions.Count(a => a.Disposition == PlanDisposition.InformationalOnly),
            ActionsExecuted: 0));
}

internal sealed record PlanActionOutput(
    Guid ProposalId,
    string Kind,
    string Target,
    int? Pid,
    string Justification,
    string ObservedState,
    string DesiredState,
    string Scope,
    string Risk,
    bool RequiresConsent,
    bool RequiresElevation,
    string Rollback,
    string Disposition,
    string? DenialReason,
    string Explanation,
    IReadOnlyList<string> Preconditions)
{
    public static PlanActionOutput From(PlannedAction a)
    {
        var p = a.Proposal;
        return new PlanActionOutput(
            p.Id,
            p.Kind.ToString(),
            p.TargetDisplay,
            p.TargetProcess?.Pid,
            p.Justification,
            p.ObservedState.Describe(),
            p.DesiredState.Describe(),
            p.Scope.ToString(),
            p.Risk.ToString(),
            p.RequiresConsent,
            p.RequiresElevation,
            p.Rollback.ToString(),
            a.Disposition.ToString(),
            a.Decision?.Reason?.ToString(),
            a.Explanation,
            p.Preconditions);
    }
}

/// <summary>Contagens do plano. ActionsExecuted é sempre 0 em dry-run: nenhum adaptador mutante é chamado.</summary>
internal sealed record PlanSummaryOutput(int Total, int EligibleAfterConsent, int BlockedByPolicy, int SkippedByPlanner, int NoChangeNeeded, int InformationalOnly, int ActionsExecuted);
