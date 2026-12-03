using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;

namespace KGC.Domain.Safety;

/// <summary>
/// Política padrão, negação por padrão. Precedência (Plano Mestre §2):
/// proteção do sistema &gt; veto explícito do usuário &gt; perfil do jogo &gt; regras globais &gt; heurísticas.
/// Nomes de processo só acrescentam negações. Autorização exige: identidade ESTRITA (PID, criação, caminho,
/// sessão e proprietário), categoria com verificação POSITIVA (<see cref="ProcessCategory.UserApplication"/>),
/// estado observado igual ao snapshot tipado, transição exatamente autorizada e, para ações de sessão, jogo
/// confirmado. Avalia apenas ações de avanço; restaurações seguem a tabela de reconciliação do journal (ADR 0005).
/// </summary>
public sealed class DefaultSafetyPolicy : ISafetyPolicy
{
    public SafetyDecision Evaluate(ActionProposal proposal, ProcessSnapshot? target, SafetyContext context)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(context);

        return proposal.Kind switch
        {
            ActionKind.SetProcessPriority or ActionKind.SetProcessEcoQoS => EvaluateProcessAction(proposal, target, context),
            ActionKind.SetPowerPlan => EvaluatePowerPlan(proposal, context),
            _ => SafetyDecision.Deny(DenialReason.ActionNotEnabled, "Tipo de ação desconhecido ou não habilitado."),
        };
    }

    private static SafetyDecision EvaluateProcessAction(ActionProposal proposal, ProcessSnapshot? target, SafetyContext context)
    {
        // 1. Proteção do sistema
        if (target is null || proposal.TargetProcess is null)
        {
            return SafetyDecision.Deny(DenialReason.MissingTarget, "Ação de processo sem alvo observado.");
        }

        var identity = EvaluateIdentity(proposal.TargetProcess, target.Identity);
        if (identity is not null)
        {
            return identity;
        }

        var system = EvaluateSystemProtection(target, context);
        if (system is not null)
        {
            return system;
        }

        var state = EvaluateObservedState(proposal, target);
        if (state is not null)
        {
            return state;
        }

        var forbidden = EvaluateForbiddenState(proposal);
        if (forbidden is not null)
        {
            return forbidden;
        }

        // 2. Veto explícito do usuário e lista de preservação
        if (MatchesAny(target, context.UserVetoes))
        {
            return SafetyDecision.Deny(DenialReason.UserVeto, "Processo vetado explicitamente pelo usuário.");
        }

        if (MatchesAny(target, context.PreservedApps) || MatchesAny(target, context.Profile.ProtectedApps))
        {
            return SafetyDecision.Deny(DenialReason.PreservedApp, "Aplicativo na lista de preservação.");
        }

        // 3. Perfil do jogo e sessão
        var profile = context.Profile;
        if (profile.Mode == ProfileMode.Diagnostico)
        {
            return SafetyDecision.Deny(DenialReason.DiagnosticMode, "Modo Diagnóstico: nenhuma alteração de estado.");
        }

        var confirmation = EvaluateConfirmation(context, out var inconsistent);
        if (inconsistent is not null)
        {
            return inconsistent;
        }

        var isConfirmedGame = confirmation is not null &&
                              confirmation.Game.VerifyForAuthorization(target.Identity) == IdentityVerification.Verified;
        var authorization = isConfirmedGame
            ? AuthorizeGameAction(proposal, profile)
            : AuthorizeBackgroundAction(proposal, target, context);
        if (authorization is not null)
        {
            return authorization;
        }

        return SafetyDecision.Allow(isConfirmedGame
            ? "Jogo confirmado por caminho cadastrado e identidade estrita; perfil autoriza a prioridade. Requer consentimento."
            : "Alvo autorizado explicitamente no perfil por caminho exato, com sessão de jogo confirmada. Requer consentimento.");
    }

    private static SafetyDecision? EvaluateIdentity(ProcessIdentity proposed, ProcessIdentity observed) =>
        proposed.VerifyForAuthorization(observed) switch
        {
            IdentityVerification.Verified => null,
            IdentityVerification.MissingRequiredAttribute => SafetyDecision.Deny(
                DenialReason.RequiredAttributeMissing,
                "Caminho do executável ou proprietário ausente: identidade não verificável para autorização."),
            IdentityVerification.DifferentInstance => SafetyDecision.Deny(
                DenialReason.IdentityMismatch,
                "A identidade observada não corresponde à proposta (PID reutilizado ou processo diferente)."),
            _ => SafetyDecision.Deny(
                DenialReason.IdentityContextMismatch,
                "Sessão ou proprietário observados divergem da proposta."),
        };

    private static SafetyDecision? EvaluateSystemProtection(ProcessSnapshot target, SafetyContext context)
    {
        var identity = target.Identity;

        if (target.VerifiedCategory == ProcessCategory.KgcComponent ||
            context.KgcProcesses.Any(kgc => kgc.IsSameInstanceAs(identity)) ||
            (ProtectedProcessCatalog.TryGetProtectedCategory(target.ImageName, out var nameCategory) && nameCategory == ProcessCategory.KgcComponent))
        {
            return SafetyDecision.Deny(DenialReason.KgcComponent, "Componentes do KGC nunca são alvo de otimização.");
        }

        if (target.VerifiedCategory is not (ProcessCategory.Unverified or ProcessCategory.UserApplication))
        {
            return SafetyDecision.Deny(DenialReason.ProtectedCategory, $"Categoria protegida verificada: {target.VerifiedCategory}.");
        }

        if (ProtectedProcessCatalog.TryGetProtectedCategory(target.ImageName, out var category) ||
            (identity.ExecutablePath is not null && ProtectedProcessCatalog.TryGetProtectedCategory(identity.ExecutablePath.FileName, out category)))
        {
            return SafetyDecision.Deny(DenialReason.ProtectedName, $"Nome protegido ({category}).");
        }

        if (target.VerifiedCategory != ProcessCategory.UserApplication)
        {
            return SafetyDecision.Deny(DenialReason.CategoryNotVerified, "Sem classificação positiva como aplicativo do usuário: somente leitura.");
        }

        if (identity.SessionId == 0 || identity.SessionId != context.CurrentSessionId)
        {
            return SafetyDecision.Deny(DenialReason.OtherSession, "Processo fora da sessão interativa do usuário (serviços ou outra sessão).");
        }

        if (identity.Owner != ProcessOwnerKind.CurrentUser)
        {
            return SafetyDecision.Deny(DenialReason.NotOwnedByCurrentUser, "Processo de outro usuário, do sistema ou de proprietário desconhecido.");
        }

        if (target.IsElevated != false)
        {
            return SafetyDecision.Deny(DenialReason.ElevatedOrUnknownElevation, "Processo elevado ou com elevação indeterminada é ignorado por padrão.");
        }

        if (target.Access != ProcessAccess.QueryAndSet)
        {
            return SafetyDecision.Deny(DenialReason.InsufficientAccess, "Acesso insuficiente sem elevação; o KGC não eleva para contornar.");
        }

        return null;
    }

    /// <summary>O estado observado da proposta precisa ser do tipo da ação e igual ao snapshot tipado atual.</summary>
    private static SafetyDecision? EvaluateObservedState(ActionProposal proposal, ProcessSnapshot target)
    {
        ActionState? snapshotState = proposal.Kind switch
        {
            ActionKind.SetProcessPriority => target.Priority is { } p ? new PriorityState(p) : null,
            ActionKind.SetProcessEcoQoS => target.PowerThrottling,
            _ => null,
        };

        if (snapshotState is null || proposal.ObservedState is UnknownState)
        {
            return SafetyDecision.Deny(DenialReason.PreviousStateUnknown, "Estado anterior desconhecido: não haveria como restaurar.");
        }

        return proposal.ObservedState == snapshotState
            ? null
            : SafetyDecision.Deny(DenialReason.ObservedStateMismatch, "Estado anterior da proposta difere do snapshot tipado atual.");
    }

    private static SafetyDecision? EvaluateForbiddenState(ActionProposal proposal)
    {
        switch (proposal.DesiredState)
        {
            case PriorityState { Priority: PriorityClass.High or PriorityClass.RealTime }:
                return SafetyDecision.Deny(DenialReason.ForbiddenState, "Prioridade High/RealTime automática é proibida.");
            case PriorityState { Priority: PriorityClass.Idle }:
                return SafetyDecision.Deny(DenialReason.ForbiddenState, "Prioridade Idle é agressiva demais e não é usada pelo KGC.");
            case PriorityState when proposal.Kind == ActionKind.SetProcessPriority:
                return null;
            case PowerThrottlingState desired when proposal.Kind == ActionKind.SetProcessEcoQoS:
                // Somente a transição do bit EcoQoS, preservando todos os demais bits (Plano Mestre v1.1 §4.1).
                return proposal.ObservedState is PowerThrottlingState observed && !observed.IsEcoQoSExplicitlyOn && desired == observed.WithEcoQoSOn()
                    ? null
                    : SafetyDecision.Deny(DenialReason.UnauthorizedStateTransition, "EcoQoS: só é permitido ligar o bit de execução, preservando os demais bits.");
            default:
                return SafetyDecision.Deny(DenialReason.ForbiddenState, "Estado desejado desconhecido ou incompatível com o tipo de ação.");
        }
    }

    private static SafetyDecision? AuthorizeGameAction(ActionProposal proposal, GameProfile profile)
    {
        switch (profile.AntiCheat)
        {
            case AntiCheatStatus.Unknown:
                return SafetyDecision.Deny(DenialReason.AntiCheatNotCleared, "Compatibilidade com anti-cheat não estabelecida: somente diagnóstico.");
            case AntiCheatStatus.Present:
                return SafetyDecision.Deny(DenialReason.AntiCheatPresent, "Jogo com anti-cheat: o KGC não interfere no processo do jogo.");
        }

        if (proposal.Kind != ActionKind.SetProcessPriority)
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Para o jogo, somente prioridade AboveNormal é permitida.");
        }

        if (profile.GamePriority != PriorityClass.AboveNormal ||
            proposal.DesiredState is not PriorityState { Priority: PriorityClass.AboveNormal })
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "O perfil não autoriza a prioridade solicitada para o jogo.");
        }

        return proposal.ObservedState is PriorityState { Priority: PriorityClass.Normal }
            ? null
            : SafetyDecision.Deny(DenialReason.UnauthorizedStateTransition, "Somente a transição Normal → AboveNormal é autorizada para o jogo.");
    }

    private static SafetyDecision? AuthorizeBackgroundAction(ActionProposal proposal, ProcessSnapshot target, SafetyContext context)
    {
        var profile = context.Profile;
        if (profile.Mode < ProfileMode.Gamer)
        {
            return SafetyDecision.Deny(DenialReason.ModeDoesNotAllow, $"O modo {profile.Mode} não permite ações em aplicativos de segundo plano.");
        }

        if (context.Confirmation is null)
        {
            return SafetyDecision.Deny(DenialReason.NoConfirmedSession, "Sem jogo confirmado: ações vinculadas à sessão são apenas sugestões informativas.");
        }

        var path = target.Identity.ExecutablePath!; // garantido pela verificação estrita de identidade
        if (profile.GameExecutablePath is not null && path.Equals(profile.GameExecutablePath))
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Instância do executável do jogo não confirmada como sessão ativa.");
        }

        var requiredAction = proposal switch
        {
            { Kind: ActionKind.SetProcessPriority, DesiredState: PriorityState { Priority: PriorityClass.BelowNormal } } => BackgroundAction.BelowNormalPriority,
            { Kind: ActionKind.SetProcessEcoQoS, DesiredState: PowerThrottlingState } => (BackgroundAction?)BackgroundAction.EcoQoS,
            _ => null,
        };

        if (requiredAction is null)
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Somente BelowNormal ou EcoQoS são permitidos em segundo plano.");
        }

        if (!profile.AllowedBackgroundActions.Any(rule => rule.Action == requiredAction && rule.ExecutablePath.Equals(path)))
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Alvo não autorizado explicitamente no perfil (deny-by-default).");
        }

        return requiredAction == BackgroundAction.BelowNormalPriority && proposal.ObservedState is not PriorityState { Priority: PriorityClass.Normal }
            ? SafetyDecision.Deny(DenialReason.UnauthorizedStateTransition, "Somente a transição Normal → BelowNormal é autorizada em segundo plano.")
            : null;
    }

    /// <summary>Confirmação única (KGC-014): precisa ser coerente com o perfil e a sessão avaliados.</summary>
    private static SessionConfirmation? EvaluateConfirmation(SafetyContext context, out SafetyDecision? inconsistent)
    {
        inconsistent = null;
        var confirmation = context.Confirmation;
        if (confirmation is not null && !confirmation.IsConsistentWith(context.Profile, context.CurrentSessionId))
        {
            inconsistent = SafetyDecision.Deny(
                DenialReason.InconsistentSessionConfirmation,
                "Confirmação de sessão incoerente com o perfil, o caminho cadastrado, a sessão ou o dono avaliados: nenhuma ação é elegível.");
        }

        return confirmation;
    }

    private static SafetyDecision EvaluatePowerPlan(ActionProposal proposal, SafetyContext context)
    {
        // Recurso global: indisponível até coordenação provada no alcance real E autorização correspondente (KGC-015).
        if (!context.PowerPlanGate.CoordinationProven)
        {
            return SafetyDecision.Deny(DenialReason.ResourceCoordinationNotProven, "Plano de energia indisponível: coordenação entre sessões ainda não provada (D-02).");
        }

        if (!context.PowerPlanGate.OwnerAuthorized)
        {
            return SafetyDecision.Deny(DenialReason.OwnerAuthorizationMissing, "Plano de energia indisponível: sem autorização do proprietário para o recurso global.");
        }

        var profile = context.Profile;
        if (profile.Mode == ProfileMode.Diagnostico)
        {
            return SafetyDecision.Deny(DenialReason.DiagnosticMode, "Modo Diagnóstico: nenhuma alteração de estado.");
        }

        if (profile.Mode < ProfileMode.Gamer)
        {
            return SafetyDecision.Deny(DenialReason.ModeDoesNotAllow, $"O modo {profile.Mode} não altera o plano de energia.");
        }

        EvaluateConfirmation(context, out var inconsistent);
        if (inconsistent is not null)
        {
            return inconsistent;
        }

        if (context.Confirmation is null)
        {
            return SafetyDecision.Deny(DenialReason.NoConfirmedSession, "Sem jogo confirmado: plano de energia não é alterado.");
        }

        if (proposal.DesiredState is not PowerPlanState desired || profile.PowerPlanGuid != desired.SchemeGuid)
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Plano de energia não corresponde ao configurado no perfil.");
        }

        if (proposal.ObservedState is not PowerPlanState observed)
        {
            return SafetyDecision.Deny(DenialReason.PreviousStateUnknown, "Plano de energia atual não foi lido: não haveria como restaurar.");
        }

        return observed == desired
            ? SafetyDecision.Deny(DenialReason.UnauthorizedStateTransition, "O plano de energia já é o desejado.")
            : SafetyDecision.Allow("Plano de energia existente configurado no perfil, com coordenação provada e autorizada; requer consentimento.");
    }

    private static bool MatchesAny(ProcessSnapshot target, IReadOnlyList<string> entries)
    {
        if (entries.Count == 0)
        {
            return false;
        }

        var name = target.NormalizedName;
        var path = target.Identity.ExecutablePath;
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                continue;
            }

            if (WindowsPath.TryParse(entry, out var entryPath, out _))
            {
                if (path is not null && path.Equals(entryPath))
                {
                    return true;
                }
            }
            else if (ProcessNames.Normalize(entry) == name)
            {
                return true;
            }
        }

        return false;
    }
}
