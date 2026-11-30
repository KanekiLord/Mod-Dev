using System.Text;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;
using KGC.Infrastructure.Profiles;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Infrastructure;

[Trait("Category", "Unit")]
public sealed class GameProfileJsonReaderTests
{
    private const string Valid = """
        {
          "schemaVersion": 1,
          "id": "minecraft-jurassicouto",
          "displayName": "Minecraft — JurassiCouto",
          "mode": "Gamer",
          "autoActivate": false,
          "gameExecutablePath": "C:\\KGC-Fixture\\Minecraft\\javaw.exe",
          "gamePriority": "AboveNormal",
          "powerPlanGuid": null,
          "allowedBackgroundActions": [],
          "protectedApps": ["Discord", "OBS"],
          "adaptiveActionsEnabled": false
        }
        """;

    private static KGC.Infrastructure.Json.LoadResult<GameProfile> Parse(string json) => GameProfileJsonReader.Parse(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void PerfilDoPlanoMestre_ComCaminho_EhAceito_ComAntiCheatDesconhecidoPorPadrao()
    {
        var result = Parse(Valid);

        Assert.True(result.IsSuccess, string.Join("; ", result.Errors));
        Assert.Equal(ProfileMode.Gamer, result.Value!.Mode);
        Assert.Equal(AntiCheatStatus.Unknown, result.Value.AntiCheat);
        Assert.Equal(PriorityClass.AboveNormal, result.Value.GamePriority);
    }

    [Fact]
    public void FixtureDePerfil_EhAceita()
    {
        var result = GameProfileJsonReader.Load(TestData.FixturePath("profile-minecraft-gamer.json"));

        Assert.True(result.IsSuccess, string.Join("; ", result.Errors));
        Assert.Equal(4, result.Value!.AllowedBackgroundActions.Count);
    }

    [Fact]
    public void FixtureInvalida_HighELsass_EhRejeitadaComTodosOsMotivos()
    {
        var result = GameProfileJsonReader.Load(TestData.FixturePath("profile-invalido-high.json"));

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, e => e.Contains("gamePriority", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("protegido", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("\"gamePriority\": \"AboveNormal\"", "\"gamePriority\": \"RealTime\"")]
    [InlineData("\"gamePriority\": \"AboveNormal\"", "\"gamePriority\": \"High\"")]
    [InlineData("\"gamePriority\": \"AboveNormal\"", "\"gamePriority\": 32768")]
    [InlineData("\"schemaVersion\": 1", "\"schemaVersion\": 2")]
    [InlineData("\"id\": \"minecraft-jurassicouto\"", "\"id\": \"../../etc\"")]
    [InlineData("\"mode\": \"Gamer\"", "\"mode\": \"Deus\"")]
    [InlineData("\"powerPlanGuid\": null", "\"powerPlanGuid\": \"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("\"gameExecutablePath\": \"C:\\\\KGC-Fixture\\\\Minecraft\\\\javaw.exe\"", "\"gameExecutablePath\": \"javaw.exe\"")]
    [InlineData("\"gameExecutablePath\": \"C:\\\\KGC-Fixture\\\\Minecraft\\\\javaw.exe\"", "\"gameExecutablePath\": \"C:\\\\Windows\\\\System32\\\\svchost.exe\"")]
    public void ConfiguracoesPerigosasOuInvalidas_SaoRejeitadas(string original, string replacement)
    {
        Assert.Contains(original, Valid, StringComparison.Ordinal);

        Assert.False(Parse(Valid.Replace(original, replacement, StringComparison.Ordinal)).IsSuccess);
    }

    [Theory]
    [InlineData("\"preLaunchScript\": \"C:\\\\x.ps1\",")]
    [InlineData("\"runAsAdmin\": true,")]
    [InlineData("\"allowAppClose\": false,")] // KGC-006: fechamento não é ação do executor
    [InlineData("\"allowAppClose\": true,")]
    [InlineData("// comentário\n")]
    public void CamposDesconhecidosEComentarios_SaoRejeitados(string injection)
    {
        var json = Valid.Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1, " + injection, StringComparison.Ordinal);

        Assert.False(Parse(json).IsSuccess);
    }

    [Fact]
    public void CampoObrigatorioAusente_EhRejeitado() =>
        Assert.False(Parse(Valid.Replace("\"autoActivate\": false,", string.Empty, StringComparison.Ordinal)).IsSuccess);

    [Fact]
    public void AutorizacaoDeSegundoPlanoParaProcessoProtegido_EhRejeitada()
    {
        var json = Valid.Replace(
            "\"allowedBackgroundActions\": []",
            "\"allowedBackgroundActions\": [{ \"executablePath\": \"C:\\\\Windows\\\\System32\\\\audiodg.exe\", \"action\": \"EcoQoS\" }]",
            StringComparison.Ordinal);

        var result = Parse(json);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void ArquivoMaiorQueOLimite_EhRejeitadoSemLer()
    {
        var path = Path.Combine(Path.GetTempPath(), $"kgc-perfil-grande-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, new string(' ', (int)GameProfileJsonReader.MaxFileBytes + 1));

            var result = GameProfileJsonReader.Load(path);

            Assert.False(result.IsSuccess);
            Assert.Contains(result.Errors, e => e.Contains("limite", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
