using System.Text;
using KGC.Domain.Processes;
using KGC.Infrastructure.Fixtures;
using KGC.UnitTests.Support;

namespace KGC.UnitTests.Infrastructure;

[Trait("Category", "Unit")]
public sealed class FixtureProcessInventoryTests
{
    [Fact]
    public async Task FixturePrincipal_CarregaComoSintetica()
    {
        var result = FixtureProcessInventory.Load(TestData.FixturePath("snapshot-sessao-minecraft.json"));
        Assert.True(result.IsSuccess, string.Join("; ", result.Errors));

        var snapshot = await result.Value!.CaptureAsync(TestContext.Current.CancellationToken);

        Assert.True(snapshot.IsSynthetic);
        Assert.Equal("fixture", snapshot.Source);
        Assert.Equal(18, snapshot.Processes.Count);
        var system = snapshot.Processes.Single(p => p.Identity.Pid == 4);
        Assert.Null(system.Identity.ExecutablePath);
        Assert.Null(system.Priority);
        Assert.Equal(ProcessCategory.CriticalSystem, system.VerifiedCategory);
    }

    private static string Doc(string processes, bool synthetic = true) => $$"""
        { "schemaVersion": 1, "synthetic": {{(synthetic ? "true" : "false")}}, "description": "t",
          "capturedAtUtc": "2026-01-01T00:00:00Z", "currentSessionId": 1, "processes": [ {{processes}} ] }
        """;

    private const string P1 = """{ "pid": 10, "creationTimeUtc": "2026-01-01T00:00:00Z", "imageName": "a.exe", "executablePath": "C:\\A\\a.exe", "sessionId": 1, "owner": "CurrentUser", "access": "QueryAndSet" }""";

    [Fact]
    public void FixtureQueNaoSeDeclaraSintetica_EhRejeitada() =>
        Assert.False(FixtureProcessInventory.Parse(Encoding.UTF8.GetBytes(Doc(P1, synthetic: false))).IsSuccess);

    [Fact]
    public void PidDuplicado_EhRejeitado() =>
        Assert.False(FixtureProcessInventory.Parse(Encoding.UTF8.GetBytes(Doc(P1 + "," + P1))).IsSuccess);

    [Fact]
    public void CaminhoRelativo_EhRejeitado() =>
        Assert.False(FixtureProcessInventory.Parse(Encoding.UTF8.GetBytes(Doc(P1.Replace("C:\\\\A\\\\a.exe", "..\\\\a.exe", StringComparison.Ordinal)))).IsSuccess);

    [Fact]
    public void SemInstanteDeCriacao_EhRejeitado() =>
        Assert.False(FixtureProcessInventory.Parse(Encoding.UTF8.GetBytes(Doc(P1.Replace("\"creationTimeUtc\": \"2026-01-01T00:00:00Z\", ", string.Empty, StringComparison.Ordinal)))).IsSuccess);

    [Fact]
    public void PropriedadeDesconhecida_EhRejeitada() =>
        Assert.False(FixtureProcessInventory.Parse(Encoding.UTF8.GetBytes(Doc(P1.Replace("\"pid\": 10,", "\"pid\": 10, \"commandLine\": \"--accessToken x\",", StringComparison.Ordinal)))).IsSuccess);
}
