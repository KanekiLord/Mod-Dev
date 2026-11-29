using KGC.Domain.Processes;

namespace KGC.UnitTests.Domain;

[Trait("Category", "Unit")]
public sealed class WindowsPathTests
{
    [Theory]
    [InlineData(@"c:\jogos\Jogo.exe", @"C:\jogos\Jogo.exe")]
    [InlineData("C:/Jogos//Jogo.exe", @"C:\Jogos\Jogo.exe")]
    [InlineData(@"  C:\Jogos\Jogo.exe  ", @"C:\Jogos\Jogo.exe")]
    [InlineData(@"\\servidor\share\app.exe", @"\\servidor\share\app.exe")]
    public void Normaliza(string raw, string expected) => Assert.Equal(expected, WindowsPath.Parse(raw).Value);

    [Theory]
    [InlineData("")]
    [InlineData("jogo.exe")]
    [InlineData(@"Jogos\jogo.exe")]
    [InlineData(@"C:\Jogos\..\Windows\System32\lsass.exe")]
    [InlineData(@"C:\Jogos\.\jogo.exe")]
    [InlineData(@"\\?\C:\Jogos\jogo.exe")]
    [InlineData(@"\\.\PhysicalDrive0")]
    [InlineData(@"C:\Jogos\jogo.exe:stream")]
    [InlineData(@"C:\Jogos \jogo.exe")]
    [InlineData(@"C:\Jogos.\jogo.exe")]
    [InlineData(@"C:\Jogos\jogo*.exe")]
    [InlineData(@"\\servidor\share")]
    public void RejeitaCaminhosRelativosOuPerigosos(string raw) => Assert.False(WindowsPath.TryParse(raw, out _, out _));

    [Fact]
    public void ComparacaoNaoDiferenciaMaiusculas()
    {
        Assert.Equal(WindowsPath.Parse(@"C:\JOGOS\JOGO.EXE"), WindowsPath.Parse(@"c:\jogos\jogo.exe"));
        Assert.Equal("JOGO.EXE", WindowsPath.Parse(@"C:\JOGOS\JOGO.EXE").FileName);
    }

    [Theory]
    [InlineData(@"C:\Windows\System32\LSASS.EXE", "lsass")]
    [InlineData(" Lsass ", "lsass")]
    [InlineData("Memory Compression", "memory compression")]
    [InlineData("", "")]
    public void NormalizaNomesDeImagem(string raw, string expected) => Assert.Equal(expected, ProcessNames.Normalize(raw));
}
