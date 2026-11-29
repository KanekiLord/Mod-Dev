using KGC.Application.Ports;
using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Infrastructure.Json;

namespace KGC.Infrastructure.Fixtures;

/// <summary>
/// Inventário somente leitura a partir de uma fixture sintética validada. Usado por testes e por
/// <c>kgc plan --dry-run --snapshot</c>. Não comprova comportamento real do Windows.
/// </summary>
public sealed class FixtureProcessInventory : IProcessInventory
{
    public const long MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxProcesses = 4096;

    private readonly InventorySnapshot _snapshot;

    private FixtureProcessInventory(InventorySnapshot snapshot) => _snapshot = snapshot;

    public ValueTask<InventorySnapshot> CaptureAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(_snapshot);
    }

    public static LoadResult<FixtureProcessInventory> Load(string path)
    {
        var raw = StrictJson.ReadFile<FixtureDocument>(path, MaxFileBytes);
        return raw.IsSuccess ? FromDocument(raw.Value!) : LoadResult.Failure<FixtureProcessInventory>(raw.Errors);
    }

    public static LoadResult<FixtureProcessInventory> Parse(ReadOnlySpan<byte> utf8)
    {
        var raw = StrictJson.Deserialize<FixtureDocument>(utf8);
        return raw.IsSuccess ? FromDocument(raw.Value!) : LoadResult.Failure<FixtureProcessInventory>(raw.Errors);
    }

    private static LoadResult<FixtureProcessInventory> FromDocument(FixtureDocument doc)
    {
        var errors = new List<string>();
        if (doc.SchemaVersion != 1)
        {
            errors.Add($"schemaVersion {doc.SchemaVersion} não suportado (esperado 1)");
        }

        if (!doc.Synthetic)
        {
            errors.Add("fixtures precisam declarar \"synthetic\": true");
        }

        if (doc.CurrentSessionId < 0)
        {
            errors.Add("currentSessionId inválido");
        }

        if (doc.Processes.Count > MaxProcesses)
        {
            errors.Add($"mais de {MaxProcesses} processos");
        }

        var seenPids = new HashSet<int>();
        var processes = new List<ProcessSnapshot>(doc.Processes.Count);
        for (var i = 0; i < doc.Processes.Count; i++)
        {
            var p = doc.Processes[i];
            var where = $"processes[{i}]";
            if (!seenPids.Add(p.Pid))
            {
                errors.Add($"{where}: PID {p.Pid} duplicado no mesmo instantâneo");
                continue;
            }

            WindowsPath? path = null;
            if (p.ExecutablePath is not null && !WindowsPath.TryParse(p.ExecutablePath, out path, out var pathError))
            {
                errors.Add($"{where}.executablePath: {pathError}");
                continue;
            }

            if (string.IsNullOrWhiteSpace(p.ImageName) || p.ImageName.Length > 260)
            {
                errors.Add($"{where}.imageName inválido");
                continue;
            }

            try
            {
                var identity = new ProcessIdentity(p.Pid, p.CreationTimeUtc.UtcDateTime, path, p.SessionId, p.Owner);
                var throttling = p.PowerThrottling is null ? null : new PowerThrottlingState(p.PowerThrottling.ControlMask, p.PowerThrottling.StateMask);
                processes.Add(new ProcessSnapshot(identity, p.ImageName, p.Access, p.IsElevated, p.Priority, throttling, p.VerifiedCategory, p.ParentPid));
            }
            catch (ArgumentException ex)
            {
                errors.Add($"{where}: {ex.Message}");
            }
        }

        if (errors.Count > 0)
        {
            return LoadResult.Failure<FixtureProcessInventory>(errors);
        }

        var snapshot = new InventorySnapshot(doc.CapturedAtUtc.ToUniversalTime(), "fixture", IsSynthetic: true, doc.CurrentSessionId, processes);
        return LoadResult.Success<FixtureProcessInventory>(new FixtureProcessInventory(snapshot));
    }
}
