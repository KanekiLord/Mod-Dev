namespace KGC.Domain.Actions;

/// <summary>
/// Estados de um registro do journal transacional (ver docs/adr/0005-journal-e-recuperacao.md).
/// A persistência real do journal é escopo da Fase 2.
/// </summary>
public enum JournalRecordStatus
{
    /// <summary>Intenção persistida antes de mutar o sistema.</summary>
    Prepared,
    Applied,
    Skipped,
    Failed,

    /// <summary>Execução pode ter ocorrido, mas o resultado não foi confirmado; Recovery reconcilia.</summary>
    Uncertain,
    Restored,
    Conflict,
}
