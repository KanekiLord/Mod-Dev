using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;
using KGC.Domain.Safety;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Domain;

[Trait("Category", "Unit")]
[Trait("Category", "Safety")]
public sealed class DefaultSafetyPolicyTests
{
    private readonly DefaultSafetyPolicy _policy = new();

    private SafetyDecision Evaluate(ActionProposal proposal, ProcessSnapshot target, GameProfile? profile = null, ProcessIdentity? game = null, IReadOnlyList<string>? vetoes = null, IReadOnlyList<ProcessIdentity>? kgc = null) =>
        _policy.Evaluate(proposal, target, TestData.Context(profile ?? TestData.Profile(), game, vetoes, kgc));

    // ---------- Caminhos permitidos (referência) ----------

    [Fact]
    public void JogoConfirmado_AboveNormal_PermitidoComConsentimento()
    {
        var game = TestData.Game();
        var decision = Evaluate(TestData.PriorityProposal(game, PriorityClass.AboveNormal), game, game: game.Identity);

        Assert.True(decision.IsAllowed, decision.Explanation);
        Assert.True(decision.RequiresConsent);
    }

    [Fact]
    public void AplicativoAutorizadoPorCaminho_BelowNormal_PermitidoNoModoGamer()
    {
        var browser = TestData.Browser();
        var decision = Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser);

        Assert.True(decision.IsAllowed, decision.Explanation);
        Assert.True(decision.RequiresConsent);
    }

    [Fact]
    public void AplicativoAutorizado_EcoQoS_Permitido()
    {
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: new PowerThrottlingState(0, 0));
        var decision = Evaluate(TestData.EcoQoSProposal(sync, sync.PowerThrottling!), sync);

        Assert.True(decision.IsAllowed, decision.Explanation);
    }

    // ---------- Proteção do sistema ----------

    public static TheoryData<string> CriticalNames() =>
    [
        "csrss.exe", "LSASS.EXE", "winlogon.exe", "services.exe", "smss.exe", "svchost.exe", "System",
        "MsMpEng.exe", "dwm.exe", "audiodg.exe", "explorer.exe", "ctfmon.exe", "Narrator.exe", "EasyAntiCheat.exe",
    ];

    [Theory]
    [MemberData(nameof(CriticalNames))]
    public void ProcessoCritico_PorNome_SempreNegado_MesmoAutorizadoNoPerfil(string image)
    {
        var path = @"C:\KGC-Fixture\Disfarce\" + (image.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? image : image + ".exe");
        var target = TestData.Proc(900, image, path);
        var profile = TestData.Profile(rules: [new BackgroundActionRule(WindowsPath.Parse(path), BackgroundAction.BelowNormalPriority)]);

        var decision = Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target, profile);

        Assert.False(decision.IsAllowed);
        Assert.True(decision.Reason is DenialReason.ProtectedName or DenialReason.KgcComponent, decision.Reason.ToString());
    }

    [Fact]
    public void NomeProtegidoNoCaminho_ComNomeDeImagemFalsificado_Negado()
    {
        var path = @"C:\Windows\System32\lsass.exe";
        var target = TestData.Proc(712, "inofensivo.exe", path);
        var profile = TestData.Profile(rules: [new BackgroundActionRule(WindowsPath.Parse(path), BackgroundAction.BelowNormalPriority)]);

        var decision = Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target, profile);

        Assert.Equal(DenialReason.ProtectedName, decision.Reason);
    }

    [Theory]
    [InlineData(ProcessCategory.CriticalSystem)]
    [InlineData(ProcessCategory.SystemService)]
    [InlineData(ProcessCategory.Security)]
    [InlineData(ProcessCategory.Driver)]
    [InlineData(ProcessCategory.AntiCheat)]
    [InlineData(ProcessCategory.Accessibility)]
    [InlineData(ProcessCategory.Input)]
    [InlineData(ProcessCategory.Audio)]
    [InlineData(ProcessCategory.Network)]
    public void CategoriaVerificadaProtegida_TemPrecedenciaSobreNomeInofensivo(ProcessCategory category)
    {
        var browser = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, category: category);

        var decision = Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser);

        Assert.Equal(DenialReason.ProtectedCategory, decision.Reason);
    }

    [Fact]
    public void ProprioKgc_PorIdentidade_Negado()
    {
        var self = TestData.Proc(7500, "algum-nome.exe", TestData.BrowserPath);

        var decision = Evaluate(TestData.PriorityProposal(self, PriorityClass.BelowNormal), self, kgc: [self.Identity]);

        Assert.Equal(DenialReason.KgcComponent, decision.Reason);
    }

    [Fact]
    public void ProcessoDeServicos_Sessao0_Negado()
    {
        var target = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, session: 0);

        Assert.Equal(DenialReason.OtherSession, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
    }

    [Fact]
    public void ProcessoDeOutraSessao_Negado()
    {
        var target = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, session: 2);

        Assert.Equal(DenialReason.OtherSession, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
    }

    [Theory]
    [InlineData(ProcessOwnerKind.OtherUser, DenialReason.NotOwnedByCurrentUser)]
    [InlineData(ProcessOwnerKind.System, DenialReason.NotOwnedByCurrentUser)]
    [InlineData(ProcessOwnerKind.Unknown, DenialReason.RequiredAttributeMissing)] // dono desconhecido: identidade não verificável
    public void ProcessoDeOutroProprietario_Negado(ProcessOwnerKind owner, DenialReason expected)
    {
        var target = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, owner: owner);

        Assert.Equal(expected, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    public void ProcessoElevadoOuIndeterminado_Negado(bool? elevated)
    {
        var target = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, elevated: elevated);

        Assert.Equal(DenialReason.ElevatedOrUnknownElevation, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
    }

    [Theory]
    [InlineData(ProcessAccess.Denied)]
    [InlineData(ProcessAccess.QueryLimited)]
    public void AcessoInsuficiente_Negado_SemTentarElevar(ProcessAccess access)
    {
        var target = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, access: access);

        Assert.Equal(DenialReason.InsufficientAccess, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
    }

    [Theory]
    [InlineData(PriorityClass.High)]
    [InlineData(PriorityClass.RealTime)]
    [InlineData(PriorityClass.Idle)]
    public void PrioridadeProibida_NegadaMesmoParaJogoConfirmado(PriorityClass forbidden)
    {
        var game = TestData.Game();

        var decision = Evaluate(TestData.PriorityProposal(game, forbidden), game, game: game.Identity);

        Assert.Equal(DenialReason.ForbiddenState, decision.Reason);
    }

    [Fact]
    public void PidReutilizado_IdentidadeDivergente_Negado()
    {
        var original = TestData.Browser();
        var proposal = TestData.PriorityProposal(original, PriorityClass.BelowNormal);
        var reused = TestData.Proc(original.Identity.Pid, "navegador.exe", TestData.BrowserPath, created: original.Identity.CreationTimeUtc.AddSeconds(30));

        Assert.Equal(DenialReason.IdentityMismatch, Evaluate(proposal, reused).Reason);
    }

    [Fact]
    public void TipoDeAcaoNaoRepresentavel_Negado()
    {
        var browser = TestData.Browser();
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal) with { Kind = (ActionKind)99 };

        Assert.Equal(DenialReason.ActionNotEnabled, Evaluate(proposal, browser).Reason);
    }

    // ---------- KGC-003: classificação positiva, identidade estrita e estado tipado ----------

    [Fact]
    public void CategoriaSemVerificacaoPositiva_Negada()
    {
        var target = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, category: ProcessCategory.Unverified);

        Assert.Equal(DenialReason.CategoryNotVerified, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
    }

    [Fact]
    public void JogoConfirmado_SemVerificacaoPositiva_Negado()
    {
        var game = TestData.Proc(5000, "jogo.exe", TestData.GamePath, category: ProcessCategory.Unverified);

        Assert.Equal(DenialReason.CategoryNotVerified, Evaluate(TestData.PriorityProposal(game, PriorityClass.AboveNormal), game, game: game.Identity).Reason);
    }

    [Fact]
    public void EstadoAnteriorDaProposta_DiferenteDoSnapshot_Negado()
    {
        var browser = TestData.Browser();
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal) with { ObservedState = new PriorityState(PriorityClass.AboveNormal) };

        Assert.Equal(DenialReason.ObservedStateMismatch, Evaluate(proposal, browser).Reason);
    }

    [Fact]
    public void EstadoAnteriorDeTipoIncompativel_Negado()
    {
        var browser = TestData.Browser();
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal) with { ObservedState = new PowerThrottlingState(0, 0) };

        Assert.Equal(DenialReason.ObservedStateMismatch, Evaluate(proposal, browser).Reason);
    }

    [Fact]
    public void EcoQoS_EstadoAnteriorDiferenteDoSnapshot_Negado()
    {
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: new PowerThrottlingState(0x4, 0x4));

        Assert.Equal(DenialReason.ObservedStateMismatch, Evaluate(TestData.EcoQoSProposal(sync, new PowerThrottlingState(0, 0)), sync).Reason);
    }

    [Theory]
    [InlineData(0x4u, 0x4u, 0x7u, 0x7u)] // liga bit 0x2 não autorizado
    [InlineData(0x4u, 0x4u, 0x1u, 0x1u)] // apaga bit desconhecido 0x4
    [InlineData(0x4u, 0x4u, 0x5u, 0x4u)] // só no ControlMask: não liga EcoQoS
    [InlineData(0x1u, 0x1u, 0x1u, 0x1u)] // já ligado: transição nula
    public void EcoQoS_AlteracaoDeBitsNaoAutorizados_Negada(uint control, uint state, uint desiredControl, uint desiredState)
    {
        var observed = new PowerThrottlingState(control, state);
        var sync = TestData.Proc(7100, "sincronizador.exe", TestData.SyncPath, throttling: observed);
        var proposal = TestData.EcoQoSProposal(sync, observed) with { DesiredState = new PowerThrottlingState(desiredControl, desiredState) };

        Assert.Equal(DenialReason.UnauthorizedStateTransition, Evaluate(proposal, sync).Reason);
    }

    [Theory]
    [InlineData(PriorityClass.High)]
    [InlineData(PriorityClass.BelowNormal)]
    [InlineData(PriorityClass.Idle)]
    public void Jogo_SomenteTransicaoDeNormal_Autorizada(PriorityClass current)
    {
        var game = TestData.Game(current);

        Assert.Equal(DenialReason.UnauthorizedStateTransition, Evaluate(TestData.PriorityProposal(game, PriorityClass.AboveNormal), game, game: game.Identity).Reason);
    }

    [Theory]
    [InlineData(PriorityClass.AboveNormal)]
    [InlineData(PriorityClass.High)]
    [InlineData(PriorityClass.Idle)]
    public void SegundoPlano_SomenteTransicaoDeNormal_Autorizada(PriorityClass current)
    {
        var browser = TestData.Browser(current);

        Assert.Equal(DenialReason.UnauthorizedStateTransition, Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser).Reason);
    }

    [Fact]
    public void CaminhoAusenteNaProposta_Negado()
    {
        var browser = TestData.Browser();
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal) with
        {
            TargetProcess = new ProcessIdentity(browser.Identity.Pid, browser.Identity.CreationTimeUtc, null, browser.Identity.SessionId, browser.Identity.Owner),
        };

        Assert.Equal(DenialReason.RequiredAttributeMissing, Evaluate(proposal, browser).Reason);
    }

    [Fact]
    public void DivergenciaDeSessao_EntrePropostaESnapshot_Negada()
    {
        var browser = TestData.Browser();
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal);
        var observed = browser with
        {
            Identity = new ProcessIdentity(browser.Identity.Pid, browser.Identity.CreationTimeUtc, browser.Identity.ExecutablePath, sessionId: 2, browser.Identity.Owner),
        };

        Assert.Equal(DenialReason.IdentityContextMismatch, Evaluate(proposal, observed).Reason);
    }

    [Fact]
    public void DivergenciaDeProprietario_EntrePropostaESnapshot_Negada()
    {
        var browser = TestData.Browser();
        var proposal = TestData.PriorityProposal(browser, PriorityClass.BelowNormal);
        var observed = browser with
        {
            Identity = new ProcessIdentity(browser.Identity.Pid, browser.Identity.CreationTimeUtc, browser.Identity.ExecutablePath, browser.Identity.SessionId, ProcessOwnerKind.OtherUser),
        };

        Assert.Equal(DenialReason.IdentityContextMismatch, Evaluate(proposal, observed).Reason);
    }

    // ---------- KGC-008: sessão confirmada ----------

    [Fact]
    public void SegundoPlano_SemJogoConfirmado_Negado()
    {
        var browser = TestData.Browser();

        var decision = _policy.Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser, TestData.Context(TestData.Profile(), noSession: true));

        Assert.Equal(DenialReason.NoConfirmedSession, decision.Reason);
    }

    // ---------- Veto e preservação ----------

    [Fact]
    public void AplicativoPreservado_Discord_NegadoMesmoAutorizadoNoPerfil()
    {
        var path = @"C:\KGC-Fixture\Discord\Discord.exe";
        var discord = TestData.Proc(6000, "Discord.exe", path);
        var profile = TestData.Profile(rules: [new BackgroundActionRule(WindowsPath.Parse(path), BackgroundAction.BelowNormalPriority)], protectedApps: []);

        var decision = Evaluate(TestData.PriorityProposal(discord, PriorityClass.BelowNormal), discord, profile);

        Assert.Equal(DenialReason.PreservedApp, decision.Reason);
    }

    [Fact]
    public void VetoDoUsuario_TemPrecedenciaSobrePerfil()
    {
        var browser = TestData.Browser();

        var byName = Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser, vetoes: ["NAVEGADOR.exe"]);
        var byPath = Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser, vetoes: [TestData.BrowserPath.ToUpperInvariant()]);

        Assert.Equal(DenialReason.UserVeto, byName.Reason);
        Assert.Equal(DenialReason.UserVeto, byPath.Reason);
    }

    [Fact]
    public void ProtecaoDoSistema_TemPrecedenciaSobreVeto()
    {
        var target = TestData.Proc(712, "lsass.exe", @"C:\Windows\System32\lsass.exe");

        var decision = Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target, vetoes: ["lsass"]);

        Assert.Equal(DenialReason.ProtectedName, decision.Reason);
    }

    // ---------- Perfil ----------

    [Fact]
    public void ModoDiagnostico_NegaTudo()
    {
        var profile = TestData.Profile(ProfileMode.Diagnostico);
        var game = TestData.Game();
        var browser = TestData.Browser();

        Assert.Equal(DenialReason.DiagnosticMode, Evaluate(TestData.PriorityProposal(game, PriorityClass.AboveNormal), game, profile, game.Identity).Reason);
        Assert.Equal(DenialReason.DiagnosticMode, Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser, profile).Reason);
    }

    [Fact]
    public void ModoLeve_PermiteJogo_NegaSegundoPlano()
    {
        var profile = TestData.Profile(ProfileMode.Leve);
        var game = TestData.Game();
        var browser = TestData.Browser();

        Assert.True(Evaluate(TestData.PriorityProposal(game, PriorityClass.AboveNormal), game, profile, game.Identity).IsAllowed);
        Assert.Equal(DenialReason.ModeDoesNotAllow, Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser, profile).Reason);
    }

    [Fact]
    public void ProcessoNaoAutorizado_NegadoPorPadrao()
    {
        var unknown = TestData.Proc(8000, "desconhecido.exe", @"C:\KGC-Fixture\X\desconhecido.exe");

        Assert.Equal(DenialReason.NotAuthorizedByProfile, Evaluate(TestData.PriorityProposal(unknown, PriorityClass.BelowNormal), unknown).Reason);
    }

    [Fact]
    public void NomeIgualAoDoJogo_SemIdentidadeConfirmada_NaoConcedeNada()
    {
        // Um javaw.exe qualquer não é o Minecraft: nome nunca autoriza.
        var game = TestData.Proc(5000, "javaw.exe", @"C:\KGC-Fixture\Minecraft\bin\javaw.exe");
        var otherJava = TestData.Proc(5100, "javaw.exe", @"C:\KGC-Fixture\OutroApp\bin\javaw.exe");
        var profile = TestData.Profile(gamePath: @"C:\KGC-Fixture\Minecraft\bin\javaw.exe");

        var decision = Evaluate(TestData.PriorityProposal(otherJava, PriorityClass.AboveNormal), otherJava, profile, game.Identity);

        Assert.False(decision.IsAllowed);
        Assert.Equal(DenialReason.NotAuthorizedByProfile, decision.Reason);
    }

    [Fact]
    public void SegundaInstanciaDoExecutavelDoJogo_NaoConfirmada_Negada()
    {
        var confirmed = TestData.Game();
        var second = TestData.Proc(5001, "jogo.exe", TestData.GamePath);

        var decision = Evaluate(TestData.PriorityProposal(second, PriorityClass.AboveNormal), second, game: confirmed.Identity);

        Assert.Equal(DenialReason.NotAuthorizedByProfile, decision.Reason);
    }

    [Theory]
    [InlineData(AntiCheatStatus.Unknown, DenialReason.AntiCheatNotCleared)]
    [InlineData(AntiCheatStatus.Present, DenialReason.AntiCheatPresent)]
    public void AntiCheatNaoEstabelecido_NenhumaAcaoNoJogo(AntiCheatStatus status, DenialReason expected)
    {
        var game = TestData.Game();

        var decision = Evaluate(TestData.PriorityProposal(game, PriorityClass.AboveNormal), game, TestData.Profile(antiCheat: status), game.Identity);

        Assert.Equal(expected, decision.Reason);
    }

    [Fact]
    public void JogoComEcoQoS_Negado()
    {
        var game = TestData.Proc(5000, "jogo.exe", TestData.GamePath, throttling: new PowerThrottlingState(0, 0));

        var decision = Evaluate(TestData.EcoQoSProposal(game, game.PowerThrottling!), game, game: game.Identity);

        Assert.Equal(DenialReason.NotAuthorizedByProfile, decision.Reason);
    }

    [Fact]
    public void AcaoDiferenteDaAutorizada_Negada()
    {
        // Navegador autorizado apenas para BelowNormal; EcoQoS não foi autorizado.
        var browser = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, throttling: new PowerThrottlingState(0, 0));

        var decision = Evaluate(TestData.EcoQoSProposal(browser, browser.PowerThrottling!), browser);

        Assert.Equal(DenialReason.NotAuthorizedByProfile, decision.Reason);
    }

    [Fact]
    public void EstadoAnteriorDesconhecido_Negado()
    {
        var browser = TestData.Browser(priority: null);

        Assert.Equal(DenialReason.PreviousStateUnknown, Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser).Reason);
    }

    [Fact]
    public void CaminhoInacessivel_NaoVerificavel_Negado()
    {
        var target = TestData.Proc(7600, "launcher.exe", null);

        Assert.Equal(DenialReason.RequiredAttributeMissing, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
    }

    private static ActionProposal PowerProposal(Guid desired) => TestData.PriorityProposal(TestData.Browser(), PriorityClass.Normal) with
    {
        Kind = ActionKind.SetPowerPlan,
        TargetProcess = null,
        Scope = ActionScope.Global,
        ObservedState = new PowerPlanState(Guid.Parse("381b4222-f694-41f0-9685-ff5bb260df2e")),
        DesiredState = new PowerPlanState(desired),
    };

    // ---------- KGC-015: energia indisponível até coordenação provada e autorizada ----------

    [Fact]
    public void PlanoDeEnergia_PorPadrao_Indisponivel_MesmoComPerfilESessaoValidos()
    {
        var plan = Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

        var decision = _policy.Evaluate(PowerProposal(plan), null, TestData.Context(TestData.Profile(powerPlan: plan)));

        Assert.False(decision.IsAllowed);
        Assert.Equal(DenialReason.ResourceCoordinationNotProven, decision.Reason);
        Assert.Equal(GlobalResourceGate.Disabled, TestData.Context(TestData.Profile()).PowerPlanGate);
    }

    [Fact]
    public void PlanoDeEnergia_CoordenacaoProvadaSemAutorizacao_Indisponivel()
    {
        var plan = Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

        var decision = _policy.Evaluate(PowerProposal(plan), null, TestData.Context(TestData.Profile(powerPlan: plan), powerGate: new GlobalResourceGate(true, false)));

        Assert.Equal(DenialReason.OwnerAuthorizationMissing, decision.Reason);
    }

    [Fact]
    public void PlanoDeEnergia_PortaoAberto_DemaisRegrasContinuamValendo()
    {
        // Cenário FUTURO simulado: só alcançável em código/teste; nenhum caminho de configuração abre o portão hoje.
        var plan = Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        var open = new GlobalResourceGate(true, true);
        var proposal = PowerProposal(plan);

        Assert.True(_policy.Evaluate(proposal, null, TestData.Context(TestData.Profile(powerPlan: plan), powerGate: open)).IsAllowed);
        Assert.Equal(DenialReason.NoConfirmedSession, _policy.Evaluate(proposal, null, TestData.Context(TestData.Profile(powerPlan: plan), noSession: true, powerGate: open)).Reason);
        Assert.Equal(DenialReason.NotAuthorizedByProfile, _policy.Evaluate(proposal, null, TestData.Context(TestData.Profile(powerPlan: Guid.NewGuid()), powerGate: open)).Reason);
        Assert.Equal(DenialReason.ModeDoesNotAllow, _policy.Evaluate(proposal, null, TestData.Context(TestData.Profile(ProfileMode.Leve, powerPlan: plan), powerGate: open)).Reason);
        Assert.Equal(
            DenialReason.PreviousStateUnknown,
            _policy.Evaluate(proposal with { ObservedState = new UnknownState("x") }, null, TestData.Context(TestData.Profile(powerPlan: plan), powerGate: open)).Reason);
    }

    // ---------- KGC-014: confirmação única e coerente ----------

    [Fact]
    public void ConfirmacaoDeOutroPerfil_NegaJogoESegundoPlano()
    {
        var game = TestData.Game();
        var browser = TestData.Browser();
        var otherProfile = TestData.Profile() with { Id = "outro-perfil" };
        var context = TestData.Context(TestData.Profile()) with { Confirmation = TestData.Confirm(otherProfile, game.Identity) };

        Assert.Equal(DenialReason.InconsistentSessionConfirmation, _policy.Evaluate(TestData.PriorityProposal(game, PriorityClass.AboveNormal), game, context).Reason);
        Assert.Equal(DenialReason.InconsistentSessionConfirmation, _policy.Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser, context).Reason);
    }

    [Fact]
    public void ConfirmacaoDeOutraSessao_NegaTodasAsAcoes()
    {
        var gameOtherSession = TestData.Proc(5000, "jogo.exe", TestData.GamePath, session: 2);
        var browser = TestData.Browser();
        var profile = TestData.Profile();
        var context = TestData.Context(profile) with { Confirmation = TestData.Confirm(profile, gameOtherSession.Identity, currentSessionId: 2) };

        Assert.Equal(DenialReason.InconsistentSessionConfirmation, _policy.Evaluate(TestData.PriorityProposal(browser, PriorityClass.BelowNormal), browser, context).Reason);
    }

    [Theory]
    [InlineData("outra-sessao")]
    [InlineData("sessao-0")]
    [InlineData("dono-desconhecido")]
    [InlineData("outro-usuario")]
    [InlineData("sem-classificacao")]
    [InlineData("caminho-diferente")]
    public void CandidatoNaoAutorizavel_NaoViraSessaoConfirmada(string caso)
    {
        var profile = TestData.Profile();
        var candidate = caso switch
        {
            "outra-sessao" => TestData.Proc(5000, "jogo.exe", TestData.GamePath, session: 2),
            "sessao-0" => TestData.Proc(5000, "jogo.exe", TestData.GamePath, session: 0),
            "dono-desconhecido" => TestData.Proc(5000, "jogo.exe", TestData.GamePath, owner: ProcessOwnerKind.Unknown),
            "outro-usuario" => TestData.Proc(5000, "jogo.exe", TestData.GamePath, owner: ProcessOwnerKind.OtherUser),
            "sem-classificacao" => TestData.Proc(5000, "jogo.exe", TestData.GamePath, category: ProcessCategory.Unverified),
            _ => TestData.Proc(5000, "jogo.exe", @"C:\KGC-Fixture\Outro\jogo.exe"),
        };

        Assert.Null(SessionConfirmation.TryCreate(profile, candidate, TestData.UserSession, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Fact]
    public void AcaoDeProcessoSemAlvo_Negada()
    {
        var proposal = TestData.PriorityProposal(TestData.Browser(), PriorityClass.BelowNormal);

        Assert.Equal(DenialReason.MissingTarget, _policy.Evaluate(proposal, null, TestData.Context(TestData.Profile())).Reason);
    }
}
