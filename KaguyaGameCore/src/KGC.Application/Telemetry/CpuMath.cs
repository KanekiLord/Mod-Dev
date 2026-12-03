using KGC.Domain.Processes;
using KGC.Domain.Telemetry;

namespace KGC.Application.Telemetry;

/// <summary>Leitura de CPU de um processo, com a identidade e o instante monotônico da leitura.</summary>
public sealed record ProcessCpuReading(ProcessIdentity Identity, Inventory.CpuTimes Times, MonotonicTimestamp At);

/// <summary>Resultado de um cálculo: valor com qualidade, ou indisponível com motivo. Ausência nunca vira zero.</summary>
public sealed record MetricValue(double? Value, SampleQuality Quality, string? Note)
{
    public static MetricValue Unavailable(string reason) => new(null, SampleQuality.Unavailable, reason);
}

/// <summary>Cálculos de CPU (Plano Mestre §5.1). Unidades: tempos em 100 ns; percentuais em [0, 100].</summary>
public static class CpuMath
{
    private const double TicksPerSecond = 10_000_000d;

    /// <summary>Uso total da CPU entre duas leituras de GetSystemTimes (kernel inclui o tempo ocioso).</summary>
    public static MetricValue SystemBusyPercent(Inventory.SystemTimes previous, Inventory.SystemTimes current)
    {
        var idle = current.IdleTicks - previous.IdleTicks;
        var kernel = current.KernelTicks - previous.KernelTicks;
        var user = current.UserTicks - previous.UserTicks;
        if (idle < 0 || kernel < 0 || user < 0)
        {
            return MetricValue.Unavailable("contador do sistema regrediu");
        }

        var total = kernel + user;
        if (total <= 0)
        {
            return MetricValue.Unavailable("intervalo sem tempo de CPU contabilizado");
        }

        if (idle > total)
        {
            return MetricValue.Unavailable("tempo ocioso maior que o total (leitura inconsistente)");
        }

        return new MetricValue((total - idle) * 100d / total, SampleQuality.Valid, null);
    }

    /// <summary>
    /// Uso de CPU de um processo entre duas leituras: Δ(kernel+usuário) ÷ (Δtempo real × processadores lógicos) × 100.
    /// Exige a MESMA instância (PID reutilizado ⇒ indisponível). Acima de 100% por granularidade ⇒ limitado e Estimated.
    /// </summary>
    public static MetricValue ProcessPercent(ProcessCpuReading previous, ProcessCpuReading current, int logicalProcessors)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        if (!previous.Identity.IsSameInstanceAs(current.Identity))
        {
            return MetricValue.Unavailable("instância diferente entre as leituras (PID reutilizado)");
        }

        if (logicalProcessors <= 0)
        {
            return MetricValue.Unavailable("número de processadores lógicos desconhecido");
        }

        var wall = current.At.ElapsedSince(previous.At);
        if (wall <= TimeSpan.Zero)
        {
            return MetricValue.Unavailable("intervalo de tempo nulo");
        }

        var cpuTicks = current.Times.Total - previous.Times.Total;
        if (cpuTicks < 0)
        {
            return MetricValue.Unavailable("tempo de CPU regrediu");
        }

        var percent = cpuTicks / TicksPerSecond / (wall.TotalSeconds * logicalProcessors) * 100d;
        return percent > 100d
            ? new MetricValue(100d, SampleQuality.Estimated, "limitado a 100% (granularidade dos contadores)")
            : new MetricValue(percent, SampleQuality.Valid, null);
    }
}
