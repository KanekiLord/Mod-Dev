using System.Globalization;
using System.Runtime.Versioning;
using KGC.Application.Inventory;
using KGC.Application.Ports;
using KGC.Application.Telemetry;
using KGC.Domain.Telemetry;

namespace KGC.Platform.Windows;

/// <summary>
/// Sensores de sistema SOMENTE LEITURA (Fase 1, §12): CPU total (GetSystemTimes), memória (GlobalMemoryStatusEx e
/// K32GetPerformanceInfo) e contadores PDH em inglês (núcleos, discos físicos, paginação). Taxas exigem duas coletas:
/// a primeira amostra de cada taxa sai <see cref="SampleQuality.Unavailable"/> com motivo, nunca zero.
/// Não é thread-safe por chamada nativa: as coletas são serializadas por trava interna.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSystemTelemetryProvider : ITelemetryProvider, IDisposable
{
    public const string SourceName = "windows.system";

    private readonly IClock clock;
    private readonly Lock gate = new();
    private readonly SafePdhQueryHandle? query;
    private readonly List<(string Path, nint Counter)> counters = [];
    private readonly List<TelemetryCapability> pdhCapabilities = [];
    private readonly string? queryProblem;
    private SystemTimes? previousTimes;
    private bool disposed;

    public WindowsSystemTelemetryProvider(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        this.clock = clock;
        previousTimes = ReadSystemTimes(); // base da CPU total, independente da PDH
        var status = NativeMethods.PdhOpenQuery(null, 0, out var opened);
        if (status != 0)
        {
            opened.Dispose();
            queryProblem = Hex("PdhOpenQuery", status);
            return;
        }

        query = opened;
        foreach (var path in SystemMetrics.PdhCounters)
        {
            var added = NativeMethods.PdhAddEnglishCounter(query, path, 0, out var counter);
            if (added == 0)
            {
                counters.Add((path, counter));
                pdhCapabilities.Add(new TelemetryCapability(path, true, null));
            }
            else
            {
                pdhCapabilities.Add(new TelemetryCapability(path, false, Hex("PdhAddEnglishCounter", added)));
            }
        }

        // coleta inicial: estabelece a base das taxas (o valor desta coleta nunca é exibido)
        _ = NativeMethods.PdhCollectQueryData(query);
    }

    public string Name => SourceName;

    public ValueTask<IReadOnlyList<TelemetryCapability>> ProbeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var list = new List<TelemetryCapability>
            {
                ReadSystemTimes() is null
                    ? new("cpu.total", false, "GetSystemTimes falhou")
                    : new("cpu.total", true, null),
                ReadMemory().TotalPhysical is null
                    ? new("memory", false, "GlobalMemoryStatusEx falhou")
                    : new("memory", true, null),
            };
            if (query is null)
            {
                list.Add(new("pdh", false, queryProblem));
            }

            list.AddRange(pdhCapabilities);
            return ValueTask.FromResult<IReadOnlyList<TelemetryCapability>>(list);
        }
    }

    public ValueTask<IReadOnlyList<TelemetrySample>> SampleAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var at = clock.GetMonotonic();
            var utc = clock.UtcNow;
            var samples = new List<TelemetrySample>();

            var current = ReadSystemTimes();
            var cpu = (previousTimes, current) switch
            {
                (null, _) => MetricValue.Unavailable("sem leitura anterior de GetSystemTimes"),
                (_, null) => MetricValue.Unavailable("GetSystemTimes falhou"),
                ({ } p, { } c) => CpuMath.SystemBusyPercent(p, c),
            };
            previousTimes = current ?? previousTimes;
            samples.Add(SystemMetrics.CpuTotal(cpu, at, utc, SourceName));
            samples.AddRange(SystemMetrics.Memory(ReadMemory(), at, utc, SourceName));
            samples.AddRange(SystemMetrics.FromCounters(ReadCounters(), at, utc, SourceName));
            return ValueTask.FromResult<IReadOnlyList<TelemetrySample>>(samples);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            query?.Dispose();
        }
    }

    private static SystemTimes? ReadSystemTimes() =>
        NativeMethods.GetSystemTimes(out var idle, out var kernel, out var user) ? new SystemTimes(idle, kernel, user) : null;

    private static unsafe MemoryStatus ReadMemory()
    {
        var status = new NativeMethods.MemoryStatusEx { Length = (uint)sizeof(NativeMethods.MemoryStatusEx) };
        var hasStatus = NativeMethods.GlobalMemoryStatusEx(&status);
        var perf = new NativeMethods.PerformanceInformation { Size = (uint)sizeof(NativeMethods.PerformanceInformation) };
        var hasPerf = NativeMethods.GetPerformanceInfo(&perf, perf.Size);
        var page = (ulong)perf.PageSize;
        return new MemoryStatus(
            hasStatus ? status.TotalPhys : null,
            hasStatus ? status.AvailPhys : null,
            hasStatus ? status.MemoryLoad : null,
            hasPerf && page > 0 ? (ulong)perf.CommitTotal * page : null,
            hasPerf && page > 0 ? (ulong)perf.CommitLimit * page : null);
    }

    private List<CounterReading> ReadCounters()
    {
        var readings = new List<CounterReading>();
        if (query is null)
        {
            return readings;
        }

        var collected = NativeMethods.PdhCollectQueryData(query);
        foreach (var (path, counter) in counters)
        {
            if (collected != 0)
            {
                readings.Add(new CounterReading(path, "*", null, Hex("PdhCollectQueryData", collected)));
                continue;
            }

            if (path.Contains("(*)", StringComparison.Ordinal))
            {
                readings.AddRange(ReadArray(path, counter));
            }
            else
            {
                var status = NativeMethods.PdhGetFormattedCounterValue(counter, NativeMethods.PdhFmtDouble | NativeMethods.PdhFmtNoCap100, out _, out var value);
                readings.Add(ToReading(path, string.Empty, status, value));
            }
        }

        return readings;
    }

    private static unsafe List<CounterReading> ReadArray(string path, nint counter)
    {
        const uint format = NativeMethods.PdhFmtDouble | NativeMethods.PdhFmtNoCap100;
        uint size = 0;
        var status = NativeMethods.PdhGetFormattedCounterArray(counter, format, ref size, out _, null);
        if (status != NativeMethods.PdhMoreData || size == 0)
        {
            return [new CounterReading(path, "*", null, Hex("PdhGetFormattedCounterArray", status))];
        }

        var buffer = new byte[size];
        fixed (byte* p = buffer)
        {
            status = NativeMethods.PdhGetFormattedCounterArray(counter, format, ref size, out var count, p);
            if (status != 0)
            {
                return [new CounterReading(path, "*", null, Hex("PdhGetFormattedCounterArray", status))];
            }

            var items = (NativeMethods.PdhFmtCounterValueItem*)p;
            var result = new List<CounterReading>((int)count);
            for (var i = 0; i < count; i++)
            {
                var name = items[i].Name is null ? string.Empty : new string(items[i].Name);
                result.Add(ToReading(path, name, 0, items[i].Value));
            }

            return result;
        }
    }

    private static CounterReading ToReading(string path, string instance, uint status, NativeMethods.PdhFmtCounterValue value)
    {
        if (status != 0)
        {
            return new CounterReading(path, instance, null, Hex("PdhGetFormattedCounterValue", status));
        }

        return value.CStatus is NativeMethods.PdhCstatusValidData or NativeMethods.PdhCstatusNewData
            ? new CounterReading(path, instance, value.DoubleValue, null)
            : new CounterReading(path, instance, null, Hex("CStatus", value.CStatus));
    }

    private static string Hex(string what, uint status) => string.Create(CultureInfo.InvariantCulture, $"{what} retornou 0x{status:X8}");
}
