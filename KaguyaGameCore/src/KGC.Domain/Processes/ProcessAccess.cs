namespace KGC.Domain.Processes;

/// <summary>Nível de acesso que o KGC conseguiu obter sobre o processo, sem elevação.</summary>
public enum ProcessAccess
{
    /// <summary>Não foi possível abrir o processo (por exemplo, acesso negado).</summary>
    Denied = 0,

    /// <summary>Somente consultas limitadas (PROCESS_QUERY_LIMITED_INFORMATION).</summary>
    QueryLimited,

    /// <summary>Consultas e alteração de informações (PROCESS_SET_INFORMATION) disponíveis.</summary>
    QueryAndSet,
}
