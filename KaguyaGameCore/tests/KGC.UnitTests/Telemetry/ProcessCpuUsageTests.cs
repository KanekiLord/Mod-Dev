using KGC.Application.Inventory;
using KGC.Application.Telemetry;
using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Telemetry;

namespace KGC.UnitTests.Telemetry;

[Trait("Category", "Unit")]
public sealed class ProcessCpuUsageTests
{
    private static readonly DateTime Created = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private static ProcessInventoryEntry Entry(int pid, DateTime created, CpuTimes? cpu, long ticks) => new(
        new ProcessSnapshot(new ProcessIdentity(pid, created, WindowsPath.Parse(@"C:\KGC-Fixture\a.exe"), 1, ProcessOwnerKind.CurrentUser),
            "a.exe", ProcessAccess.QueryLimited, false, PriorityClass.Normal, new PowerThrottlingState(0, 0), ProcessCategory.UserApplication),
        "teste", 4, false, cpu, new MonotonicTimestamp(ticks, 1_000));

    private static ProcessInventoryCapture Capture(int logical, params ProcessInventoryEntry[] entries) =>
        new(DateTimeOffset.UnixEpoch, 1, logical, entries, [], 0, []);

    [Fact]
    public void MesmaInstancia_CalculaPercentualNormalizadoPorProcessadoresLogicos()
    {
        // 1 s de parede (1000 ticks a 1 kHz); 0,5 s de CPU (5 000 000 × 100 ns) em 4 processadores ⇒ 12,5 %.
        var first = Capture(4, Entry(10, Created, new CpuTimes(0, 0), 0));
        var second = Capture(4, Entry(10, Created, new CpuTimes(2_000_000, 3_000_000), 1_000));

        var usage = ProcessCpuUsage.Compute(first, second)[10];

        Assert.Equal(SampleQuality.Valid, usage.Quality);
        Assert.Equal(12.5, usage.Value!.Value, 6);
    }

    [Fact]
    public void PidReutilizado_EhIndisponivelENuncaZero()
    {
        var first = Capture(4, Entry(10, Created, new CpuTimes(0, 0), 0));
        var second = Capture(4, Entry(10, Created.AddSeconds(30), new CpuTimes(0, 10), 1_000));

        var usage = ProcessCpuUsage.Compute(first, second)[10];

        Assert.Equal(SampleQuality.Unavailable, usage.Quality);
        Assert.Null(usage.Value);
    }

    [Fact]
    public void ProcessoNovoOuSemTempos_EhIndisponivel()
    {
        var first = Capture(4, Entry(10, Created, null, 0));
        var second = Capture(4, Entry(10, Created, new CpuTimes(0, 0), 1_000), Entry(11, Created, new CpuTimes(0, 0), 1_000));

        var usage = ProcessCpuUsage.Compute(first, second);

        Assert.Equal("tempo de CPU ilegível", usage[10].Note);
        Assert.Equal("processo iniciado entre as capturas", usage[11].Note);
        Assert.All(usage.Values, u => Assert.Null(u.Value));
    }
}
