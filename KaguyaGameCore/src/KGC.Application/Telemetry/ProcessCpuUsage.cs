using KGC.Application.Inventory;

namespace KGC.Application.Telemetry;

/// <summary>
/// CPU por processo entre duas capturas do inventário (Plano Mestre §5.1): pareia por IDENTIDADE (PID + instante de
/// criação + caminho), nunca só por PID. Processo ausente na segunda captura, PID reutilizado ou tempo de CPU ilegível
/// resultam em <see cref="MetricValue.Unavailable(string)"/>, nunca em zero.
/// </summary>
public static class ProcessCpuUsage
{
    public static IReadOnlyDictionary<int, MetricValue> Compute(ProcessInventoryCapture first, ProcessInventoryCapture second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var before = first.Entries.GroupBy(e => e.Snapshot.Identity.Pid).ToDictionary(g => g.Key, g => g.First());
        var result = new Dictionary<int, MetricValue>();
        foreach (var current in second.Entries)
        {
            var pid = current.Snapshot.Identity.Pid;
            if (!before.TryGetValue(pid, out var previous))
            {
                result[pid] = MetricValue.Unavailable("processo iniciado entre as capturas");
                continue;
            }

            if (previous.CpuTimes is not { } t0 || current.CpuTimes is not { } t1)
            {
                result[pid] = MetricValue.Unavailable("tempo de CPU ilegível");
                continue;
            }

            result[pid] = CpuMath.ProcessPercent(
                new ProcessCpuReading(previous.Snapshot.Identity, t0, previous.ReadAt),
                new ProcessCpuReading(current.Snapshot.Identity, t1, current.ReadAt),
                second.LogicalProcessorCount);
        }

        return result;
    }
}
