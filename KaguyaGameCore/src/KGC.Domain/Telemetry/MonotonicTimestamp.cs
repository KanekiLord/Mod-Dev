namespace KGC.Domain.Telemetry;

/// <summary>
/// Instante monotônico (ticks de <see cref="System.Diagnostics.Stopwatch"/>) usado para medir
/// intervalos. Não é comparável entre reinicializações nem convertível para data civil.
/// </summary>
public readonly record struct MonotonicTimestamp(long Ticks, long TicksPerSecond)
{
    public TimeSpan ElapsedSince(MonotonicTimestamp earlier)
    {
        if (earlier.TicksPerSecond != TicksPerSecond)
        {
            throw new InvalidOperationException("Instantes monotônicos de relógios diferentes não são comparáveis.");
        }

        var deltaTicks = Ticks - earlier.Ticks;
        return TimeSpan.FromSeconds((double)deltaTicks / TicksPerSecond);
    }
}
