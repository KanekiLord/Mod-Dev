using KGC.Domain.Actions;

namespace KGC.Application.Ports;

/// <summary>
/// Porta MUTANTE. Nenhuma implementação real existe nas Fases 0–2; a primeira implementação
/// real (prioridade/EcoQoS) é escopo da Fase 3 e só pode ser usada pelo executor transacional,
/// depois de persistir a intenção no journal. A interface e a CLI nunca a chamam diretamente.
/// </summary>
public interface IActionExecutor
{
    bool CanHandle(ActionKind kind);

    /// <summary>Lê o estado atual do alvo, verificando a identidade no handle.</summary>
    ValueTask<ActionState> ReadStateAsync(ActionProposal proposal, CancellationToken cancellationToken);

    /// <summary>Aplica o estado desejado e devolve o resultado com read-back.</summary>
    ValueTask<ActionResult> ApplyAsync(ActionProposal proposal, CancellationToken cancellationToken);

    /// <summary>
    /// Compare-and-restore: restaura <paramref name="restoreTo"/> somente se o estado atual ainda for
    /// <paramref name="expectedCurrent"/> (o que o KGC aplicou). Caso contrário, devolve Conflict.
    /// </summary>
    ValueTask<ActionResult> RestoreAsync(ActionProposal proposal, ActionState expectedCurrent, ActionState restoreTo, CancellationToken cancellationToken);
}
