using KGC.Domain.Telemetry;

namespace KGC.Application.Ports;

/// <summary>Resultado de capability probe de um provedor de telemetria.</summary>
public sealed record TelemetryCapability(string Metric, bool Supported, string? Reason);

/// <summary>Provedor de telemetria somente leitura. Implementações: Fases 1 e 4.</summary>
public interface ITelemetryProvider
{
    string Name { get; }

    ValueTask<IReadOnlyList<TelemetryCapability>> ProbeAsync(CancellationToken cancellationToken);

    ValueTask<IReadOnlyList<TelemetrySample>> SampleAsync(CancellationToken cancellationToken);
}
