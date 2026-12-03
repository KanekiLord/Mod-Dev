using KGC.Application.Ports;
using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;
using KGC.Domain.Safety;

namespace KGC.Application.Planning;

/// <summary>
/// Planejador dry-run. Só depende de dados observados e de políticas puras; não possui
/// referência a nenhuma porta mutante. Cada proposta é avaliada pela <see cref="ISafetyPolicy"/>.
/// </summary>
public sealed class DryRunActionPlanner : IActionPlanner
{
    private static readonly IReadOnlyList<string> ProcessPreconditions =
    [
        "Consentimento específico e válido para o tipo de ação e o alvo.",
        "Reabrir o processo e verificar a identidade no handle (PID + instante de criação + caminho).",
        "Reler o estado atual imediatamente antes; abortar se divergir do observado.",
        "Persistir a intenção no journal (Prepared) antes de mutar; se não puder gravar, não aplicar.",
        "Reavaliar a política de segurança no momento da execução.",
    ];

    private readonly IGameDetector _detector;
    private readonly ISafetyPolicy _policy;
    private readonly IClock _clock;
    private readonly Func<Guid> _newId;

    public DryRunActionPlanner(IGameDetector detector, ISafetyPolicy policy, IClock clock, Func<Guid>? idFactory = null)
    {
        _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _newId = idFactory ?? Guid.NewGuid;
    }

    public ActionPlan Plan(PlanningRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var profile = request.Profile;
        var snapshot = request.Snapshot;
        var detection = _detector.Detect(profile, snapshot);
        var context = new SafetyContext
        {
            Profile = profile,
            Confirmation = detection.Confirmation,
            CurrentSessionId = snapshot.CurrentSessionId,
            KgcProcesses = request.KgcProcesses,
            UserVetoes = request.UserVetoes,
        };

        var notes = new List<string> { detection.Explanation };
        if (snapshot.IsSynthetic)
        {
            notes.Add("Entrada sintética: o resultado não comprova comportamento real do Windows.");
        }

        if (profile.Mode == ProfileMode.Diagnostico)
        {
            notes.Add("Modo Diagnóstico: propostas são exibidas apenas para análise; todas são bloqueadas.");
        }

        var actions = new List<PlannedAction>();
        var game = detection.Game is null
            ? null
            : snapshot.Processes.FirstOrDefault(p => detection.Game.IsSameInstanceAs(p.Identity));

        if (game is not null && profile.GamePriority == PriorityClass.AboveNormal)
        {
            actions.Add(PlanPriority(game, PriorityClass.AboveNormal, "Elevar levemente a prioridade do jogo confirmado (perfil).", context));
        }

        // Uma única fonte: a mesma confirmação vai para a política (contexto) e para o plano/CLI (KGC-014).
        var sessionConfirmed = detection.Confirmation is not null && game is not null;
        if (!sessionConfirmed)
        {
            notes.Add("Sem sessão de jogo confirmada: somente diagnóstico e sugestões informativas; nenhuma ação é elegível.");
        }

        var touched = new HashSet<(int, DateTime)>();
        foreach (var rule in profile.AllowedBackgroundActions)
        {
            var targets = snapshot.Processes
                .Where(p => p.Identity.ExecutablePath is not null && p.Identity.ExecutablePath.Equals(rule.ExecutablePath))
                .Where(p => detection.Game is null || !detection.Game.IsSameInstanceAs(p.Identity))
                .OrderBy(p => p.Identity.Pid);

            foreach (var target in targets)
            {
                touched.Add((target.Identity.Pid, target.Identity.CreationTimeUtc));
                if (!sessionConfirmed)
                {
                    actions.Add(PlanInformational(target, rule.Action));
                    continue;
                }

                actions.Add(rule.Action switch
                {
                    BackgroundAction.BelowNormalPriority => PlanPriority(target, PriorityClass.BelowNormal, "Reduzir competição de CPU de aplicativo autorizado no perfil.", context),
                    BackgroundAction.EcoQoS => PlanEcoQoS(target, context),
                    _ => throw new InvalidOperationException("Ação de segundo plano desconhecida."),
                });
            }
        }

        var ignored = snapshot.Processes.Count - touched.Count - (detection.Game is null ? 0 : 1);
        notes.Add($"{snapshot.Processes.Count} processos observados; {Math.Max(ignored, 0)} sem autorização explícita foram ignorados (negação por padrão).");

        return new ActionPlan(
            _newId(),
            IsDryRun: true,
            sessionConfirmed,
            _clock.UtcNow,
            profile.Id,
            profile.Mode,
            snapshot.IsSynthetic,
            detection,
            actions,
            notes);
    }

    private PlannedAction PlanPriority(ProcessSnapshot target, PriorityClass desired, string justification, SafetyContext context)
    {
        ActionState observed = target.Priority is { } current
            ? new PriorityState(current)
            : new UnknownState("prioridade não legível");

        var proposal = NewProposal(ActionKind.SetProcessPriority, target, justification, observed, new PriorityState(desired));

        if (observed is PriorityState state)
        {
            if (state.Priority == desired)
            {
                return new PlannedAction(proposal, PlanDisposition.NoChangeNeeded, null, "O processo já está com a prioridade desejada.");
            }

            if (desired == PriorityClass.BelowNormal && state.Priority != PriorityClass.Normal)
            {
                return new PlannedAction(
                    proposal,
                    PlanDisposition.SkippedByPlanner,
                    null,
                    $"Prioridade atual {state.Priority} não é Normal: o KGC não sobrescreve configuração existente.");
            }

            if (desired == PriorityClass.AboveNormal && state.Priority != PriorityClass.Normal)
            {
                return new PlannedAction(
                    proposal,
                    PlanDisposition.SkippedByPlanner,
                    null,
                    $"Prioridade atual do jogo {state.Priority} não é Normal: preservada (pode ter sido definida pelo usuário).");
            }
        }

        return Evaluate(proposal, target, context);
    }

    private PlannedAction PlanEcoQoS(ProcessSnapshot target, SafetyContext context)
    {
        if (target.PowerThrottling is not { } observed)
        {
            var unknown = NewProposal(
                ActionKind.SetProcessEcoQoS,
                target,
                "Aplicar EcoQoS em aplicativo autorizado.",
                new UnknownState("ProcessPowerThrottling não legível"),
                new UnknownState("depende do estado atual"));
            return new PlannedAction(unknown, PlanDisposition.SkippedByPlanner, null, "Estado de throttling não legível: sem leitura-modificação-escrita segura.");
        }

        var desired = observed.WithEcoQoSOn();
        var proposal = NewProposal(ActionKind.SetProcessEcoQoS, target, "Aplicar EcoQoS em aplicativo autorizado (bits desconhecidos preservados).", observed, desired);
        return observed.IsEcoQoSExplicitlyOn
            ? new PlannedAction(proposal, PlanDisposition.NoChangeNeeded, null, "EcoQoS já está explicitamente ligado.")
            : Evaluate(proposal, target, context);
    }

    private PlannedAction PlanInformational(ProcessSnapshot target, BackgroundAction action)
    {
        var (kind, observed, desired) = action switch
        {
            BackgroundAction.BelowNormalPriority => (
                ActionKind.SetProcessPriority,
                target.Priority is { } p ? new PriorityState(p) : (ActionState)new UnknownState("prioridade não legível"),
                (ActionState)new PriorityState(PriorityClass.BelowNormal)),
            _ => (
                ActionKind.SetProcessEcoQoS,
                target.PowerThrottling ?? (ActionState)new UnknownState("ProcessPowerThrottling não legível"),
                target.PowerThrottling?.WithEcoQoSOn() ?? (ActionState)new UnknownState("depende do estado atual")),
        };

        var proposal = NewProposal(kind, target, "Sugestão informativa: regra do perfil para segundo plano.", observed, desired);
        return new PlannedAction(proposal, PlanDisposition.InformationalOnly, null, "Sem sessão de jogo confirmada: apenas sugestão informativa, não elegível.");
    }

    private PlannedAction Evaluate(ActionProposal proposal, ProcessSnapshot target, SafetyContext context)
    {
        var decision = _policy.Evaluate(proposal, target, context);
        return decision.IsAllowed
            ? new PlannedAction(proposal, PlanDisposition.EligibleAfterConsent, decision, decision.Explanation)
            : new PlannedAction(proposal, PlanDisposition.BlockedByPolicy, decision, decision.Explanation);
    }

    private ActionProposal NewProposal(ActionKind kind, ProcessSnapshot target, string justification, ActionState observed, ActionState desired) => new()
    {
        Id = _newId(),
        Kind = kind,
        TargetProcess = target.Identity,
        TargetDisplay = $"{target.NormalizedName} (PID {target.Identity.Pid})",
        Justification = justification,
        ObservedState = observed,
        DesiredState = desired,
        Scope = ActionScope.Process,
        Risk = RiskLevel.Low,
        Preconditions = ProcessPreconditions,
        RequiresConsent = true,
        RequiresElevation = false,
        Rollback = RollbackCapability.CompareAndRestore,
    };
}
