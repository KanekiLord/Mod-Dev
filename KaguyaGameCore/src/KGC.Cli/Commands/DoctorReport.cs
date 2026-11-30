using System.Reflection;
using System.Runtime.InteropServices;

namespace KGC.Cli.Commands;

/// <summary>
/// Relatório do comando 'doctor'. Coleta somente informações não pessoais do runtime e da plataforma.
/// Explicitamente NÃO coleta: nome de usuário, nome da máquina, caminhos pessoais, variáveis de ambiente,
/// lista de processos ou identificadores de hardware.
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
            "Fase 0: nenhum adaptador mutante existe nesta versão; nenhum comando altera o sistema.",
            "Memória e processadores lógicos refletem o limite visto pelo runtime (pode ser o limite de um contêiner/VM).",
        };
        if (!isWindows)
        {
            notes.Add("Plataforma diferente de Windows: apenas diagnóstico do runtime e simulação por fixtures são possíveis.");
        }

        return new DoctorReport(
            SchemaVersion: 1,
            Tool: "kgc",
            Version: version,
            Phase: "00-fundacao",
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
                NativeInteropInProductAssemblies: false,
                Elevated: null,
                ElevationNote: "Não verificado na Fase 0 (exigiria API específica da plataforma)."),
            Capabilities:
            [
                new("inventario.processos", "NaoImplementado", "Fase 1"),
                new("telemetria.cpu-ram-disco", "NaoImplementado", "Fase 1"),
                new("telemetria.gpu-vram", "NaoImplementado", "Fase 4"),
                new("acoes.prioridade-ecoqos", "NaoImplementado", "Fase 3 (com autorização para teste real)"),
                new("acoes.plano-energia", "NaoImplementado", "Desativado até prova de exclusão entre sessões (D-02)"),
                new("journal.recuperacao", "NaoImplementado", "Fase 2"),
                new("planejamento.dry-run-fixture", "Disponivel", "Entrada sintética; não comprova comportamento real"),
                new("acoes.fechar-aplicativo", "NaoSuportado", "Fora do escopo: somente sugestão informativa (ADR 0012)"),
            ],
            Notes: notes);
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
    bool? Elevated,
    string ElevationNote);

internal sealed record DoctorCapability(string Name, string Status, string Detail);
