using KGC.Domain.Actions;

namespace KGC.Application.Ports;

/// <summary>Consentimento específico por tipo de ação e alvo, com expiração.</summary>
public sealed record ConsentGrant(
    Guid Id,
    ActionKind Kind,
    string TargetKey,
    string ProfileId,
    int ProfileRevision,
    DateTimeOffset GrantedAtUtc,
    DateTimeOffset ExpiresAtUtc)
{
    /// <summary>Consentimento vale somente dentro da janela e para a mesma revisão do perfil.</summary>
    public bool IsValidAt(DateTimeOffset nowUtc, int currentProfileRevision) =>
        nowUtc >= GrantedAtUtc && nowUtc < ExpiresAtUtc && currentProfileRevision == ProfileRevision;
}

/// <summary>Armazenamento de consentimentos. Implementação: Fase 2.</summary>
public interface IConsentStore
{
    ValueTask<ConsentGrant?> FindAsync(ActionKind kind, string targetKey, string profileId, CancellationToken cancellationToken);
}
