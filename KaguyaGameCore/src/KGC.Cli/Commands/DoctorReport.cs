using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using KGC.Application.Inventory;
using KGC.Infrastructure.Time;
using KGC.Platform.Windows;

namespace KGC.Cli.Commands;

/// <summary>
/// Relatório do comando 'doctor' (schemaVersion 2). Coleta somente informações não pessoais do runtime e da plataforma;
/// no Windows, executa sondagens somente leitura e relata apenas CONTAGENS do inventário (nunca nomes ou caminhos).
/// Explicitamente NÃO coleta: nome de usuário, nome da máquina, caminhos pessoais, variáveis de ambiente
/// ou identificadores de hardware.
/// </summary>
internal sealed record DoctorReport(
    int SchemaVersion,
    string Tool,
    string Version,
    string Phase,
    DateTimeOffset GeneratedAtUtc,
    DoctorRuntime Runtime,
    DoctorPlatform Platform,
    DoctorSafety Safety,
    IReadOnlyList<DoctorCapability> Capabilities,
    IReadOnlyList<DoctorProbe> Probes,
    IReadOnlyList<string> Notes)
{
    public static DoctorReport Collect(DateTimeOffset nowUtc)
    {
        var assembly = typeof(DoctorReport).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "desconhecida";
        var plusIndex = version.IndexOf('+', StringComparison.Ordinal);
        if (plusIndex > 0)
        {
            version = version[..plusIndex];
        }

        var isWindows = OperatingSystem.IsWindows();
        long? memory = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes is var total && total > 0 ? total : null;

        var notes = new List<string>
        {
            "Fase 1: somente leitura. Nenhum adaptador mutante existe nesta versão; nenhum comando altera o sistema.",
            "Interop nativo somente em KGC.Platform.Windows, limitado à allowlist somente leitura (ADR 0013).",
            "Memória e processadores lógicos do runtime refletem o limite visto pelo runtime (pode ser o limite de um contêiner/VM).",
        };
        var probes = new List<DoctorProbe>();
        bool? elevated = null;
        var elevationNote = "Não verificado: exige Windows.";
        if (isWindows)
        {
            (elevated, elevationNote) = WindowsProbes.Run(probes);
        }
        else
        {
            notes.Add("Plataforma diferente de Windows: apenas diagnóstico do runtime e simulação por fixtures são possíveis.");
            probes.Add(new("inventario.processos", "NaoExecutado", "exige Windows"));
            probes.Add(new("telemetria.cpu-ram-disco", "NaoExecutado", "exige Windows"));
        }

        var nativeStatus = isWindows ? "Disponivel" : "IndisponivelNestaPlataforma";
        return new DoctorReport(
            SchemaVersion: 2,
            Tool: "kgc",
            Version: version,
            Phase: "01-diagnostico",
            GeneratedAtUtc: nowUtc,
            Runtime: new DoctorRuntime(RuntimeInformation.FrameworkDescription, RuntimeInformation.RuntimeIdentifier, RuntimeInformation.ProcessArchitecture.ToString()),
            Platform: new DoctorPlatform(
                RuntimeInformation.OSDescription,
                isWindows ? "Windows" : OperatingSystem.IsLinux() ? "Linux" : OperatingSystem.IsMacOS() ? "macOS" : "Outro",
                RuntimeInformation.OSArchitecture.ToString(),
                isWindows,
                Environment.Is64BitOperatingSystem,
                Environment.ProcessorCount,
                memory),
            Safety: new DoctorSafety(
                Mode: "SomenteLeitura",
                MutatingAdaptersRegistered: 0,
                NativeInteropInProductAssemblies: true,
                NativeInteropScope: "KGC.Platform.Windows: allowlist somente leitura; processos com PROCESS_QUERY_LIMITED_INFORMATION e tokens com TOKEN_QUERY",
                Elevated: elevated,
                ElevationNote: elevationNote),
            Capabilities:
            [
                new("inventario.processos", nativeStatus, "Fase 1: identidade verificada (PID + criação + caminho pelo mesmo handle)"),
                new("deteccao.jogo-manual", "Disponivel", "Caminho exato do perfil; com --live usa identidade real (Windows)"),
                new("telemetria.cpu-ram-disco", nativeStatus, "Fase 1: GetSystemTimes, GlobalMemoryStatusEx, K32GetPerformanceInfo, PDH"),
                new("telemetria.gpu-vram", "NaoImplementado", "Fase 4"),
                new("acoes.prioridade-ecoqos", "NaoImplementado", "Fase 3 (com autorização para teste real)"),
                new("acoes.plano-energia", "NaoImplementado", "Desativado até prova de exclusão entre sessões (D-02)"),
                new("journal.recuperacao", "NaoImplementado", "Fase 2"),
                new("planejamento.dry-run-fixture", "Disponivel", "Entrada sintética; não comprova comportamento real"),
                new("acoes.fechar-aplicativo", "NaoSuportado", "Fora do escopo: somente sugestão informativa (ADR 0012)"),
            ],
            Probes: probes,
            Notes: notes);
    }
}

/// <summary>Sondagens somente leitura do Windows: elevação do próprio processo, enumeração e sensores.</summary>
[SupportedOSPlatform("windows")]
internal static class WindowsProbes
{
    public static (bool? Elevated, string Note) Run(List<DoctorProbe> probes)
    {
        bool? elevated = null;
        var note = "Não foi possível ler a elevação do próprio processo.";
        try
        {
            var diagnostics = WindowsDiagnostics.Create();
            var own = diagnostics.Reader.OpenForQuery(diagnostics.Reader.CurrentProcessId);
            if (own.Ok)
            {
                using var handle = own.Value!;
                var read = handle.IsElevated();
                if (read.Ok)
                {
                    elevated = read.Value;
                    note = "Lido do token do próprio processo (TOKEN_QUERY, TokenElevation).";
                }
            }

            var capture = diagnostics.Assembler.Capture();
            probes.Add(new("inventario.processos", "Ok", string.Create(CultureInfo.InvariantCulture,
                $"{capture.Entries.Count} identificados, {capture.Unidentified.Count} sem identidade, {capture.ExitedDuringRead} encerrados durante a leitura")));
        }
        catch (InventoryUnavailableException ex)
        {
            probes.Add(new("inventario.processos", "Falha", ex.Message));
        }

        using var sensors = new WindowsSystemTelemetryProvider(new SystemClock());
        var capabilities = sensors.ProbeAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult();
        foreach (var c in capabilities)
        {
            probes.Add(new($"telemetria:{c.Metric}", c.Supported ? "Ok" : "Falha", c.Reason ?? string.Empty));
        }

        return (elevated, note);
    }
}

internal sealed record DoctorRuntime(string Framework, string RuntimeIdentifier, string ProcessArchitecture);

internal sealed record DoctorPlatform(
    string OsDescription,
    string Family,
    string OsArchitecture,
    bool IsWindows,
    bool Is64BitOperatingSystem,
    int LogicalProcessors,
    long? TotalAvailableMemoryBytes);

internal sealed record DoctorSafety(
    string Mode,
    int MutatingAdaptersRegistered,
    bool NativeInteropInProductAssemblies,
    string NativeInteropScope,
    bool? Elevated,
    string ElevationNote);

internal sealed record DoctorCapability(string Name, string Status, string Detail);

/// <summary>Resultado de uma sondagem real (Ok, Falha ou NaoExecutado com motivo).</summary>
internal sealed record DoctorProbe(string Name, string Status, string Detail);
