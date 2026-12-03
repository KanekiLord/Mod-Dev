using System.Globalization;
using KGC.Domain.Telemetry;

namespace KGC.Application.Telemetry;

/// <summary>Estado de memória lido de GlobalMemoryStatusEx e GetPerformanceInfo (bytes; nulos quando ilegíveis).</summary>
public sealed record MemoryStatus(ulong? TotalPhysical, ulong? AvailablePhysical, uint? LoadPercent, ulong? CommitUsed, ulong? CommitLimit);

/// <summary>Valor de um contador PDH para uma instância; <see cref="Value"/> nulo quando o PDH não entregou dado válido.</summary>
public sealed record CounterReading(string Counter, string Instance, double? Value, string? Problem);

/// <summary>
/// Converte leituras brutas em <see cref="TelemetrySample"/> com unidade e qualidade explícitas. Ausência ou dado inválido
/// vira <see cref="SampleQuality.Unavailable"/> com motivo — nunca zero.
/// </summary>
public static class SystemMetrics
{
    public const string ProcessorTime = @"\Processor(*)\% Processor Time";
    public const string DiskReadBytes = @"\PhysicalDisk(*)\Disk Read Bytes/sec";
    public const string DiskWriteBytes = @"\PhysicalDisk(*)\Disk Write Bytes/sec";
    public const string DiskSecPerTransfer = @"\PhysicalDisk(*)\Avg. Disk sec/Transfer";
    public const string DiskQueueLength = @"\PhysicalDisk(*)\Current Disk Queue Length";
    public const string DiskIdleTime = @"\PhysicalDisk(*)\% Idle Time";
    public const string MemoryPagesInput = @"\Memory\Pages Input/sec";
    public const string ProcessorPerformance = @"\Processor Information(_Total)\% Processor Performance";
    public const string ProcessorFrequency = @"\Processor Information(_Total)\Processor Frequency";

    /// <summary>Contadores PDH (nomes em inglês, independentes do idioma do Windows via PdhAddEnglishCounter).</summary>
    public static IReadOnlyList<string> PdhCounters { get; } =
        [ProcessorTime, DiskReadBytes, DiskWriteBytes, DiskSecPerTransfer, DiskQueueLength, DiskIdleTime, MemoryPagesInput, ProcessorPerformance, ProcessorFrequency];

    public static IReadOnlyList<TelemetrySample> Memory(MemoryStatus status, MonotonicTimestamp at, DateTimeOffset utc, string source)
    {
        ArgumentNullException.ThrowIfNull(status);
        return
        [
            Sample(at, utc, source, "memory.physical.total", MetricUnit.Bytes, status.TotalPhysical),
            Sample(at, utc, source, "memory.physical.available", MetricUnit.Bytes, status.AvailablePhysical),
            Sample(at, utc, source, "memory.load", MetricUnit.Percent, status.LoadPercent),
            Sample(at, utc, source, "memory.commit.used", MetricUnit.Bytes, status.CommitUsed),
            Sample(at, utc, source, "memory.commit.limit", MetricUnit.Bytes, status.CommitLimit),
        ];
    }

    public static TelemetrySample CpuTotal(MetricValue value, MonotonicTimestamp at, DateTimeOffset utc, string source) =>
        FromMetric(at, utc, source, "cpu.total", MetricUnit.Percent, value);

    /// <summary>
    /// Mapeia contadores PDH: núcleos, discos físicos, paginação e frequência. Instância "_Total" de % Processor Time é
    /// ignorada (o total vem de GetSystemTimes). "Processor Frequency" é a frequência NOMINAL; a efetiva é estimada como
    /// nominal × % Processor Performance ÷ 100 e marcada <see cref="SampleQuality.Estimated"/>. O desempenho relativo é
    /// publicado como razão (pode passar de 1 com turbo), não como percentual limitado a 100.
    /// </summary>
    public static IReadOnlyList<TelemetrySample> FromCounters(IEnumerable<CounterReading> readings, MonotonicTimestamp at, DateTimeOffset utc, string source)
    {
        ArgumentNullException.ThrowIfNull(readings);
        var samples = new List<TelemetrySample>();
        double? performance = null;
        double? nominal = null;
        foreach (var r in readings.OrderBy(r => r.Counter, StringComparer.Ordinal).ThenBy(r => r.Instance, StringComparer.Ordinal))
        {
            var value = r.Value is { } v && double.IsFinite(v) ? v : (double?)null;
            var problem = value is null ? r.Problem ?? "contador sem dado válido (por exemplo, primeira coleta de taxa)" : null;
            switch (r.Counter)
            {
                case ProcessorTime when r.Instance != "_Total":
                    samples.Add(Percent(at, utc, source, $"cpu.core[{r.Instance}]", value, problem));
                    break;
                case DiskReadBytes:
                    samples.Add(Plain(at, utc, source, $"disk[{r.Instance}].read", MetricUnit.BytesPerSecond, value, problem));
                    break;
                case DiskWriteBytes:
                    samples.Add(Plain(at, utc, source, $"disk[{r.Instance}].write", MetricUnit.BytesPerSecond, value, problem));
                    break;
                case DiskSecPerTransfer:
                    samples.Add(Plain(at, utc, source, $"disk[{r.Instance}].latency", MetricUnit.Milliseconds, value * 1000d, problem));
                    break;
                case DiskQueueLength:
                    samples.Add(Plain(at, utc, source, $"disk[{r.Instance}].queue", MetricUnit.Count, value, problem));
                    break;
                case DiskIdleTime:
                    samples.Add(Percent(at, utc, source, $"disk[{r.Instance}].busy", value is null ? null : 100d - value, problem));
                    break;
                case MemoryPagesInput:
                    samples.Add(Plain(at, utc, source, "memory.paging.pages-input", MetricUnit.CountPerSecond, value, problem));
                    break;
                case ProcessorPerformance:
                    performance = value;
                    samples.Add(Plain(at, utc, source, "cpu.performance-ratio", MetricUnit.Ratio, value / 100d, problem));
                    break;
                case ProcessorFrequency:
                    nominal = value;
                    samples.Add(Plain(at, utc, source, "cpu.frequency.nominal", MetricUnit.Megahertz, value, problem));
                    break;
            }
        }

        if (nominal is { } n && performance is { } p && n > 0 && p >= 0)
        {
            samples.Add(TelemetrySample.Create(at, utc, source, "cpu.frequency.effective", MetricUnit.Megahertz, SampleQuality.Estimated, n * p / 100d,
                "estimada: nominal × % Processor Performance ÷ 100"));
        }

        return samples;
    }

    private static TelemetrySample Sample(MonotonicTimestamp at, DateTimeOffset utc, string source, string metric, MetricUnit unit, double? value) =>
        value is null
            ? TelemetrySample.Create(at, utc, source, metric, unit, SampleQuality.Unavailable, null, "leitura do sistema falhou")
            : unit == MetricUnit.Percent ? Percent(at, utc, source, metric, value, null) : TelemetrySample.Create(at, utc, source, metric, unit, SampleQuality.Valid, value);

    private static TelemetrySample FromMetric(MonotonicTimestamp at, DateTimeOffset utc, string source, string metric, MetricUnit unit, MetricValue value) =>
        value.Value is null
            ? TelemetrySample.Create(at, utc, source, metric, unit, SampleQuality.Unavailable, null, value.Note ?? "indisponível")
            : unit == MetricUnit.Percent
                ? Percent(at, utc, source, metric, value.Value, value.Note, value.Quality)
                : TelemetrySample.Create(at, utc, source, metric, unit, value.Quality, value.Value, value.Note);

    private static TelemetrySample Plain(MonotonicTimestamp at, DateTimeOffset utc, string source, string metric, MetricUnit unit, double? value, string? problem)
    {
        if (value is null)
        {
            return TelemetrySample.Create(at, utc, source, metric, unit, SampleQuality.Unavailable, null, problem ?? "indisponível");
        }

        return value < 0
            ? TelemetrySample.Create(at, utc, source, metric, unit, SampleQuality.Unavailable, null, "valor negativo descartado")
            : TelemetrySample.Create(at, utc, source, metric, unit, SampleQuality.Valid, value);
    }

    /// <summary>Percentual: valores ligeiramente fora de [0, 100] (arredondamento do contador) são limitados e marcados Estimated.</summary>
    private static TelemetrySample Percent(MonotonicTimestamp at, DateTimeOffset utc, string source, string metric, double? value, string? problem, SampleQuality quality = SampleQuality.Valid)
    {
        if (value is null)
        {
            return TelemetrySample.Create(at, utc, source, metric, MetricUnit.Percent, SampleQuality.Unavailable, null, problem ?? "indisponível");
        }

        var v = value.Value;
        if (v is < -1d or > 101d)
        {
            return TelemetrySample.Create(at, utc, source, metric, MetricUnit.Percent, SampleQuality.Unavailable, null,
                string.Create(CultureInfo.InvariantCulture, $"percentual fora da faixa ({v:F1})"));
        }

        return v is < 0d or > 100d
            ? TelemetrySample.Create(at, utc, source, metric, MetricUnit.Percent, SampleQuality.Estimated, Math.Clamp(v, 0d, 100d), "limitado a [0, 100] (arredondamento do contador)")
            : TelemetrySample.Create(at, utc, source, metric, MetricUnit.Percent, quality, v, problem);
    }
}
