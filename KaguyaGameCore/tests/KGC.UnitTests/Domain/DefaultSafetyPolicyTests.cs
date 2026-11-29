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
    [InlineData(ProcessOwnerKind.OtherUser)]
    [InlineData(ProcessOwnerKind.System)]
    [InlineData(ProcessOwnerKind.Unknown)]
    public void ProcessoDeOutroProprietario_Negado(ProcessOwnerKind owner)
    {
        var target = TestData.Proc(7000, "navegador.exe", TestData.BrowserPath, owner: owner);

        Assert.Equal(DenialReason.NotOwnedByCurrentUser, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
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
    public void EncerrarAplicativo_NaoHabilitadoNestaVersao()
    {
        var browser = TestData.Browser();
        var proposal = TestData.PriorityProposal(browser, PriorityClass.Normal) with { Kind = ActionKind.CloseApplication };

        Assert.Equal(DenialReason.ActionNotEnabled, Evaluate(proposal, browser, TestData.Profile(ProfileMode.Extremo)).Reason);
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

        Assert.Equal(DenialReason.NotAuthorizedByProfile, Evaluate(TestData.PriorityProposal(target, PriorityClass.BelowNormal), target).Reason);
    }

    [Fact]
    public void PlanoDeEnergia_SomenteGuidDoPerfil_ComEstadoAnteriorLido()
    {
        var plan = Guid.Parse("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        var proposal = TestData.PriorityProposal(TestData.Browser(), PriorityClass.Normal) with
        {
            Kind = ActionKind.SetPowerPlan,
            TargetProcess = null,
            Scope = ActionScope.Global,
            ObservedState = new PowerPlanState(Guid.Parse("381b4222-f694-41f0-9685-ff5bb260df2e")),
            DesiredState = new PowerPlanState(plan),
        };

        Assert.True(_policy.Evaluate(proposal, null, TestData.Context(TestData.Profile(powerPlan: plan))).IsAllowed);
        Assert.Equal(DenialReason.NotAuthorizedByProfile, _policy.Evaluate(proposal, null, TestData.Context(TestData.Profile(powerPlan: Guid.NewGuid()))).Reason);
        Assert.Equal(DenialReason.ModeDoesNotAllow, _policy.Evaluate(proposal, null, TestData.Context(TestData.Profile(ProfileMode.Leve, powerPlan: plan))).Reason);
        Assert.Equal(
            DenialReason.PreviousStateUnknown,
            _policy.Evaluate(proposal with { ObservedState = new UnknownState("x") }, null, TestData.Context(TestData.Profile(powerPlan: plan))).Reason);
    }

    [Fact]
    public void AcaoDeProcessoSemAlvo_Negada()
    {
        var proposal = TestData.PriorityProposal(TestData.Browser(), PriorityClass.BelowNormal);

        Assert.Equal(DenialReason.MissingTarget, _policy.Evaluate(proposal, null, TestData.Context(TestData.Profile())).Reason);
    }
}
