using KGC.Domain.Processes;

namespace KGC.Infrastructure.Fixtures;

/// <summary>Formato JSON (schemaVersion 1) de um instantâneo sintético de processos.</summary>
internal sealed class FixtureDocument
{
    public required int SchemaVersion { get; init; }

    /// <summary>Precisa ser verdadeiro: fixtures nunca se apresentam como dados reais.</summary>
    public required bool Synthetic { get; init; }

    public required string Description { get; init; }

    public required DateTimeOffset CapturedAtUtc { get; init; }

    public required int CurrentSessionId { get; init; }

    public required List<FixtureProcess> Processes { get; init; }
}

internal sealed class FixtureProcess
{
    public required int Pid { get; init; }

    public required DateTimeOffset CreationTimeUtc { get; init; }

    public required string ImageName { get; init; }

    public string? ExecutablePath { get; init; }

    public required int SessionId { get; init; }

    public required ProcessOwnerKind Owner { get; init; }

    public required ProcessAccess Access { get; init; }

    public bool? IsElevated { get; init; }

    public PriorityClass? Priority { get; init; }

    public FixturePowerThrottling? PowerThrottling { get; init; }

    public ProcessCategory VerifiedCategory { get; init; } = ProcessCategory.Unverified;

    public int? ParentPid { get; init; }
}

internal sealed class FixturePowerThrottling
{
    public required uint ControlMask { get; init; }

    public required uint StateMask { get; init; }
}
