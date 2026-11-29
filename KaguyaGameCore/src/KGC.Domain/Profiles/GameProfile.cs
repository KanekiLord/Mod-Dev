using KGC.Domain.Processes;

namespace KGC.Domain.Profiles;

/// <summary>Modos de operação (seção 2 do plano mestre).</summary>
public enum ProfileMode
{
    Diagnostico = 0,
    Leve = 1,
    Gamer = 2,
    Extremo = 3,
    Console = 4,
}

/// <summary>
/// Situação de anti-cheat declarada para o jogo. O padrão é <see cref="Unknown"/>,
/// que impede qualquer ação sobre o processo do jogo (somente diagnóstico).
/// </summary>
public enum AntiCheatStatus
{
    Unknown = 0,
    None,
    Present,
}

/// <summary>Ações sobre aplicativos em segundo plano explicitamente autorizadas.</summary>
public enum BackgroundAction
{
    BelowNormalPriority,
    EcoQoS,
}

/// <summary>Autorização explícita, por caminho de executável, de uma ação em segundo plano.</summary>
public sealed record BackgroundActionRule(WindowsPath ExecutablePath, BackgroundAction Action);

/// <summary>
/// Perfil de jogo validado. Só pode ser construído a partir de dados já validados
/// (ver KGC.Infrastructure.Profiles.GameProfileJsonReader). Importar um perfil não concede privilégios.
/// </summary>
public sealed record GameProfile
{
    public const int CurrentSchemaVersion = 1;

    public required int SchemaVersion { get; init; }

    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public required ProfileMode Mode { get; init; }

    public required bool AutoActivate { get; init; }

    /// <summary>Caminho do executável cadastrado manualmente; sem ele o jogo não é confirmado.</summary>
    public WindowsPath? GameExecutablePath { get; init; }

    /// <summary>Prioridade desejada para o jogo: somente Normal ou AboveNormal são aceitas.</summary>
    public PriorityClass? GamePriority { get; init; }

    public Guid? PowerPlanGuid { get; init; }

    public required IReadOnlyList<BackgroundActionRule> AllowedBackgroundActions { get; init; }

    /// <summary>Aplicativos preservados (por nome normalizado ou caminho). Funcionam como veto.</summary>
    public required IReadOnlyList<string> ProtectedApps { get; init; }

    public required bool AdaptiveActionsEnabled { get; init; }

    public required bool AllowAppClose { get; init; }

    public required AntiCheatStatus AntiCheat { get; init; }
}
