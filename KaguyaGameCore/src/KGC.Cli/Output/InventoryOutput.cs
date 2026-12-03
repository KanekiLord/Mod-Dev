using System.Globalization;
using KGC.Application.Inventory;
using KGC.Application.Telemetry;

namespace KGC.Cli.Output;

/// <summary>
/// Contrato JSON de 'kgc inventory' (schemaVersion 1). Caminhos são abreviados (raízes conhecidas e perfis mascarados);
/// SIDs, linhas de comando, nomes de usuário e de máquina nunca são lidos para saída.
/// </summary>
internal sealed record InventoryOutput(
    int SchemaVersion,
    string Source,
    bool IsSynthetic,
    DateTimeOffset CapturedAtUtc,
    int CurrentSessionId,
    int LogicalProcessors,
    int? CpuIntervalMs,
    IReadOnlyDictionary<string, int> CountByCategory,
    IReadOnlyList<InventoryProcessOutput> Processes,
    IReadOnlyList<InventoryUnidentifiedOutput> Unidentified,
    int ExitedDuringRead,
    IReadOnlyList<string> Notes)
{
    public static InventoryOutput From(ProcessInventoryCapture capture, string source, IReadOnlyList<PathRoot> roots, IReadOnlyDictionary<int, MetricValue>? cpu = null, int? cpuIntervalMs = null)
    {
        ArgumentNullException.ThrowIfNull(capture);
        var processes = capture.Entries
            .OrderBy(e => e.Snapshot.VerifiedCategory)
            .ThenBy(e => e.Snapshot.ImageName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Snapshot.Identity.Pid)
            .Select(e => InventoryProcessOutput.From(e, roots, cpu is null ? null : cpu.TryGetValue(e.Snapshot.Identity.Pid, out var v) ? v : MetricValue.Unavailable("sem leitura")))
            .ToList();
        var counts = capture.Entries
            .GroupBy(e => e.Snapshot.VerifiedCategory.ToString())
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var notes = new List<string>(capture.Notes)
        {
            "Inventário real somente leitura (PROCESS_QUERY_LIMITED_INFORMATION / TOKEN_QUERY). Nenhuma alteração foi feita.",
            "Classificação heurística da Fase 1: assinatura digital (Authenticode) não é verificada (ADR 0014).",
        };
        if (cpu is null)
        {
            notes.Add("CPU por processo não medida (--cpu-interval-ms 0).");
        }

        return new InventoryOutput(1, source, false, capture.CapturedAtUtc, capture.CurrentSessionId, capture.LogicalProcessorCount, cpuIntervalMs, counts, processes,
            [.. capture.Unidentified.OrderBy(u => u.Pid).Select(u => new InventoryUnidentifiedOutput(u.Pid, u.ImageName, u.Reason, u.ErrorCode))],
            capture.ExitedDuringRead, notes);
    }
}

internal sealed record InventoryProcessOutput(
    int Pid,
    int? ParentPid,
    string Name,
    string? Path,
    DateTime CreationTimeUtc,
    int SessionId,
    string Owner,
    bool? Elevated,
    string? Priority,
    string? EcoQoS,
    string Category,
    string CategoryReason,
    int Threads,
    bool Foreground,
    double? CpuPercent,
    string? CpuQuality,
    string? CpuNote,
    ulong? WorkingSetBytes,
    ulong? PrivateBytes)
{
    public static InventoryProcessOutput From(ProcessInventoryEntry e, IReadOnlyList<PathRoot> roots, MetricValue? cpu)
    {
        var s = e.Snapshot;
        return new InventoryProcessOutput(
            s.Identity.Pid,
            s.ParentPid,
            s.ImageName,
            PathPrivacy.Abbreviate(s.Identity.ExecutablePath, roots),
            s.Identity.CreationTimeUtc,
            s.Identity.SessionId,
            s.Identity.Owner.ToString(),
            s.IsElevated,
            s.Priority?.ToString(),
            s.PowerThrottling is { } t
                ? string.Create(CultureInfo.InvariantCulture, $"{(t.IsEcoQoSExplicitlyOn ? "ligado" : "não forçado")} (control=0x{t.ControlMask:X}, state=0x{t.StateMask:X})")
                : null,
            s.VerifiedCategory.ToString(),
            e.CategoryReason,
            e.ThreadCount,
            e.IsForeground,
            cpu?.Value,
            cpu?.Quality.ToString(),
            cpu?.Note,
            e.Memory?.WorkingSetBytes,
            e.Memory?.PrivateBytes);
    }
}

internal sealed record InventoryUnidentifiedOutput(int Pid, string Name, string Reason, int ErrorCode);
