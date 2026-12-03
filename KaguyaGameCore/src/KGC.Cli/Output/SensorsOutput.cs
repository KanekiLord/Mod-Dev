using KGC.Application.Ports;
using KGC.Domain.Telemetry;

namespace KGC.Cli.Output;

/// <summary>Contrato JSON de 'kgc sensors' (schemaVersion 1). Valor ausente é nulo com qualidade Unavailable, nunca zero.</summary>
internal sealed record SensorsOutput(
    int SchemaVersion,
    string Source,
    int IntervalMs,
    IReadOnlyList<SensorCapabilityOutput> Capabilities,
    IReadOnlyList<SensorSampleOutput> Samples)
{
    public static SensorsOutput From(string source, int intervalMs, IReadOnlyList<TelemetryCapability> capabilities, IReadOnlyList<TelemetrySample> samples) =>
        new(1, source, intervalMs,
            [.. capabilities.Select(c => new SensorCapabilityOutput(c.Metric, c.Supported, c.Reason))],
            [.. samples.Select(s => new SensorSampleOutput(s.Metric, s.Unit.ToString(), s.Quality.ToString(), s.Value, s.QualityNote, s.Utc))]);
}

internal sealed record SensorCapabilityOutput(string Metric, bool Supported, string? Reason);

internal sealed record SensorSampleOutput(string Metric, string Unit, string Quality, double? Value, string? Note, DateTimeOffset Utc);
