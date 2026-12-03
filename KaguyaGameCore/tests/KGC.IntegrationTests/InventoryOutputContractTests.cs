using System.Text.Json;
using KGC.Application.Inventory;
using KGC.Application.Telemetry;
using KGC.Cli.Output;
using KGC.Domain.Actions;
using KGC.Domain.Processes;
using KGC.Domain.Telemetry;

namespace KGC.IntegrationTests;

/// <summary>
/// Contrato JSON de 'kgc inventory' sobre captura SINTÉTICA (o comando real exige Windows): caminhos abreviados, nenhum
/// nome de usuário, ausência de medida como nulo e qualidade explícita.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Category", "Privacy")]
public sealed class InventoryOutputContractTests
{
    private static readonly PathRoot[] Roots = [new("%USERPROFILE%", WindowsPath.Parse(@"C:\Users\PessoaSintetica"))];

    private static ProcessInventoryEntry Entry(int pid, string path) => new(
        new ProcessSnapshot(new ProcessIdentity(pid, new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc), WindowsPath.Parse(path), 1, ProcessOwnerKind.CurrentUser),
            Path.GetFileName(path.Replace('\\', '/')), ProcessAccess.QueryLimited, false, PriorityClass.Normal, new PowerThrottlingState(0, 0), ProcessCategory.UserApplication, 1),
        "teste", 8, pid == 10, new CpuTimes(1, 1), new MonotonicTimestamp(0, 1), new ProcessMemory(64UL << 20, 32UL << 20));

    private static ProcessInventoryCapture Capture() => new(
        new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero), 1, 8,
        [Entry(10, @"C:\Users\PessoaSintetica\Jogos\jogo.exe"), Entry(11, @"C:\Users\OutraPessoaSintetica\x\app.exe")],
        [new UnidentifiedProcess(4, "System", "acesso negado (abertura para consulta limitada)", 5)], 2, []);

    [Fact]
    public void Json_AbreviaCaminhos_NaoExpoeUsuarios_ETemCamposEstaveis()
    {
        var cpu = new Dictionary<int, MetricValue> { [10] = new(12.5, SampleQuality.Valid, null), [11] = MetricValue.Unavailable("processo iniciado entre as capturas") };
        var json = CliJson.Serialize(InventoryOutput.From(Capture(), "windows", Roots, cpu, 1000));

        Assert.DoesNotContain("PessoaSintetica", json, StringComparison.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.False(root.GetProperty("isSynthetic").GetBoolean());
        Assert.Equal(1000, root.GetProperty("cpuIntervalMs").GetInt32());
        Assert.Equal(2, root.GetProperty("exitedDuringRead").GetInt32());
        var processes = root.GetProperty("processes").EnumerateArray().ToList();
        var game = Assert.Single(processes, p => p.GetProperty("pid").GetInt32() == 10);
        Assert.Equal(@"%USERPROFILE%\Jogos\jogo.exe", game.GetProperty("path").GetString());
        Assert.Equal(12.5, game.GetProperty("cpuPercent").GetDouble());
        Assert.Equal(64L << 20, game.GetProperty("workingSetBytes").GetInt64());
        var other = Assert.Single(processes, p => p.GetProperty("pid").GetInt32() == 11);
        Assert.Equal(@"C:\Users\<usuário>\x\app.exe", other.GetProperty("path").GetString());
        Assert.Equal(JsonValueKind.Null, other.GetProperty("cpuPercent").ValueKind);
        Assert.Equal("Unavailable", other.GetProperty("cpuQuality").GetString());
        Assert.Equal("acesso negado (abertura para consulta limitada)", root.GetProperty("unidentified")[0].GetProperty("reason").GetString());
    }

    [Fact]
    public void SemMedidaDeCpu_CamposNulosENota()
    {
        var output = InventoryOutput.From(Capture(), "windows", Roots);

        Assert.Null(output.CpuIntervalMs);
        Assert.All(output.Processes, p => Assert.Null(p.CpuPercent));
        Assert.Contains(output.Notes, n => n.Contains("não medida", StringComparison.Ordinal));
    }
}
