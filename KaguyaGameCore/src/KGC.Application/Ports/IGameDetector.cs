using KGC.Domain.Processes;
using KGC.Domain.Profiles;

namespace KGC.Application.Ports;

/// <summary>Resultado da detecção de um jogo cadastrado.</summary>
public enum GameDetectionStatus
{
    NotRegistered,
    NotRunning,
    Confirmed,
    Ambiguous,
}

/// <param name="Status">Situação da detecção.</param>
/// <param name="Game">Instância confirmada; somente quando <paramref name="Status"/> é Confirmed.</param>
/// <param name="Candidates">Instâncias candidatas encontradas.</param>
/// <param name="Explanation">Explicação em pt-BR.</param>
public sealed record GameDetectionResult(
    GameDetectionStatus Status,
    ProcessIdentity? Game,
    IReadOnlyList<ProcessIdentity> Candidates,
    string Explanation);

/// <summary>Detecta se o jogo de um perfil está em execução. Nunca confirma por nome ou janela em foco.</summary>
public interface IGameDetector
{
    GameDetectionResult Detect(GameProfile profile, InventorySnapshot snapshot);
}
