using KGC.Domain.Telemetry;

namespace KGC.UnitTests.Domain;

[Trait("Category", "Unit")]
public sealed class TelemetrySampleTests
{
    private static readonly MonotonicTimestamp Mono = new(100, TimeSpan.TicksPerSecond);
    private static readonly DateTimeOffset Utc = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AmostraIndisponivel_NaoEquivaleAZero()
    {
        var sample = TelemetrySample.Create(Mono, Utc, "fixture", "gpu.temperatura", MetricUnit.Celsius, SampleQuality.Unavailable, null, "sensor ausente");

        Assert.Null(sample.Value);
        Assert.Equal(SampleQuality.Unavailable, sample.Quality);
    }

    [Fact]
    public void AmostraIndisponivel_ComValor_EhRejeitada() =>
        Assert.Throws<ArgumentException>(() => TelemetrySample.Create(Mono, Utc, "fixture", "gpu.temperatura", MetricUnit.Celsius, SampleQuality.Unavailable, 0, "sensor ausente"));

    [Fact]
    public void AmostraIndisponivel_SemMotivo_EhRejeitada() =>
        Assert.Throws<ArgumentException>(() => TelemetrySample.Create(Mono, Utc, "fixture", "gpu.temperatura", MetricUnit.Celsius, SampleQuality.Unavailable, null));

    [Theory]
    [InlineData(SampleQuality.Valid)]
    [InlineData(SampleQuality.Stale)]
    [InlineData(SampleQuality.Estimated)]
    public void AmostraComQualidade_ExigeValorFinito(SampleQuality quality)
    {
        Assert.Throws<ArgumentException>(() => TelemetrySample.Create(Mono, Utc, "fixture", "cpu.total", MetricUnit.Percent, quality, null));
        Assert.Throws<ArgumentException>(() => TelemetrySample.Create(Mono, Utc, "fixture", "cpu.total", MetricUnit.Percent, quality, double.NaN));
        Assert.Throws<ArgumentException>(() => TelemetrySample.Create(Mono, Utc, "fixture", "cpu.total", MetricUnit.Percent, quality, double.PositiveInfinity));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    public void Percentual_ForaDoIntervalo_EhRejeitado(double value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TelemetrySample.Create(Mono, Utc, "fixture", "cpu.total", MetricUnit.Percent, SampleQuality.Valid, value));

    [Fact]
    public void IntervaloMonotonico_UsaFrequenciaDoRelogio()
    {
        var a = new MonotonicTimestamp(1_000, 1_000);
        var b = new MonotonicTimestamp(3_500, 1_000);

        Assert.Equal(TimeSpan.FromSeconds(2.5), b.ElapsedSince(a));
        Assert.Throws<InvalidOperationException>(() => b.ElapsedSince(new MonotonicTimestamp(0, 10)));
    }
}
