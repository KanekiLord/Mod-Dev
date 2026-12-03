using KGC.Domain.Processes;
using KGC.Domain.Profiles;
using KGC.Domain.Safety;

namespace KGC.Application.Ports;

/// <summary>Resultado da detecção de um jogo cadastrado.</summary>
public enum GameDetectionStatus
{
    NotRegistered,
    NotRunning,
    Confirmed,
    Ambiguous,

    /// <summary>Um único candidato por caminho, mas sua identidade não é autorizável na sessão (KGC-014).</summary>
    CandidateNotAuthorizable,

    /// <summary>
    /// O retorno do detector é incoerente com o instantâneo ou consigo mesmo (KGC-019); nenhuma sessão é confirmada.
    /// Atribuído pelo planejador, nunca aceito como confirmação.
    /// </summary>
    Inconsistent,
}

/// <param name="Status">Situação da detecção.</param>
/// <param name="Confirmation">Confirmação única de sessão; somente quando <paramref name="Status"/> é Confirmed.</param>
/// <param name="Candidates">Instâncias candidatas por caminho (candidato NÃO é sessão confirmada).</param>
/// <param name="Explanation">Explicação em pt-BR.</param>
public sealed record GameDetectionResult(
    GameDetectionStatus Status,
    SessionConfirmation? Confirmation,
    IReadOnlyList<ProcessIdentity> Candidates,
    string Explanation)
{
    /// <summary>Instância confirmada (derivada da confirmação única).</summary>
    public ProcessIdentity? Game => Confirmation?.Game;
}

/// <summary>Detecta se o jogo de um perfil está em execução. Nunca confirma por nome ou janela em foco.</summary>
public interface IGameDetector
{
    GameDetectionResult Detect(GameProfile profile, InventorySnapshot snapshot);
}
