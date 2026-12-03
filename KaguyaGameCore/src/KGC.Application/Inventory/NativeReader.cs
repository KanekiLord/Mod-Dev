using KGC.Domain.Actions;
using KGC.Domain.Processes;

namespace KGC.Application.Inventory;

/// <summary>Resultado de uma leitura nativa: valor ou código de erro Win32 (0 = sucesso).</summary>
public readonly record struct NativeResult<T>(T? Value, int ErrorCode)
{
    public bool Ok => ErrorCode == 0;
}

/// <summary>Fábricas de <see cref="NativeResult{T}"/>.</summary>
public static class NativeResult
{
    public static NativeResult<T> Success<T>(T value) => new(value, 0);

    /// <summary>Falha; código 0 (que significaria sucesso) é convertido em <see cref="Win32Errors.Unknown"/>.</summary>
    public static NativeResult<T> Failure<T>(int errorCode) => new(default, errorCode == 0 ? Win32Errors.Unknown : errorCode);
}

/// <summary>Códigos Win32 relevantes para o inventário somente leitura.</summary>
public static class Win32Errors
{
    public const int AccessDenied = 5;
    public const int InvalidHandle = 6;
    public const int InvalidParameter = 87;
    public const int PartialCopy = 299;

    /// <summary>Falha sem código informado (nunca 0, que significa sucesso).</summary>
    public const int Unknown = -1;
}

/// <summary>Entrada da enumeração de processos (dados não verificados: o PID pode ser reutilizado após a enumeração).</summary>
public sealed record RawProcessEntry(int Pid, int ParentPid, string ImageName, int ThreadCount);

/// <summary>Tempos de CPU acumulados do processo, em unidades de 100 ns.</summary>
public readonly record struct CpuTimes(long KernelTicks, long UserTicks)
{
    public long Total => KernelTicks + UserTicks;
}

/// <summary>Memória do processo (GetProcessMemoryInfo): working set total e bytes privados (commit), em bytes.</summary>
public readonly record struct ProcessMemory(ulong WorkingSetBytes, ulong PrivateBytes);

/// <summary>Tempos acumulados do sistema (GetSystemTimes), em unidades de 100 ns. Kernel inclui ocioso.</summary>
public readonly record struct SystemTimes(long IdleTicks, long KernelTicks, long UserTicks);

/// <summary>
/// Leitor nativo SOMENTE LEITURA (Fase 1). A implementação Windows abre processos apenas com
/// PROCESS_QUERY_LIMITED_INFORMATION e tokens apenas com TOKEN_QUERY. Todas as leituras de um processo são feitas pelo
/// MESMO handle: enquanto o handle existe, o PID não pode ser reutilizado por outro processo.
/// </summary>
public interface IProcessNativeReader
{
    int CurrentProcessId { get; }

    int LogicalProcessorCount { get; }

    NativeResult<int> CurrentSessionId();

    NativeResult<IReadOnlyList<RawProcessEntry>> EnumerateProcesses();

    NativeResult<IProcessQueryHandle> OpenForQuery(int pid);

    /// <summary>PID do processo da janela em primeiro plano, se houver.</summary>
    int? ForegroundProcessId();
}

/// <summary>Handle de consulta limitada a um processo. Nenhum método altera o processo.</summary>
public interface IProcessQueryHandle : IDisposable
{
    NativeResult<DateTime> CreationTimeUtc();

    NativeResult<CpuTimes> CpuTimes();

    NativeResult<string> ImagePath();

    NativeResult<int> SessionId();

    NativeResult<ProcessOwnerKind> Owner();

    NativeResult<bool> IsElevated();

    NativeResult<PriorityClass> Priority();

    NativeResult<PowerThrottlingState> PowerThrottling();

    NativeResult<ProcessMemory> Memory();
}

/// <summary>Inventário indisponível (por exemplo, a enumeração falhou ou a plataforma não é Windows).</summary>
public sealed class InventoryUnavailableException : Exception
{
    public InventoryUnavailableException()
    {
    }

    public InventoryUnavailableException(string message)
        : base(message)
    {
    }

    public InventoryUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
