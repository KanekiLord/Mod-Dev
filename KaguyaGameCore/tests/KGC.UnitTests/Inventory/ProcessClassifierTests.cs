using KGC.Application.Inventory;
using KGC.Domain.Processes;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Inventory;

[Trait("Category", "Unit")]
public sealed class ProcessClassifierTests
{
    private static readonly ClassificationEnvironment Env = new(
        WindowsPath.Parse(@"C:\Windows"),
        [WindowsPath.Parse(@"C:\KGC-Fixture\KGC")],
        TestData.UserSession,
        OwnProcessId: 9999);

    private static ProcessFacts Facts(
        string? path = @"C:\KGC-Fixture\Jogos\jogo.exe",
        int session = TestData.UserSession,
        ProcessOwnerKind owner = ProcessOwnerKind.CurrentUser,
        bool? elevated = false,
        int pid = 100,
        string name = "jogo.exe") =>
        new(pid, name, path is null ? null : WindowsPath.Parse(path), session, owner, elevated);

    [Fact]
    public void AplicativoDoUsuarioComTodosOsFatos_ClassificacaoPositiva() =>
        Assert.Equal(ProcessCategory.UserApplication, new ProcessClassifier(Env).Classify(Facts()).Category);

    public static TheoryData<string, ProcessCategory> Negativos() => new()
    {
        { "proprio-pid", ProcessCategory.KgcComponent },
        { "diretorio-kgc", ProcessCategory.KgcComponent },
        { "nome-protegido", ProcessCategory.CriticalSystem },
        { "arquivo-protegido-no-caminho", ProcessCategory.Audio },
        { "conta-do-sistema", ProcessCategory.SystemService },
        { "sessao-0", ProcessCategory.SystemService },
        { "dentro-do-windows", ProcessCategory.SystemService },
        { "caminho-inacessivel", ProcessCategory.Unverified },
        { "outro-usuario", ProcessCategory.Unverified },
        { "dono-desconhecido", ProcessCategory.Unverified },
        { "elevado", ProcessCategory.Unverified },
        { "elevacao-indeterminada", ProcessCategory.Unverified },
        { "outra-sessao", ProcessCategory.Unverified },
    };

    [Theory]
    [MemberData(nameof(Negativos))]
    public void SemTodosOsFatos_NuncaEhClassificacaoPositiva(string caso, ProcessCategory expected)
    {
        var facts = caso switch
        {
            "proprio-pid" => Facts(pid: 9999),
            "diretorio-kgc" => Facts(path: @"C:\KGC-Fixture\KGC\kgc.exe"),
            "nome-protegido" => Facts(name: "lsass.exe"),
            "arquivo-protegido-no-caminho" => Facts(path: @"C:\KGC-Fixture\x\audiodg.exe", name: "disfarce.exe"),
            "conta-do-sistema" => Facts(owner: ProcessOwnerKind.System),
            "sessao-0" => Facts(session: 0),
            "dentro-do-windows" => Facts(path: @"C:\WINDOWS\explorer2.exe"),
            "caminho-inacessivel" => Facts(path: null),
            "outro-usuario" => Facts(owner: ProcessOwnerKind.OtherUser),
            "dono-desconhecido" => Facts(owner: ProcessOwnerKind.Unknown),
            "elevado" => Facts(elevated: true),
            "elevacao-indeterminada" => Facts(elevated: null),
            _ => Facts(session: 2),
        };

        var (category, reason) = new ProcessClassifier(Env).Classify(facts);

        Assert.Equal(expected, category);
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Fact]
    public void DiretorioDoWindowsDesconhecido_NaoHaClassificacaoPositiva() =>
        Assert.Equal(ProcessCategory.Unverified, new ProcessClassifier(Env with { WindowsDirectory = null }).Classify(Facts()).Category);

    [Fact]
    public void PrefixoDeDiretorio_ComparaPorSegmento_NaoPorTexto()
    {
        // "C:\WindowsApps\x.exe" NÃO está dentro de "C:\Windows".
        Assert.Equal(ProcessCategory.UserApplication, new ProcessClassifier(Env).Classify(Facts(path: @"C:\WindowsApps\x.exe")).Category);
    }
}
