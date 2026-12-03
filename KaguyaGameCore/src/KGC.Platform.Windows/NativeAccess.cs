namespace KGC.Platform.Windows;

/// <summary>
/// ÚNICOS direitos de acesso a processo que a Fase 1 solicita. Nenhum direito de alteração (SET_INFORMATION, TERMINATE,
/// SUSPEND_RESUME, VM_WRITE, VM_READ...) existe aqui; teste de arquitetura verifica os valores definidos.
/// </summary>
internal enum ProcessAccessRights : uint
{
    /// <summary>PROCESS_QUERY_LIMITED_INFORMATION.</summary>
    QueryLimitedInformation = 0x1000,
}

/// <summary>ÚNICO direito de acesso a token solicitado (TOKEN_QUERY).</summary>
internal enum TokenAccessRights : uint
{
    Query = 0x0008,
}
