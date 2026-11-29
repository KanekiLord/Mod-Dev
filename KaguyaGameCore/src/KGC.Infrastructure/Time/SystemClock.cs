using System.Diagnostics;
using KGC.Application.Ports;
using KGC.Domain.Telemetry;

namespace KGC.Infrastructure.Time;

/// <summary>Relógio real: <see cref="Stopwatch"/> para intervalos e UTC para histórico.</summary>
public sealed class SystemClock : IClock
{
    public MonotonicTimestamp GetMonotonic() => new(Stopwatch.GetTimestamp(), Stopwatch.Frequency);

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
