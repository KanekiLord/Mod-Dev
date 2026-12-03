namespace KGC.Domain.Telemetry;

/// <summary>Qualidade de uma amostra. Ausência de dado nunca é representada como zero.</summary>
public enum SampleQuality
{
    Valid,
    Unavailable,
    Stale,
    Estimated,
}

/// <summary>Unidade explícita de cada métrica.</summary>
public enum MetricUnit
{
    Percent,
    Bytes,
    BytesPerSecond,
    Milliseconds,
    Megahertz,
    Celsius,
    Watts,
    Count,
    CountPerSecond,

    /// <summary>Razão adimensional (por exemplo, 1,0 = frequência nominal; pode passar de 1 com turbo).</summary>
    Ratio,
    FramesPerSecond,
}

/// <summary>
/// Amostra de telemetria com instante monotônico (intervalos) e UTC (histórico).
/// Invariantes: amostra indisponível não tem valor; amostras com valor exigem número finito.
/// </summary>
public sealed record TelemetrySample
{
    private TelemetrySample(
        MonotonicTimestamp monotonic,
        DateTimeOffset utc,
        string source,
        string metric,
        MetricUnit unit,
        SampleQuality quality,
        double? value,
        string? qualityNote)
    {
        Monotonic = monotonic;
        Utc = utc;
        Source = source;
        Metric = metric;
        Unit = unit;
        Quality = quality;
        Value = value;
        QualityNote = qualityNote;
    }

    public MonotonicTimestamp Monotonic { get; }

    public DateTimeOffset Utc { get; }

    /// <summary>Provedor de origem (por exemplo, "pdh", "dxgi", "fixture").</summary>
    public string Source { get; }

    /// <summary>Nome estável da métrica (por exemplo, "cpu.total").</summary>
    public string Metric { get; }

    public MetricUnit Unit { get; }

    public SampleQuality Quality { get; }

    /// <summary>Valor; sempre nulo quando <see cref="Quality"/> é <see cref="SampleQuality.Unavailable"/>.</summary>
    public double? Value { get; }

    /// <summary>Motivo de indisponibilidade, atraso ou estimativa.</summary>
    public string? QualityNote { get; }

    public static TelemetrySample Create(
        MonotonicTimestamp monotonic,
        DateTimeOffset utc,
        string source,
        string metric,
        MetricUnit unit,
        SampleQuality quality,
        double? value,
        string? qualityNote = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(metric);

        if (quality == SampleQuality.Unavailable)
        {
            if (value is not null)
            {
                throw new ArgumentException("Amostra indisponível não pode carregar valor.", nameof(value));
            }

            if (string.IsNullOrWhiteSpace(qualityNote))
            {
                throw new ArgumentException("Amostra indisponível precisa informar o motivo.", nameof(qualityNote));
            }
        }
        else
        {
            if (value is null || !double.IsFinite(value.Value))
            {
                throw new ArgumentException("Amostra com qualidade diferente de Unavailable exige valor finito.", nameof(value));
            }

            if (unit == MetricUnit.Percent && (value < 0 || value > 100))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Percentual fora do intervalo [0, 100].");
            }
        }

        return new TelemetrySample(monotonic, utc.ToUniversalTime(), source, metric, unit, quality, value, qualityNote);
    }
}
