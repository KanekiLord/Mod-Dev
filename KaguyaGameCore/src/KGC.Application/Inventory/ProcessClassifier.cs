using KGC.Domain.Processes;
using KGC.Domain.Safety;

namespace KGC.Application.Inventory;

/// <summary>Contexto da máquina para classificar processos.</summary>
/// <param name="WindowsDirectory">Diretório do Windows (por exemplo, C:\Windows); nulo se desconhecido.</param>
/// <param name="KgcDirectories">Diretórios de instalação/execução do próprio KGC.</param>
/// <param name="CurrentSessionId">Sessão interativa do usuário atual.</param>
/// <param name="OwnProcessId">PID do processo KGC que faz o inventário.</param>
public sealed record ClassificationEnvironment(
    WindowsPath? WindowsDirectory,
    IReadOnlyList<WindowsPath> KgcDirectories,
    int CurrentSessionId,
    int OwnProcessId);

/// <summary>Fatos lidos de um processo, já pelo mesmo handle.</summary>
public sealed record ProcessFacts(int Pid, string ImageName, WindowsPath? Path, int SessionId, ProcessOwnerKind Owner, bool? IsElevated);

/// <summary>
/// Classificação verificada da Fase 1 (ADR 0014). Regras em ordem; a primeira que se aplica decide. Somente a última regra
/// produz <see cref="ProcessCategory.UserApplication"/> (classificação POSITIVA), exigindo todos os fatos: caminho
/// legível fora do diretório do Windows, sessão interativa atual, dono = usuário atual e não elevado. Nomes só restringem.
/// Assinatura digital (Authenticode) NÃO é verificada nesta fase.
/// </summary>
public sealed class ProcessClassifier(ClassificationEnvironment environment)
{
    public (ProcessCategory Category, string Reason) Classify(ProcessFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        if (facts.Pid == environment.OwnProcessId || (facts.Path is not null && environment.KgcDirectories.Any(facts.Path.IsUnder)))
        {
            return (ProcessCategory.KgcComponent, "componente do próprio KGC");
        }

        if (ProtectedProcessCatalog.TryGetProtectedCategory(facts.ImageName, out var byName) ||
            (facts.Path is not null && ProtectedProcessCatalog.TryGetProtectedCategory(facts.Path.FileName, out byName)))
        {
            return (byName, "nome no catálogo de processos protegidos");
        }

        if (facts.Owner == ProcessOwnerKind.System)
        {
            return (ProcessCategory.SystemService, "executado por conta do sistema");
        }

        if (facts.SessionId == 0)
        {
            return (ProcessCategory.SystemService, "sessão 0 (serviços)");
        }

        if (facts.Path is null)
        {
            return (ProcessCategory.Unverified, "caminho do executável inacessível");
        }

        if (environment.WindowsDirectory is not null && facts.Path.IsUnder(environment.WindowsDirectory))
        {
            return (ProcessCategory.SystemService, "componente do Windows (dentro do diretório do Windows)");
        }

        if (environment.WindowsDirectory is null)
        {
            return (ProcessCategory.Unverified, "diretório do Windows desconhecido: não é possível excluir componentes do sistema");
        }

        if (facts.Owner != ProcessOwnerKind.CurrentUser)
        {
            return (ProcessCategory.Unverified, "dono diferente do usuário atual ou desconhecido");
        }

        if (facts.IsElevated != false)
        {
            return (ProcessCategory.Unverified, "processo elevado ou elevação indeterminada");
        }

        return facts.SessionId != environment.CurrentSessionId
            ? (ProcessCategory.Unverified, "fora da sessão interativa atual")
            : (ProcessCategory.UserApplication, "aplicativo do usuário: sessão atual, dono atual, não elevado, fora do diretório do Windows");
    }
}
