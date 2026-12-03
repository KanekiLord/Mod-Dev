using KGC.Application.Inventory;
using KGC.Application.Telemetry;
using KGC.Domain.Processes;
using KGC.Domain.Telemetry;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Telemetry;

[Trait("Category", "Unit")]
public sealed class CpuMathTests
{
    private static readonly ProcessIdentity Id = new(100, TestData.T0, WindowsPath.Parse(@"C:\A\a.exe"), 1, ProcessOwnerKind.CurrentUser);

    private static MonotonicTimestamp At(double seconds) => new((long)(seconds * TimeSpan.TicksPerSecond), TimeSpan.TicksPerSecond);

    [Fact]
    public void Sistema_UsoCalculadoPelosDeltas_KernelIncluiOcioso()
    {
        // 1 s de 4 núcleos = 40 000 000 ticks; 25% ocupado.
        var value = CpuMath.SystemBusyPercent(new SystemTimes(0, 0, 0), new SystemTimes(30_000_000, 32_000_000, 8_000_000));

        Assert.Equal(SampleQuality.Valid, value.Quality);
        Assert.Equal(25d, value.Value!.Value, 6);
    }

    [Theory]
    [InlineData(10, 10, 10, 5, 10, 10)] // ocioso regrediu
    [InlineData(0, 0, 0, 0, 0, 0)]      // intervalo vazio
    [InlineData(0, 0, 0, 50, 20, 10)]   // ocioso > total
    public void Sistema_LeituraInconsistente_Indisponivel(long i0, long k0, long u0, long i1, long k1, long u1)
    {
        var value = CpuMath.SystemBusyPercent(new SystemTimes(i0, k0, u0), new SystemTimes(i1, k1, u1));

        Assert.Null(value.Value);
        Assert.Equal(SampleQuality.Unavailable, value.Quality);
    }

    [Fact]
    public void Processo_NormalizadoPelosProcessadoresLogicos()
    {
        // 1,5 s de CPU em 1 s de tempo real com 12 processadores lógicos = 12,5%.
        var value = CpuMath.ProcessPercent(
            new ProcessCpuReading(Id, new CpuTimes(0, 0), At(10)),
            new ProcessCpuReading(Id, new CpuTimes(5_000_000, 10_000_000), At(11)),
            logicalProcessors: 12);

        Assert.Equal(12.5d, value.Value!.Value, 6);
        Assert.Equal(SampleQuality.Valid, value.Quality);
    }

    [Fact]
    public void Processo_PidReutilizado_Indisponivel()
    {
        var reused = new ProcessIdentity(100, TestData.T0.AddSeconds(1), Id.ExecutablePath, 1, ProcessOwnerKind.CurrentUser);

        var value = CpuMath.ProcessPercent(new ProcessCpuReading(Id, new CpuTimes(0, 0), At(0)), new ProcessCpuReading(reused, new CpuTimes(0, 10), At(1)), 12);

        Assert.Null(value.Value);
        Assert.Contains("PID reutilizado", value.Note, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0d, 12)]   // intervalo nulo
    [InlineData(1d, 0)]    // processadores desconhecidos
    public void Processo_IntervaloOuProcessadoresInvalidos_Indisponivel(double seconds, int lp) =>
        Assert.Null(CpuMath.ProcessPercent(new ProcessCpuReading(Id, new CpuTimes(0, 0), At(5)), new ProcessCpuReading(Id, new CpuTimes(0, 10), At(5 + seconds)), lp).Value);

    [Fact]
    public void Processo_ContadorRegrediu_Indisponivel() =>
        Assert.Null(CpuMath.ProcessPercent(new ProcessCpuReading(Id, new CpuTimes(100, 100), At(0)), new ProcessCpuReading(Id, new CpuTimes(0, 0), At(1)), 12).Value);

    [Fact]
    public void Processo_AcimaDe100PorGranularidade_LimitadoEEstimado()
    {
        var value = CpuMath.ProcessPercent(new ProcessCpuReading(Id, new CpuTimes(0, 0), At(0)), new ProcessCpuReading(Id, new CpuTimes(0, 21_000_000), At(1)), 2);

        Assert.Equal(100d, value.Value);
        Assert.Equal(SampleQuality.Estimated, value.Quality);
    }
}
