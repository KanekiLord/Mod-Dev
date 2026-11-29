using KGC.Application.Ports;
using KGC.Domain.Actions;
using KGC.Domain.Processes;

namespace KGC.UnitTests.Support;

/// <summary>
/// Adaptador FALSO que reproduz estados e falhas do sistema sem tocar no Windows (seção 3).
/// Implementa a porta de inventário e a porta mutante para que testes verifiquem, por contagem,
/// que fluxos somente leitura nunca a chamam. Não comprova comportamento real do Windows.
/// </summary>
internal sealed class FakeProcessSystem : IProcessInventory, IActionExecutor
{
    private readonly Dictionary<int, ProcessSnapshot> _processes = [];

    public int CurrentSessionId { get; init; } = TestData.UserSession;

    /// <summary>Número de chamadas às operações mutantes (Apply/Restore).</summary>
    public int MutationCalls { get; private set; }

    public int CaptureCalls { get; private set; }

    /// <summary>Falha injetada na próxima mutação (por exemplo, ERROR_ACCESS_DENIED = 5).</summary>
    public int? InjectedErrorCode { get; set; }

    public void Add(ProcessSnapshot process) => _processes[process.Identity.Pid] = process;

    /// <summary>Simula término do processo e reutilização do PID por outra instância.</summary>
    public void ReusePid(int pid, string newImage, string? newPath)
    {
        var old = _processes[pid];
        _processes[pid] = TestData.Proc(pid, newImage, newPath, created: old.Identity.CreationTimeUtc.AddMinutes(5));
    }

    public void Terminate(int pid) => _processes.Remove(pid);

    /// <summary>Simula alteração manual posterior feita pelo usuário ou por terceiros.</summary>
    public void ExternalSetPriority(int pid, PriorityClass priority) => _processes[pid] = _processes[pid] with { Priority = priority };

    public PriorityClass? PriorityOf(int pid) => _processes.TryGetValue(pid, out var p) ? p.Priority : null;

    public ValueTask<InventorySnapshot> CaptureAsync(CancellationToken cancellationToken)
    {
        CaptureCalls++;
        return ValueTask.FromResult(new InventorySnapshot(new DateTimeOffset(TestData.T0), "fake", IsSynthetic: true, CurrentSessionId, [.. _processes.Values]));
    }

    public bool CanHandle(ActionKind kind) => kind == ActionKind.SetProcessPriority;

    public ValueTask<ActionState> ReadStateAsync(ActionProposal proposal, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ActionState>(TryResolve(proposal, out var p) && p.Priority is { } prio
            ? new PriorityState(prio)
            : new UnknownState("alvo ausente ou ilegível"));

    public ValueTask<ActionResult> ApplyAsync(ActionProposal proposal, CancellationToken cancellationToken)
    {
        MutationCalls++;
        if (!TryResolve(proposal, out var process))
        {
            return Result(proposal, ActionOutcome.TargetGone, null, null, "Processo encerrado ou PID reutilizado: nenhuma ação.");
        }

        if (InjectedErrorCode is { } code)
        {
            InjectedErrorCode = null;
            return Result(proposal, code == 5 ? ActionOutcome.Denied : ActionOutcome.Failed, code, CurrentState(process), "Falha injetada.");
        }

        if (proposal.DesiredState is not PriorityState desired)
        {
            return Result(proposal, ActionOutcome.Unsupported, null, CurrentState(process), "Estado não suportado pelo adaptador falso.");
        }

        _processes[process.Identity.Pid] = process with { Priority = desired.Priority };
        return Result(proposal, ActionOutcome.Applied, null, desired, "Aplicado (simulado).");
    }

    public ValueTask<ActionResult> RestoreAsync(ActionProposal proposal, ActionState expectedCurrent, ActionState restoreTo, CancellationToken cancellationToken)
    {
        MutationCalls++;
        if (!TryResolve(proposal, out var process))
        {
            return Result(proposal, ActionOutcome.TargetGone, null, null, "Processo encerrado ou PID reutilizado: nada a restaurar.");
        }

        var current = CurrentState(process);
        if (current == restoreTo)
        {
            return Result(proposal, ActionOutcome.AlreadyRestored, null, current, "Estado já restaurado.");
        }

        if (current != expectedCurrent || restoreTo is not PriorityState target)
        {
            return Result(proposal, ActionOutcome.Conflict, null, current, "Estado alterado por terceiros: preservado.");
        }

        _processes[process.Identity.Pid] = process with { Priority = target.Priority };
        return Result(proposal, ActionOutcome.Restored, null, target, "Restaurado (simulado).");
    }

    private bool TryResolve(ActionProposal proposal, out ProcessSnapshot process)
    {
        process = null!;
        return proposal.TargetProcess is { } identity &&
               _processes.TryGetValue(identity.Pid, out process!) &&
               identity.IsSameInstanceAs(process.Identity);
    }

    private static ActionState CurrentState(ProcessSnapshot p) =>
        p.Priority is { } prio ? new PriorityState(prio) : new UnknownState("ilegível");

    private static ValueTask<ActionResult> Result(ActionProposal proposal, ActionOutcome outcome, int? code, ActionState? after, string message) =>
        ValueTask.FromResult(new ActionResult(proposal.Id, outcome, code, new DateTimeOffset(TestData.T0), after, null, message));
}
