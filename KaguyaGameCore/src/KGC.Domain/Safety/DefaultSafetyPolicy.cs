using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;

namespace KGC.Domain.Safety;

/// <summary>
/// Política padrão, negação por padrão. Precedência (seção 2 do plano mestre):
/// proteção do sistema &gt; veto explícito do usuário &gt; perfil do jogo &gt; regras globais &gt; heurísticas.
/// Nomes de processo só acrescentam negações; autorização exige identidade confirmada (jogo)
/// ou caminho exato autorizado no perfil (segundo plano).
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
            ActionKind.CloseApplication => SafetyDecision.Deny(
                DenialReason.ActionNotEnabled,
                "Encerrar aplicativos não está habilitado nesta versão; exigirá integração cooperativa e consentimento específico (Fase 8)."),
            _ => SafetyDecision.Deny(DenialReason.ActionNotEnabled, "Tipo de ação desconhecido."),
        };
    }

    private static SafetyDecision EvaluateProcessAction(ActionProposal proposal, ProcessSnapshot? target, SafetyContext context)
    {
        // 1. Proteção do sistema
        if (target is null || proposal.TargetProcess is null)
        {
            return SafetyDecision.Deny(DenialReason.MissingTarget, "Ação de processo sem alvo observado.");
        }

        if (!proposal.TargetProcess.IsSameInstanceAs(target.Identity))
        {
            return SafetyDecision.Deny(DenialReason.IdentityMismatch, "A identidade observada não corresponde à proposta (PID reutilizado ou processo diferente).");
        }

        var system = EvaluateSystemProtection(target, context);
        if (system is not null)
        {
            return system;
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

        // 3. Perfil do jogo
        var profile = context.Profile;
        if (profile.Mode == ProfileMode.Diagnostico)
        {
            return SafetyDecision.Deny(DenialReason.DiagnosticMode, "Modo Diagnóstico: nenhuma alteração de estado.");
        }

        var isConfirmedGame = context.ConfirmedGame is not null && context.ConfirmedGame.IsSameInstanceAs(target.Identity);
        var authorization = isConfirmedGame
            ? AuthorizeGameAction(proposal, profile)
            : AuthorizeBackgroundAction(proposal, target, profile);
        if (authorization is not null)
        {
            return authorization;
        }

        if (proposal.ObservedState is UnknownState)
        {
            return SafetyDecision.Deny(DenialReason.PreviousStateUnknown, "Estado anterior desconhecido: não haveria como restaurar.");
        }

        return SafetyDecision.Allow(isConfirmedGame
            ? "Jogo confirmado por caminho cadastrado; perfil autoriza a prioridade. Requer consentimento."
            : "Alvo autorizado explicitamente no perfil por caminho exato. Requer consentimento.");
    }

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

    private static SafetyDecision? EvaluateForbiddenState(ActionProposal proposal)
    {
        switch (proposal.DesiredState)
        {
            case PriorityState { Priority: PriorityClass.High or PriorityClass.RealTime }:
                return SafetyDecision.Deny(DenialReason.ForbiddenState, "Prioridade High/RealTime automática é proibida.");
            case PriorityState { Priority: PriorityClass.Idle }:
                return SafetyDecision.Deny(DenialReason.ForbiddenState, "Prioridade Idle é agressiva demais e não é usada pelo KGC.");
            case PriorityState when proposal.Kind != ActionKind.SetProcessPriority:
            case PowerThrottlingState when proposal.Kind != ActionKind.SetProcessEcoQoS:
                return SafetyDecision.Deny(DenialReason.ForbiddenState, "Estado desejado incompatível com o tipo de ação.");
            case PriorityState or PowerThrottlingState:
                return null;
            default:
                return SafetyDecision.Deny(DenialReason.ForbiddenState, "Estado desejado desconhecido ou não aplicável.");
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

        return null;
    }

    private static SafetyDecision? AuthorizeBackgroundAction(ActionProposal proposal, ProcessSnapshot target, GameProfile profile)
    {
        if (profile.Mode < ProfileMode.Gamer)
        {
            return SafetyDecision.Deny(DenialReason.ModeDoesNotAllow, $"O modo {profile.Mode} não permite ações em aplicativos de segundo plano.");
        }

        var path = target.Identity.ExecutablePath;
        if (path is null)
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Caminho do executável inacessível: alvo não verificável.");
        }

        if (profile.GameExecutablePath is not null && path.Equals(profile.GameExecutablePath))
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Instância do executável do jogo não confirmada como sessão ativa.");
        }

        var requiredAction = proposal switch
        {
            { Kind: ActionKind.SetProcessPriority, DesiredState: PriorityState { Priority: PriorityClass.BelowNormal } } => BackgroundAction.BelowNormalPriority,
            { Kind: ActionKind.SetProcessEcoQoS, DesiredState: PowerThrottlingState { IsEcoQoSExplicitlyOn: true } } => (BackgroundAction?)BackgroundAction.EcoQoS,
            _ => null,
        };

        if (requiredAction is null)
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Somente BelowNormal ou EcoQoS são permitidos em segundo plano.");
        }

        var authorized = profile.AllowedBackgroundActions.Any(rule => rule.Action == requiredAction && rule.ExecutablePath.Equals(path));
        return authorized
            ? null
            : SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Alvo não autorizado explicitamente no perfil (deny-by-default).");
    }

    private static SafetyDecision EvaluatePowerPlan(ActionProposal proposal, SafetyContext context)
    {
        var profile = context.Profile;
        if (profile.Mode == ProfileMode.Diagnostico)
        {
            return SafetyDecision.Deny(DenialReason.DiagnosticMode, "Modo Diagnóstico: nenhuma alteração de estado.");
        }

        if (profile.Mode < ProfileMode.Gamer)
        {
            return SafetyDecision.Deny(DenialReason.ModeDoesNotAllow, $"O modo {profile.Mode} não altera o plano de energia.");
        }

        if (proposal.DesiredState is not PowerPlanState desired || profile.PowerPlanGuid != desired.SchemeGuid)
        {
            return SafetyDecision.Deny(DenialReason.NotAuthorizedByProfile, "Plano de energia não corresponde ao configurado no perfil.");
        }

        if (proposal.ObservedState is not PowerPlanState)
        {
            return SafetyDecision.Deny(DenialReason.PreviousStateUnknown, "Plano de energia atual não foi lido: não haveria como restaurar.");
        }

        return SafetyDecision.Allow("Plano de energia existente configurado no perfil. Ação global serializada; requer consentimento.");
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
