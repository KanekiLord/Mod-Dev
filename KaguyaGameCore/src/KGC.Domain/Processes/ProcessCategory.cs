namespace KGC.Domain.Processes;

/// <summary>
/// Categoria verificada de um processo. Apenas a camada de plataforma (assinatura,
/// caminho do sistema, serviço registrado etc.) pode atribuir categorias diferentes de
/// <see cref="Unverified"/>. Nomes de executável nunca elevam a confiança de um processo:
/// servem somente para acrescentar proteção.
/// </summary>
public enum ProcessCategory
{
    Unverified = 0,
    CriticalSystem,
    SystemService,
    Security,
    Driver,
    AntiCheat,
    Accessibility,
    Input,
    Audio,
    Network,
    KgcComponent,
    UserApplication,
}
