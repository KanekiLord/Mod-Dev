using KGC.Application.Inventory;
using KGC.Domain.Actions;
using KGC.Domain.Processes;

namespace KGC.UnitTests.Support;

/// <summary>Processo sintético com falhas injetáveis por leitura (códigos Win32).</summary>
internal sealed record FakeNativeProcess
{
    public required int Pid { get; init; }

    public string EnumeratedName { get; init; } = "app.exe";

    public int ParentPid { get; init; }

    public int Threads { get; init; } = 4;

    public DateTime Created { get; init; } = TestData.T0;

    public string? Path { get; init; } = @"C:\KGC-Fixture\App\app.exe";

    public int Session { get; init; } = TestData.UserSession;

    public ProcessOwnerKind Owner { get; init; } = ProcessOwnerKind.CurrentUser;

    public bool Elevated { get; init; }

    public PriorityClass Priority { get; init; } = PriorityClass.Normal;

    public PowerThrottlingState Throttling { get; init; } = new(0, 0);

    public CpuTimes Cpu { get; init; } = new(1_000_000, 2_000_000);

    public ProcessMemory Memory { get; init; } = new(200UL << 20, 150UL << 20);

    public int MemoryError { get; init; }

    public int OpenError { get; init; }

    public int CreationError { get; init; }

    public int SessionError { get; init; }

    public int PathError { get; init; }

    public int OwnerError { get; init; }

    public int ElevationError { get; init; }

    public int PriorityError { get; init; }

    public int ThrottlingError { get; init; }
}

/// <summary>
/// Leitor nativo FALSO para testes da Fase 1. Não toca o sistema. Conta aberturas e garante que todo handle aberto foi
/// fechado (Dispose), reproduzindo o contrato de leitura pelo mesmo handle.
/// </summary>
internal sealed class FakeNativeReader : IProcessNativeReader
{
    private readonly List<FakeNativeProcess> _processes = [];

    public int CurrentProcessId { get; init; } = 9999;

    public int LogicalProcessorCount { get; init; } = 12;

    public int SessionResultError { get; init; }

    public int EnumerationError { get; init; }

    public int? Foreground { get; set; }

    public int OpenHandles { get; private set; }

    public int TotalOpens { get; private set; }

    public void Add(FakeNativeProcess process) => _processes.Add(process);

    public NativeResult<int> CurrentSessionId() =>
        SessionResultError == 0 ? NativeResult.Success(TestData.UserSession) : NativeResult.Failure<int>(SessionResultError);

    public NativeResult<IReadOnlyList<RawProcessEntry>> EnumerateProcesses() =>
        EnumerationError == 0
            ? NativeResult.Success<IReadOnlyList<RawProcessEntry>>([.. _processes.Select(p => new RawProcessEntry(p.Pid, p.ParentPid, p.EnumeratedName, p.Threads))])
            : NativeResult.Failure<IReadOnlyList<RawProcessEntry>>(EnumerationError);

    public NativeResult<IProcessQueryHandle> OpenForQuery(int pid)
    {
        var process = _processes.Single(p => p.Pid == pid);
        if (process.OpenError != 0)
        {
            return NativeResult.Failure<IProcessQueryHandle>(process.OpenError);
        }

        TotalOpens++;
        OpenHandles++;
        return NativeResult.Success<IProcessQueryHandle>(new Handle(this, process));
    }

    public int? ForegroundProcessId() => Foreground;

    private sealed class Handle(FakeNativeReader owner, FakeNativeProcess p) : IProcessQueryHandle
    {
        public NativeResult<DateTime> CreationTimeUtc() => Read(p.CreationError, p.Created);

        public NativeResult<CpuTimes> CpuTimes() => NativeResult.Success(p.Cpu);

        public NativeResult<string> ImagePath() => p.Path is null ? NativeResult.Failure<string>(p.PathError == 0 ? Win32Errors.AccessDenied : p.PathError) : Read(p.PathError, p.Path);

        public NativeResult<int> SessionId() => Read(p.SessionError, p.Session);

        public NativeResult<ProcessOwnerKind> Owner() => Read(p.OwnerError, p.Owner);

        public NativeResult<bool> IsElevated() => Read(p.ElevationError, p.Elevated);

        public NativeResult<PriorityClass> Priority() => Read(p.PriorityError, p.Priority);

        public NativeResult<PowerThrottlingState> PowerThrottling() => Read(p.ThrottlingError, p.Throttling);

        public NativeResult<ProcessMemory> Memory() => Read(p.MemoryError, p.Memory);

        public void Dispose() => owner.OpenHandles--;

        private static NativeResult<T> Read<T>(int error, T value) => error == 0 ? NativeResult.Success(value) : NativeResult.Failure<T>(error);
    }
}
