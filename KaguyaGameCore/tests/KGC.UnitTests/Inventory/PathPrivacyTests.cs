using KGC.Application.Inventory;
using KGC.Domain.Processes;

namespace KGC.UnitTests.Inventory;

[Trait("Category", "Unit")]
[Trait("Category", "Privacy")]
public sealed class PathPrivacyTests
{
    private static readonly PathRoot[] Roots =
    [
        new("%WINDIR%", WindowsPath.Parse(@"C:\Windows")),
        new("%PROGRAMFILES%", WindowsPath.Parse(@"C:\Program Files")),
        new("%USERPROFILE%", WindowsPath.Parse(@"C:\Users\PessoaFicticia")),
        new("%LOCALAPPDATA%", WindowsPath.Parse(@"C:\Users\PessoaFicticia\AppData\Local")),
    ];

    [Theory]
    [InlineData(@"C:\Windows\System32\svchost.exe", @"%WINDIR%\System32\svchost.exe")]
    [InlineData(@"C:\Program Files\Jogo\jogo.exe", @"%PROGRAMFILES%\Jogo\jogo.exe")]
    [InlineData(@"C:\Users\PessoaFicticia\Jogos\a.exe", @"%USERPROFILE%\Jogos\a.exe")]
    [InlineData(@"C:\Users\PessoaFicticia\AppData\Local\App\b.exe", @"%LOCALAPPDATA%\App\b.exe")]
    [InlineData(@"C:\Users\OutraPessoa\Desktop\c.exe", @"C:\Users\<usuário>\Desktop\c.exe")]
    [InlineData(@"D:\Users\Alguem\d.exe", @"D:\Users\<usuário>\d.exe")]
    [InlineData(@"D:\Jogos\e.exe", @"D:\Jogos\e.exe")]
    [InlineData(@"C:\WindowsApps\f.exe", @"C:\WindowsApps\f.exe")]
    public void AbreviaRaizesConhecidasEMascaraPerfis(string raw, string expected)
    {
        Assert.Equal(expected, PathPrivacy.Abbreviate(WindowsPath.Parse(raw), Roots));
    }

    [Fact]
    public void NomeDoUsuario_NuncaApareceNoResultado()
    {
        foreach (var raw in new[] { @"C:\Users\PessoaFicticia\x.exe", @"C:\USERS\pessoaficticia\AppData\Local\y.exe", @"C:\Users\OutraPessoa\z.exe" })
        {
            var shown = PathPrivacy.Abbreviate(WindowsPath.Parse(raw), Roots)!;
            Assert.DoesNotContain("pessoaficticia", shown, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("outrapessoa", shown, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void CaminhoNulo_PermaneceNulo() => Assert.Null(PathPrivacy.Abbreviate(null, Roots));
}
