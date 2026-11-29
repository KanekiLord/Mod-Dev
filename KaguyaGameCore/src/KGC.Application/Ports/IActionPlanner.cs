using KGC.Application.Planning;

namespace KGC.Application.Ports;

/// <summary>Planejador de ações. Planejar nunca altera o sistema.</summary>
public interface IActionPlanner
{
    ActionPlan Plan(PlanningRequest request);
}
