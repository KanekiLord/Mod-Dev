using KGC.Application.Ports;
using KGC.Domain.Profiles;
using KGC.Domain.Safety;

namespace KGC.Application.Detection;

/// <summary>
/// Detector baseado no cadastro manual de caminho (primeiro caminho confiável, seção 7). Não usa nome de processo,
/// janela em foco nem linha de comando. Distingue CANDIDATO por caminho de SESSÃO CONFIRMADA (KGC-014): o único
/// candidato só é confirmado por <see cref="SessionConfirmation.TryCreate"/>. Mais de uma instância é ambígua.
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
            .ToList();
        var identities = candidates.Select(c => c.Identity).ToList();

        switch (candidates.Count)
        {
            case 0:
                return new GameDetectionResult(GameDetectionStatus.NotRunning, null, [], "Nenhum processo com o caminho cadastrado foi encontrado.");
            case > 1:
                return new GameDetectionResult(
                    GameDetectionStatus.Ambiguous,
                    null,
                    identities,
                    $"{candidates.Count} instâncias com o mesmo caminho: detecção ambígua, nenhuma ação.");
        }

        var confirmation = SessionConfirmation.TryCreate(profile, candidates[0], snapshot.CurrentSessionId, out var reason);
        return confirmation is null
            ? new GameDetectionResult(
                GameDetectionStatus.CandidateNotAuthorizable,
                null,
                identities,
                $"Candidato por caminho (PID {candidates[0].Identity.Pid}) não confirmado: {reason}.")
            : new GameDetectionResult(
                GameDetectionStatus.Confirmed,
                confirmation,
                identities,
                $"Jogo confirmado pelo caminho cadastrado e identidade autorizável na sessão (PID {confirmation.Game.Pid}).");
    }
}
