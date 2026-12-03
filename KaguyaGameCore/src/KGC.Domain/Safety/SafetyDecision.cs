namespace KGC.Domain.Safety;

/// <summary>Motivo de negação. A ordem segue a precedência: proteção do sistema > veto > perfil.</summary>
public enum DenialReason
{
    // Proteção do sistema (precedência máxima)
    MissingTarget,
    RequiredAttributeMissing,
    IdentityMismatch,
    IdentityContextMismatch,
    KgcComponent,
    ProtectedCategory,
    ProtectedName,
    CategoryNotVerified,
    OtherSession,
    NotOwnedByCurrentUser,
    ElevatedOrUnknownElevation,
    InsufficientAccess,
    PreviousStateUnknown,
    ObservedStateMismatch,
    ForbiddenState,
    UnauthorizedStateTransition,
    ActionNotEnabled,
    ResourceCoordinationNotProven,
    OwnerAuthorizationMissing,

    // Veto explícito do usuário
    UserVeto,
    PreservedApp,

    // Perfil do jogo e sessão
    DiagnosticMode,
    ModeDoesNotAllow,
    NoConfirmedSession,
    InconsistentSessionConfirmation,
    NotAuthorizedByProfile,
    AntiCheatNotCleared,
    AntiCheatPresent,
}

/// <summary>Decisão da política de segurança sobre uma proposta.</summary>
public sealed record SafetyDecision
{
    private SafetyDecision(bool isAllowed, DenialReason? reason, string explanation, bool requiresConsent)
    {
        IsAllowed = isAllowed;
        Reason = reason;
        Explanation = explanation;
        RequiresConsent = requiresConsent;
    }

    public bool IsAllowed { get; }

    public DenialReason? Reason { get; }

    public string Explanation { get; }

    /// <summary>Permissão da política nunca dispensa consentimento: sempre verdadeiro quando permitido.</summary>
    public bool RequiresConsent { get; }

    public static SafetyDecision Allow(string explanation) => new(true, null, explanation, requiresConsent: true);

    public static SafetyDecision Deny(DenialReason reason, string explanation) => new(false, reason, explanation, requiresConsent: false);
}
