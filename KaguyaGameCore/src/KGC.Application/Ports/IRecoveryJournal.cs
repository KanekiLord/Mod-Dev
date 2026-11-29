using KGC.Domain.Actions;
using KGC.Domain.Processes;

namespace KGC.Application.Ports;

/// <summary>Registro durável do journal (schema versionado). Implementação real: Fase 2.</summary>
public sealed record JournalRecord(
    int SchemaVersion,
    Guid SessionId,
    Guid ActionId,
    long Sequence,
    JournalRecordStatus Status,
    ActionKind Kind,
    ProcessIdentity? Target,
    ActionState PreviousState,
    ActionState IntendedState,
    ActionState? ObservedState,
    DateTimeOffset AtUtc);

/// <summary>Resultado da leitura do journal.</summary>
public enum JournalIntegrity
{
    Valid,
    Empty,

    /// <summary>Journal inválido: bloquear mutações, preservar evidência, não adivinhar estado.</summary>
    Corrupt,
}

public sealed record JournalReadResult(JournalIntegrity Integrity, IReadOnlyList<JournalRecord> PendingRecords, string? Diagnostic);

/// <summary>
/// Journal transacional. <see cref="AppendAsync"/> só retorna após gravação durável; se lançar exceção,
/// o chamador NÃO pode mutar o sistema.
/// </summary>
public interface IRecoveryJournal
{
    ValueTask AppendAsync(JournalRecord record, CancellationToken cancellationToken);

    ValueTask<JournalReadResult> ReadPendingAsync(CancellationToken cancellationToken);
}
