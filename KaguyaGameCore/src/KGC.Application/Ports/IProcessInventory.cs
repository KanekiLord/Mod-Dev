using KGC.Domain.Processes;

namespace KGC.Application.Ports;

/// <summary>Instantâneo somente leitura dos processos visíveis.</summary>
/// <param name="CapturedAtUtc">Instante da captura.</param>
/// <param name="Source">Origem (por exemplo, "fixture" ou "windows").</param>
/// <param name="IsSynthetic">Verdadeiro para dados sintéticos: não comprovam comportamento real do Windows.</param>
/// <param name="CurrentSessionId">Sessão interativa do usuário atual.</param>
/// <param name="Processes">Processos observados.</param>
public sealed record InventorySnapshot(
    DateTimeOffset CapturedAtUtc,
    string Source,
    bool IsSynthetic,
    int CurrentSessionId,
    IReadOnlyList<ProcessSnapshot> Processes);

/// <summary>Porta de inventário de processos. Implementações são obrigatoriamente somente leitura.</summary>
public interface IProcessInventory
{
    ValueTask<InventorySnapshot> CaptureAsync(CancellationToken cancellationToken);
}
