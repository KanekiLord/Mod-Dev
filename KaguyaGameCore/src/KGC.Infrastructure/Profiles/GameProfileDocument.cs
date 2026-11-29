using KGC.Domain.Processes;
using KGC.Domain.Profiles;

namespace KGC.Infrastructure.Profiles;

/// <summary>Formato JSON (schemaVersion 1) de perfil de jogo. Campos desconhecidos são rejeitados.</summary>
internal sealed class GameProfileDocument
{
    public required int SchemaVersion { get; init; }

    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public required ProfileMode Mode { get; init; }

    public required bool AutoActivate { get; init; }

    public string? GameExecutablePath { get; init; }

    public PriorityClass? GamePriority { get; init; }

    public Guid? PowerPlanGuid { get; init; }

    public required List<BackgroundActionDocument> AllowedBackgroundActions { get; init; }

    public required List<string> ProtectedApps { get; init; }

    public required bool AdaptiveActionsEnabled { get; init; }

    public required bool AllowAppClose { get; init; }

    public AntiCheatStatus AntiCheat { get; init; } = AntiCheatStatus.Unknown;
}

internal sealed class BackgroundActionDocument
{
    public required string ExecutablePath { get; init; }

    public required BackgroundAction Action { get; init; }
}
