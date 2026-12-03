using System.Runtime.Versioning;
using KGC.Application.Inventory;
using KGC.Domain.Processes;
using KGC.Domain.Telemetry;
using KGC.Infrastructure.Time;
using KGC.Platform.Windows;

namespace KGC.IntegrationTests;

/// <summary>
/// Testes REAIS e SOMENTE LEITURA no Windows (Fase 1). Não alteram nada: só enumeram, abrem com
/// PROCESS_QUERY_LIMITED_INFORMATION / TOKEN_QUERY e leem sensores. Exigem opt-in explícito
/// (<c>KGC_RUN_WINDOWS_READONLY=1</c>, definido por <c>scripts/test-windows-readonly.ps1</c>); caso contrário, são
/// IGNORADOS e devem ser relatados como NOT_RUN. Nunca registram nomes, caminhos ou SIDs: só asserções.
/// </summary>
[Trait("Category", "WindowsReadOnly")]
public sealed class WindowsReadOnlyTests
{
    private const string OptIn = "KGC_RUN_WINDOWS_READONLY";

    private static void RequireOptIn()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "NOT_RUN: exige Windows real.");
        Assert.SkipUnless(Environment.GetEnvironmentVariable(OptIn) == "1", $"NOT_RUN: exige opt-in {OptIn}=1 (scripts/test-windows-readonly.ps1).");
    }

    [Fact]
    public void Enumeracao_ContemOProprioProcesso()
    {
        RequireOptIn();
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var reader = new WindowsProcessNativeReader();
        var list = reader.EnumerateProcesses();

        Assert.True(list.Ok, $"erro {list.ErrorCode}");
        Assert.Contains(list.Value!, p => p.Pid == Environment.ProcessId);
        Assert.True(reader.LogicalProcessorCount >= 1);
    }

    [Fact]
    public void ProprioProcesso_IdentidadeLidaPeloMesmoHandle_ConfereComORuntime()
    {
        RequireOptIn();
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var reader = new WindowsProcessNativeReader();
        var opened = reader.OpenForQuery(Environment.ProcessId);
        Assert.True(opened.Ok, $"erro {opened.ErrorCode}");
        using var handle = opened.Value!;

        var created = handle.CreationTimeUtc();
        Assert.True(created.Ok);
        Assert.InRange(created.Value, DateTime.UtcNow.AddDays(-7), DateTime.UtcNow.AddSeconds(5));

        var path = handle.ImagePath();
        Assert.True(path.Ok);
        Assert.Equal(Environment.ProcessPath, path.Value, StringComparer.OrdinalIgnoreCase);

        Assert.Equal(reader.CurrentSessionId().Value, handle.SessionId().Value);
        Assert.Equal(ProcessOwnerKind.CurrentUser, handle.Owner().Value);
        Assert.True(handle.IsElevated().Ok);
        Assert.True(handle.Priority().Ok);
        Assert.True(handle.CpuTimes().Ok);
    }

    [Fact]
    public void ProcessoSystem_NuncaEhUserApplication()
    {
        RequireOptIn();
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var capture = Assembler().Capture();
        Assert.DoesNotContain(capture.Entries, e => e.Snapshot.Identity.Pid == 4 && e.Snapshot.VerifiedCategory == ProcessCategory.UserApplication);
        Assert.DoesNotContain(capture.Entries, e => e.Snapshot.Identity.SessionId == 0 && e.Snapshot.VerifiedCategory == ProcessCategory.UserApplication);
        Assert.Contains(capture.Entries, e => e.Snapshot.Identity.Pid == Environment.ProcessId && e.Snapshot.VerifiedCategory == ProcessCategory.KgcComponent);
        Assert.All(capture.Entries, e => Assert.Equal(ProcessAccess.QueryLimited, e.Snapshot.Access));
    }

    [Fact]
    public async Task Sensores_DuasColetas_ProduzemCpuEMemoriaValidas()
    {
        RequireOptIn();
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var provider = new WindowsSystemTelemetryProvider(new SystemClock());
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        var samples = await provider.SampleAsync(TestContext.Current.CancellationToken);

        var cpu = Assert.Single(samples, s => s.Metric == "cpu.total");
        Assert.NotEqual(SampleQuality.Unavailable, cpu.Quality);
        Assert.InRange(cpu.Value!.Value, 0d, 100d);
        var total = Assert.Single(samples, s => s.Metric == "memory.physical.total");
        Assert.True(total.Value > 0);
        Assert.Contains(samples, s => s.Metric.StartsWith("cpu.core[", StringComparison.Ordinal));
    }

    [SupportedOSPlatform("windows")]
    private static ProcessInventoryAssembler Assembler()
    {
        var reader = new WindowsProcessNativeReader();
        var windows = WindowsPath.TryParse(Environment.GetFolderPath(Environment.SpecialFolder.Windows), out var w, out _) ? w : null;
        WindowsPath[] self = WindowsPath.TryParse(AppContext.BaseDirectory.TrimEnd('\\'), out var s, out _) ? [s] : [];
        var environment = new ClassificationEnvironment(windows, self, reader.CurrentSessionId().Value, reader.CurrentProcessId);
        return new ProcessInventoryAssembler(reader, new ProcessClassifier(environment), new SystemClock());
    }
}
