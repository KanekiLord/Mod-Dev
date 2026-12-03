using KGC.Application.Inventory;
using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Inventory;

[Trait("Category", "Unit")]
public sealed class ProcessInventoryAssemblerTests
{
    private static ProcessInventoryCapture Capture(FakeNativeReader reader) =>
        new ProcessInventoryAssembler(
            reader,
            new ProcessClassifier(new ClassificationEnvironment(WindowsPath.Parse(@"C:\Windows"), [], TestData.UserSession, reader.CurrentProcessId)),
            new FakeClock()).Capture();

    [Fact]
    public void ProcessoLegivel_IdentidadeCompleta_AcessoSomenteConsulta_EHandleFechado()
    {
        var reader = new FakeNativeReader { Foreground = 100 };
        reader.Add(new FakeNativeProcess { Pid = 100, ParentPid = 50, EnumeratedName = "app.exe", Priority = PriorityClass.AboveNormal, Throttling = new(4, 4) });

        var capture = Capture(reader);

        var entry = Assert.Single(capture.Entries);
        var s = entry.Snapshot;
        Assert.Equal(100, s.Identity.Pid);
        Assert.Equal(TestData.T0, s.Identity.CreationTimeUtc);
        Assert.Equal(DateTimeKind.Utc, s.Identity.CreationTimeUtc.Kind);
        Assert.Equal(@"C:\KGC-Fixture\App\app.exe", s.Identity.ExecutablePath!.Value);
        Assert.Equal(ProcessOwnerKind.CurrentUser, s.Identity.Owner);
        Assert.Equal(ProcessAccess.QueryLimited, s.Access); // nunca direitos de alteração na Fase 1
        Assert.Equal(PriorityClass.AboveNormal, s.Priority);
        Assert.Equal(new PowerThrottlingState(4, 4), s.PowerThrottling);
        Assert.Equal(ProcessCategory.UserApplication, s.VerifiedCategory);
        Assert.Equal(50, s.ParentPid);
        Assert.True(entry.IsForeground);
        Assert.Equal(1, reader.TotalOpens);
        Assert.Equal(0, reader.OpenHandles);
    }

    [Fact]
    public void ProcessoEncerradoEntreEnumeracaoEAbertura_Ignorado_ENaoViraErro()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess { Pid = 100, OpenError = Win32Errors.InvalidParameter });
        reader.Add(new FakeNativeProcess { Pid = 101 });

        var capture = Capture(reader);

        Assert.Equal(1, capture.ExitedDuringRead);
        Assert.Single(capture.Entries);
        Assert.Empty(capture.Unidentified);
    }

    [Fact]
    public void AcessoNegado_ListadoComoNaoIdentificado_SomenteLeitura()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess { Pid = 4, EnumeratedName = "System", OpenError = Win32Errors.AccessDenied });

        var unidentified = Assert.Single(Capture(reader).Unidentified);

        Assert.Equal(4, unidentified.Pid);
        Assert.Equal(Win32Errors.AccessDenied, unidentified.ErrorCode);
        Assert.Contains("acesso negado", unidentified.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("criacao")]
    [InlineData("sessao")]
    public void SemInstanteDeCriacaoOuSessao_IdentidadeNaoEstabelecida(string falha)
    {
        var reader = new FakeNativeReader();
        reader.Add(falha == "criacao"
            ? new FakeNativeProcess { Pid = 100, CreationError = Win32Errors.AccessDenied }
            : new FakeNativeProcess { Pid = 100, SessionError = Win32Errors.AccessDenied });

        var capture = Capture(reader);

        Assert.Empty(capture.Entries);
        Assert.Single(capture.Unidentified);
        Assert.Equal(0, reader.OpenHandles);
    }

    [Fact]
    public void AtributosOpcionaisIlegiveis_ViramDesconhecidos_NuncaValoresInventados()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess
        {
            Pid = 100,
            Path = null,
            OwnerError = Win32Errors.AccessDenied,
            ElevationError = Win32Errors.AccessDenied,
            PriorityError = Win32Errors.AccessDenied,
            ThrottlingError = Win32Errors.AccessDenied,
        });

        var s = Assert.Single(Capture(reader).Entries).Snapshot;

        Assert.Null(s.Identity.ExecutablePath);
        Assert.Equal(ProcessOwnerKind.Unknown, s.Identity.Owner);
        Assert.Null(s.IsElevated);
        Assert.Null(s.Priority);
        Assert.Null(s.PowerThrottling);
        Assert.Equal(ProcessCategory.Unverified, s.VerifiedCategory);
    }

    [Fact]
    public void EnumeracaoDefasada_NomeVemDoCaminhoLidoPeloHandle_ComNota()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess { Pid = 100, EnumeratedName = "antigo.exe", Path = @"C:\KGC-Fixture\Novo\novo.exe" });

        var capture = Capture(reader);

        Assert.Equal("novo.exe", capture.Entries[0].Snapshot.ImageName);
        Assert.Contains(capture.Notes, n => n.Contains("enumeração defasada", StringComparison.Ordinal));
    }

    [Fact]
    public void PseudoProcessoOcioso_NaoEhAberto()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess { Pid = 0, EnumeratedName = "[System Process]" });

        var capture = Capture(reader);

        Assert.Equal(0, reader.TotalOpens);
        Assert.Single(capture.Unidentified);
    }

    [Fact]
    public void FalhaNaEnumeracao_InventarioIndisponivel()
    {
        var reader = new FakeNativeReader { EnumerationError = Win32Errors.AccessDenied };

        Assert.Throws<InventoryUnavailableException>(() => Capture(reader));
    }

    [Fact]
    public async Task PortaDeInventarioNativo_ProduzInstantaneoNaoSintetico()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess { Pid = 100 });
        var assembler = new ProcessInventoryAssembler(reader, new ProcessClassifier(new ClassificationEnvironment(WindowsPath.Parse(@"C:\Windows"), [], 1, 9999)), new FakeClock());

        var snapshot = await new NativeProcessInventory(assembler, "windows").CaptureAsync(TestContext.Current.CancellationToken);

        Assert.False(snapshot.IsSynthetic);
        Assert.Equal("windows", snapshot.Source);
        Assert.Single(snapshot.Processes);
    }

    [Fact]
    public void Memoria_LidaPeloMesmoHandle_EFalhaViraNulo()
    {
        var reader = new FakeNativeReader();
        reader.Add(new FakeNativeProcess { Pid = 100, Memory = new(300UL << 20, 120UL << 20) });
        reader.Add(new FakeNativeProcess { Pid = 101, MemoryError = Win32Errors.AccessDenied });

        var capture = Capture(reader);

        Assert.Equal(new ProcessMemory(300UL << 20, 120UL << 20), Assert.Single(capture.Entries, e => e.Snapshot.Identity.Pid == 100).Memory);
        var denied = Assert.Single(capture.Entries, e => e.Snapshot.Identity.Pid == 101);
        Assert.Null(denied.Memory);
        Assert.Equal(ProcessCategory.UserApplication, denied.Snapshot.VerifiedCategory); // atributo opcional não afeta a identidade
        Assert.Equal(0, reader.OpenHandles);
    }
}
