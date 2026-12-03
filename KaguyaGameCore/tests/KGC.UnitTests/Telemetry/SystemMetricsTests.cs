using KGC.Application.Telemetry;
using KGC.Domain.Telemetry;

namespace KGC.UnitTests.Telemetry;

[Trait("Category", "Unit")]
public sealed class SystemMetricsTests
{
    private static readonly MonotonicTimestamp At = new(0, TimeSpan.TicksPerSecond);
    private static readonly DateTimeOffset Utc = new(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);

    private static TelemetrySample Find(IEnumerable<TelemetrySample> samples, string metric) => samples.Single(s => s.Metric == metric);

    [Fact]
    public void Memoria_UnidadesEmBytes_EFalhaViraIndisponivel_NaoZero()
    {
        var samples = SystemMetrics.Memory(new MemoryStatus(16UL << 30, 6UL << 30, 62, null, 24UL << 30), At, Utc, "teste");

        Assert.Equal(MetricUnit.Bytes, Find(samples, "memory.physical.total").Unit);
        Assert.Equal(16d * (1L << 30), Find(samples, "memory.physical.total").Value);
        Assert.Equal(MetricUnit.Percent, Find(samples, "memory.load").Unit);
        var commit = Find(samples, "memory.commit.used");
        Assert.Equal(SampleQuality.Unavailable, commit.Quality);
        Assert.Null(commit.Value);
    }

    [Fact]
    public void Contadores_DiscoNucleoEPaginacao_ComUnidadesCorretas()
    {
        var samples = SystemMetrics.FromCounters(
        [
            new(SystemMetrics.ProcessorTime, "0", 37.5, null),
            new(SystemMetrics.ProcessorTime, "_Total", 20, null),
            new(SystemMetrics.DiskReadBytes, "0 C:", 1_048_576, null),
            new(SystemMetrics.DiskSecPerTransfer, "0 C:", 0.004, null),
            new(SystemMetrics.DiskIdleTime, "0 C:", 70, null),
            new(SystemMetrics.DiskQueueLength, "1 D:", 2, null),
            new(SystemMetrics.MemoryPagesInput, string.Empty, 15, null),
        ], At, Utc, "teste");

        Assert.Equal(37.5, Find(samples, "cpu.core[0]").Value);
        Assert.DoesNotContain(samples, s => s.Metric == "cpu.core[_Total]");
        Assert.Equal(MetricUnit.BytesPerSecond, Find(samples, "disk[0 C:].read").Unit);
        Assert.Equal(4d, Find(samples, "disk[0 C:].latency").Value!.Value, 9); // segundos → milissegundos
        Assert.Equal(MetricUnit.Milliseconds, Find(samples, "disk[0 C:].latency").Unit);
        Assert.Equal(30d, Find(samples, "disk[0 C:].busy").Value); // 100 − ocioso
        Assert.Equal(MetricUnit.Count, Find(samples, "disk[1 D:].queue").Unit);
        Assert.Equal(MetricUnit.CountPerSecond, Find(samples, "memory.paging.pages-input").Unit);
    }

    [Fact]
    public void PrimeiraColetaDeTaxa_SemValor_Indisponivel_ComMotivo()
    {
        var sample = Assert.Single(SystemMetrics.FromCounters([new(SystemMetrics.DiskWriteBytes, "0 C:", null, null)], At, Utc, "teste"));

        Assert.Equal(SampleQuality.Unavailable, sample.Quality);
        Assert.Null(sample.Value);
        Assert.False(string.IsNullOrWhiteSpace(sample.QualityNote));
    }

    [Theory]
    [InlineData(100.4, SampleQuality.Estimated, 100d)]
    [InlineData(-0.3, SampleQuality.Estimated, 0d)]
    [InlineData(250d, SampleQuality.Unavailable, null)]
    [InlineData(double.NaN, SampleQuality.Unavailable, null)]
    public void PercentualForaDaFaixa_LimitadoOuDescartado(double raw, SampleQuality quality, double? expected)
    {
        var sample = Assert.Single(SystemMetrics.FromCounters([new(SystemMetrics.ProcessorTime, "3", raw, null)], At, Utc, "teste"));

        Assert.Equal(quality, sample.Quality);
        Assert.Equal(expected, sample.Value);
    }

    [Fact]
    public void CpuTotal_IndisponivelPropagaMotivo()
    {
        var sample = SystemMetrics.CpuTotal(MetricValue.Unavailable("contador do sistema regrediu"), At, Utc, "teste");

        Assert.Equal(SampleQuality.Unavailable, sample.Quality);
        Assert.Equal("contador do sistema regrediu", sample.QualityNote);
    }

    [Fact]
    public void Frequencia_NominalEEfetivaEstimada_TurboAcimaDe100NaoEhDescartado()
    {
        var samples = SystemMetrics.FromCounters(
            [new(SystemMetrics.ProcessorFrequency, string.Empty, 2900, null), new(SystemMetrics.ProcessorPerformance, string.Empty, 140, null)], At, Utc, "teste");

        Assert.Equal(MetricUnit.Megahertz, Find(samples, "cpu.frequency.nominal").Unit);
        var ratio = Find(samples, "cpu.performance-ratio");
        Assert.Equal(MetricUnit.Ratio, ratio.Unit);
        Assert.Equal(1.4, ratio.Value!.Value, 6);
        var effective = Find(samples, "cpu.frequency.effective");
        Assert.Equal(SampleQuality.Estimated, effective.Quality);
        Assert.Equal(4060, effective.Value!.Value, 6);
    }

    [Fact]
    public void Frequencia_SemDesempenho_NaoEstimaEfetiva()
    {
        var samples = SystemMetrics.FromCounters(
            [new(SystemMetrics.ProcessorFrequency, string.Empty, 2900, null), new(SystemMetrics.ProcessorPerformance, string.Empty, null, "sem dado")], At, Utc, "teste");

        Assert.DoesNotContain(samples, s => s.Metric == "cpu.frequency.effective");
        Assert.Equal(SampleQuality.Unavailable, Find(samples, "cpu.performance-ratio").Quality);
    }
}
