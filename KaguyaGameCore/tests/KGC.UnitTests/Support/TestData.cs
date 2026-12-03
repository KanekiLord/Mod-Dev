using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;
using KGC.Domain.Safety;

namespace KGC.UnitTests.Support;

/// <summary>Construtores de dados sintéticos para testes. Nenhum dado real.</summary>
internal static class TestData
{
    public const int UserSession = 1;
    public const string GamePath = @"C:\KGC-Fixture\Jogo\jogo.exe";
    public const string BrowserPath = @"C:\KGC-Fixture\Navegador\navegador.exe";
    public const string SyncPath = @"C:\KGC-Fixture\Sync\sincronizador.exe";

    public static readonly DateTime T0 = new(2026, 1, 10, 20, 0, 0, DateTimeKind.Utc);

    public static ProcessSnapshot Proc(
        int pid,
        string image,
        string? path,
        int session = UserSession,
        ProcessOwnerKind owner = ProcessOwnerKind.CurrentUser,
        ProcessAccess access = ProcessAccess.QueryAndSet,
        bool? elevated = false,
        PriorityClass? priority = PriorityClass.Normal,
        PowerThrottlingState? throttling = null,
        ProcessCategory category = ProcessCategory.UserApplication,
        DateTime? created = null)
    {
        var identity = new ProcessIdentity(pid, created ?? T0.AddMinutes(-pid), path is null ? null : WindowsPath.Parse(path), session, owner);
        return new ProcessSnapshot(identity, image, access, elevated, priority, throttling, category);
    }

    public static ProcessSnapshot Game(PriorityClass? priority = PriorityClass.Normal) => Proc(5000, "jogo.exe", GamePath, priority: priority);

    public static ProcessSnapshot Browser(PriorityClass? priority = PriorityClass.Normal, int pid = 7000) => Proc(pid, "navegador.exe", BrowserPath, priority: priority);

    public static GameProfile Profile(
        ProfileMode mode = ProfileMode.Gamer,
        string? gamePath = GamePath,
        PriorityClass? gamePriority = PriorityClass.AboveNormal,
        AntiCheatStatus antiCheat = AntiCheatStatus.None,
        IReadOnlyList<BackgroundActionRule>? rules = null,
        IReadOnlyList<string>? protectedApps = null,
        Guid? powerPlan = null) => new()
        {
            SchemaVersion = 1,
            Id = "perfil-teste",
            DisplayName = "Perfil de teste",
            Mode = mode,
            AutoActivate = false,
            GameExecutablePath = gamePath is null ? null : WindowsPath.Parse(gamePath),
            GamePriority = gamePriority,
            PowerPlanGuid = powerPlan,
            AllowedBackgroundActions = rules ??
            [
                new BackgroundActionRule(WindowsPath.Parse(BrowserPath), BackgroundAction.BelowNormalPriority),
                new BackgroundActionRule(WindowsPath.Parse(SyncPath), BackgroundAction.EcoQoS),
            ],
            ProtectedApps = protectedApps ?? ["Discord", "OBS"],
            AdaptiveActionsEnabled = false,
            AntiCheat = antiCheat,
        };

    /// <summary>
    /// Contexto com sessão de jogo confirmada por padrão (o jogo de <see cref="Game"/>), salvo <paramref name="noSession"/>.
    /// A confirmação é construída pela fábrica do domínio: cenário inválido lança, nunca vira contexto sem sessão em silêncio.
    /// </summary>
    public static SafetyContext Context(
        GameProfile profile,
        ProcessIdentity? game = null,
        IReadOnlyList<string>? vetoes = null,
        IReadOnlyList<ProcessIdentity>? kgc = null,
        bool noSession = false,
        GlobalResourceGate? powerGate = null) => new()
        {
            Profile = profile,
            Confirmation = noSession ? null : Confirm(profile, game ?? Game().Identity),
            CurrentSessionId = UserSession,
            KgcProcesses = kgc ?? [],
            UserVetoes = vetoes ?? [],
            PowerPlanGate = powerGate ?? GlobalResourceGate.Disabled,
        };

    public static SessionConfirmation Confirm(GameProfile profile, ProcessIdentity game, int currentSessionId = UserSession)
    {
        var snapshot = new ProcessSnapshot(game, game.ExecutablePath?.FileName ?? "jogo.exe", ProcessAccess.QueryAndSet, false, PriorityClass.Normal, null, ProcessCategory.UserApplication);
        return SessionConfirmation.TryCreate(profile, snapshot, currentSessionId, out var reason)
            ?? throw new InvalidOperationException("Cenário de teste inválido: " + reason);
    }

    public static ActionProposal PriorityProposal(ProcessSnapshot target, PriorityClass desired) => new()
    {
        Id = Guid.NewGuid(),
        Kind = ActionKind.SetProcessPriority,
        TargetProcess = target.Identity,
        TargetDisplay = target.NormalizedName,
        Justification = "teste",
        ObservedState = target.Priority is { } p ? new PriorityState(p) : new UnknownState("teste"),
        DesiredState = new PriorityState(desired),
        Scope = ActionScope.Process,
        Risk = RiskLevel.Low,
        Preconditions = [],
        RequiresConsent = true,
        RequiresElevation = false,
        Rollback = RollbackCapability.CompareAndRestore,
    };

    public static ActionProposal EcoQoSProposal(ProcessSnapshot target, PowerThrottlingState observed) => PriorityProposal(target, PriorityClass.Normal) with
    {
        Kind = ActionKind.SetProcessEcoQoS,
        ObservedState = observed,
        DesiredState = observed.WithEcoQoSOn(),
    };

    public static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);
}
