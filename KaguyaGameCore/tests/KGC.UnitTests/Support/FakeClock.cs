using KGC.Application.Ports;
using KGC.Domain.Telemetry;

namespace KGC.UnitTests.Support;

internal sealed class FakeClock : IClock
{
    private long _ticks;

    public DateTimeOffset UtcNow { get; set; } = new(TestData.T0);

    public MonotonicTimestamp GetMonotonic() => new(_ticks, TimeSpan.TicksPerSecond);

    public void Advance(TimeSpan delta)
    {
        _ticks += delta.Ticks;
        UtcNow += delta;
    }
}
