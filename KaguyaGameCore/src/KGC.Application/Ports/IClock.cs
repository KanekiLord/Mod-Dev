using KGC.Domain.Telemetry;

namespace KGC.Application.Ports;

/// <summary>Relógio injetável: monotônico para intervalos e UTC para histórico.</summary>
public interface IClock
{
    MonotonicTimestamp GetMonotonic();

    DateTimeOffset UtcNow { get; }
}
