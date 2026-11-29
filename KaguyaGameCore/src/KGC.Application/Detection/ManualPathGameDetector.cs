using KGC.Application.Ports;
using KGC.Domain.Profiles;

namespace KGC.Application.Detection;

/// <summary>
/// Detector baseado no cadastro manual de caminho (primeiro caminho confiável, seção 7).
/// Não usa nome de processo, janela em foco nem linha de comando. Mais de uma instância
/// com o mesmo caminho é tratada como ambígua: nenhuma é confirmada.
/// </summary>
public sealed class ManualPathGameDetector : IGameDetector
{
    public GameDetectionResult Detect(GameProfile profile, InventorySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(snapshot);

        if (profile.GameExecutablePath is null)
        {
            return new GameDetectionResult(
                GameDetectionStatus.NotRegistered,
                null,
                [],
                "Perfil sem executável cadastrado: jogo desconhecido permanece somente leitura.");
        }

        var candidates = snapshot.Processes
            .Where(p => p.Identity.ExecutablePath is not null && p.Identity.ExecutablePath.Equals(profile.GameExecutablePath))
            .Select(p => p.Identity)
            .ToList();

        return candidates.Count switch
        {
            0 => new GameDetectionResult(GameDetectionStatus.NotRunning, null, [], "Nenhum processo com o caminho cadastrado foi encontrado."),
            1 => new GameDetectionResult(GameDetectionStatus.Confirmed, candidates[0], candidates, $"Jogo confirmado pelo caminho cadastrado (PID {candidates[0].Pid})."),
            _ => new GameDetectionResult(
                GameDetectionStatus.Ambiguous,
                null,
                candidates,
                $"{candidates.Count} instâncias com o mesmo caminho: detecção ambígua, nenhuma ação sobre o jogo."),
        };
    }
}
