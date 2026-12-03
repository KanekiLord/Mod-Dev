using KGC.Domain.Processes;
using KGC.Domain.Profiles;

namespace KGC.Domain.Safety;

/// <summary>
/// Confirmação ÚNICA de sessão de jogo (KGC-014). Um candidato por caminho só vira sessão confirmada se a sua identidade
/// for autorizável na sessão do usuário: caminho presente e igual ao cadastrado, sessão interativa atual (não 0), dono
/// igual ao usuário atual e classificação positiva (<see cref="ProcessCategory.UserApplication"/>). O mesmo objeto
/// alimenta a política (ações do jogo, de segundo plano e de energia) e a saída da CLI; só pode ser criado por
/// <see cref="TryCreate"/>.
/// </summary>
public sealed record SessionConfirmation
{
    private SessionConfirmation(ProcessIdentity game, string profileId, WindowsPath gamePath, int sessionId)
    {
        Game = game;
        ProfileId = profileId;
        GamePath = gamePath;
        SessionId = sessionId;
    }

    public ProcessIdentity Game { get; }

    public string ProfileId { get; }

    public WindowsPath GamePath { get; }

    public int SessionId { get; }

    public static SessionConfirmation? TryCreate(GameProfile profile, ProcessSnapshot candidate, int currentSessionId, out string reason)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(candidate);
        var identity = candidate.Identity;

        if (profile.GameExecutablePath is null)
        {
            reason = "perfil sem executável cadastrado";
            return null;
        }

        if (identity.ExecutablePath is null || !identity.ExecutablePath.Equals(profile.GameExecutablePath))
        {
            reason = "caminho do candidato ausente ou diferente do cadastrado";
            return null;
        }

        if (identity.SessionId == 0 || identity.SessionId != currentSessionId)
        {
            reason = "candidato fora da sessão interativa do usuário";
            return null;
        }

        if (identity.Owner != ProcessOwnerKind.CurrentUser)
        {
            reason = "dono do candidato não é o usuário atual (ou é desconhecido)";
            return null;
        }

        if (candidate.VerifiedCategory != ProcessCategory.UserApplication)
        {
            reason = "candidato sem classificação positiva como aplicativo do usuário";
            return null;
        }

        reason = "identidade autorizável na sessão";
        return new SessionConfirmation(identity, profile.Id, profile.GameExecutablePath, currentSessionId);
    }

    /// <summary>Coerência com o contexto de avaliação: mesmo perfil, mesmo caminho cadastrado e mesma sessão.</summary>
    public bool IsConsistentWith(GameProfile profile, int currentSessionId) =>
        profile is not null &&
        ProfileId == profile.Id &&
        profile.GameExecutablePath is not null && GamePath.Equals(profile.GameExecutablePath) &&
        Game.ExecutablePath is not null && Game.ExecutablePath.Equals(GamePath) &&
        SessionId == currentSessionId && Game.SessionId == currentSessionId &&
        Game.Owner == ProcessOwnerKind.CurrentUser;
}
