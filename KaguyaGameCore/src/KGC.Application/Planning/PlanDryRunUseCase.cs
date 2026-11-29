using KGC.Application.Ports;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;

namespace KGC.Application.Planning;

/// <summary>
/// Caso de uso "plan --dry-run": captura inventário (somente leitura) e planeja.
/// Por construção, não recebe nenhuma porta mutante.
/// </summary>
public sealed class PlanDryRunUseCase
{
    private readonly IProcessInventory _inventory;
    private readonly IActionPlanner _planner;

    public PlanDryRunUseCase(IProcessInventory inventory, IActionPlanner planner)
    {
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    }

    public async ValueTask<ActionPlan> ExecuteAsync(
        GameProfile profile,
        IReadOnlyList<ProcessIdentity> kgcProcesses,
        IReadOnlyList<string> userVetoes,
        CancellationToken cancellationToken)
    {
        var snapshot = await _inventory.CaptureAsync(cancellationToken).ConfigureAwait(false);
        return _planner.Plan(new PlanningRequest(profile, snapshot, kgcProcesses, userVetoes));
    }
}
