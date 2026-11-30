using KGC.Domain.Processes;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Domain;

[Trait("Category", "Unit")]
public sealed class ProcessIdentityTests
{
    private static readonly WindowsPath Path1 = WindowsPath.Parse(@"C:\A\app.exe");

    [Fact]
    public void PidReutilizado_ComInstanteDeCriacaoDiferente_NaoEhAMesmaInstancia()
    {
        var original = new ProcessIdentity(1234, TestData.T0, Path1, 1, ProcessOwnerKind.CurrentUser);
        var reused = new ProcessIdentity(1234, TestData.T0.AddTicks(1), Path1, 1, ProcessOwnerKind.CurrentUser);

        Assert.False(original.IsSameInstanceAs(reused));
    }

    [Fact]
    public void MesmoPidECriacao_ComCaminhosDiferentes_NaoEhAMesmaInstancia()
    {
        var a = new ProcessIdentity(1234, TestData.T0, Path1, 1, ProcessOwnerKind.CurrentUser);
        var b = new ProcessIdentity(1234, TestData.T0, WindowsPath.Parse(@"C:\B\outro.exe"), 1, ProcessOwnerKind.CurrentUser);

        Assert.False(a.IsSameInstanceAs(b));
    }

    [Fact]
    public void MesmoPidECriacao_ComCaminhoInacessivelEmUmLado_EhAMesmaInstancia()
    {
        var a = new ProcessIdentity(1234, TestData.T0, Path1, 1, ProcessOwnerKind.CurrentUser);
        var b = new ProcessIdentity(1234, TestData.T0, null, 1, ProcessOwnerKind.CurrentUser);

        Assert.True(a.IsSameInstanceAs(b));
    }

    [Fact]
    public void InstanteDeCriacaoObrigatorio_EmUtc()
    {
        Assert.Throws<ArgumentException>(() => new ProcessIdentity(1, default, null, 1, ProcessOwnerKind.CurrentUser));
        Assert.Throws<ArgumentException>(() => new ProcessIdentity(1, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local), null, 1, ProcessOwnerKind.CurrentUser));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessIdentity(-1, TestData.T0, null, 1, ProcessOwnerKind.CurrentUser));
    }

    [Fact]
    public void VerificacaoEstrita_ExigeTodosOsAtributos()
    {
        var a = new ProcessIdentity(1234, TestData.T0, Path1, 1, ProcessOwnerKind.CurrentUser);

        Assert.Equal(IdentityVerification.Verified, a.VerifyForAuthorization(new ProcessIdentity(1234, TestData.T0, WindowsPath.Parse(@"c:\a\APP.exe"), 1, ProcessOwnerKind.CurrentUser)));
        Assert.Equal(IdentityVerification.MissingRequiredAttribute, a.VerifyForAuthorization(new ProcessIdentity(1234, TestData.T0, null, 1, ProcessOwnerKind.CurrentUser)));
        Assert.Equal(IdentityVerification.MissingRequiredAttribute, a.VerifyForAuthorization(new ProcessIdentity(1234, TestData.T0, Path1, 1, ProcessOwnerKind.Unknown)));
        Assert.Equal(IdentityVerification.DifferentInstance, a.VerifyForAuthorization(new ProcessIdentity(1234, TestData.T0.AddTicks(1), Path1, 1, ProcessOwnerKind.CurrentUser)));
        Assert.Equal(IdentityVerification.ContextMismatch, a.VerifyForAuthorization(new ProcessIdentity(1234, TestData.T0, Path1, 2, ProcessOwnerKind.CurrentUser)));
        Assert.Equal(IdentityVerification.ContextMismatch, a.VerifyForAuthorization(new ProcessIdentity(1234, TestData.T0, Path1, 1, ProcessOwnerKind.OtherUser)));
    }

    [Fact]
    public void CorrelacaoToleraCaminhoAusente_MasAutorizacaoNao()
    {
        var a = new ProcessIdentity(1234, TestData.T0, Path1, 1, ProcessOwnerKind.CurrentUser);
        var semCaminho = new ProcessIdentity(1234, TestData.T0, null, 1, ProcessOwnerKind.CurrentUser);

        Assert.True(a.IsSameInstanceAs(semCaminho));
        Assert.NotEqual(IdentityVerification.Verified, a.VerifyForAuthorization(semCaminho));
    }
}
