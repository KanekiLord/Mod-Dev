using System.CommandLine;
using System.Globalization;
using KGC.Cli.Output;
using KGC.Infrastructure.Time;
using KGC.Platform.Windows;

namespace KGC.Cli.Commands;

/// <summary>'kgc sensors': sensores de CPU, RAM e disco, somente leitura (Fase 1, §12). Exige Windows.</summary>
internal static class SensorsCommand
{
    public static Command Create(TextWriter stdout, TextWriter stderr)
    {
        var json = new Option<bool>("--json") { Description = "Saída em JSON (contrato estável, schemaVersion 1)." };
        var interval = new Option<int>("--interval-ms")
        {
            Description = "Intervalo entre a coleta-base e a amostra (250 a 10000 ms). Taxas exigem duas coletas.",
            DefaultValueFactory = _ => 1000,
        };
        interval.Validators.Add(r =>
        {
            if (r.GetValueOrDefault<int>() is < 250 or > 10_000)
            {
                r.AddError("--interval-ms deve estar entre 250 e 10000.");
            }
        });

        var command = new Command("sensors", "Amostra somente leitura de CPU (total e por núcleo), memória e discos físicos.") { json, interval };
        command.SetAction(async (parseResult, cancellationToken) =>
        {
            if (!OperatingSystem.IsWindows())
            {
                await stderr.WriteLineAsync("Indisponível: os sensores reais exigem Windows (GetSystemTimes, GlobalMemoryStatusEx, PDH).").ConfigureAwait(false);
                return KgcCli.ExitUnsupportedPlatform;
            }

            using var provider = new WindowsSystemTelemetryProvider(new SystemClock());
            var capabilities = await provider.ProbeAsync(cancellationToken).ConfigureAwait(false);
            await Task.Delay(parseResult.GetValue(interval), cancellationToken).ConfigureAwait(false);
            var samples = await provider.SampleAsync(cancellationToken).ConfigureAwait(false);
            var output = SensorsOutput.From(provider.Name, parseResult.GetValue(interval), capabilities, samples);

            if (parseResult.GetValue(json))
            {
                await stdout.WriteLineAsync(CliJson.Serialize(output)).ConfigureAwait(false);
            }
            else
            {
                await WriteTextAsync(stdout, output).ConfigureAwait(false);
            }

            return KgcCli.ExitOk;
        });
        return command;
    }

    private static async Task WriteTextAsync(TextWriter w, SensorsOutput o)
    {
        await w.WriteLineAsync($"SENSORES (somente leitura) — fonte {o.Source}, intervalo {o.IntervalMs} ms").ConfigureAwait(false);
        foreach (var c in o.Capabilities.Where(c => !c.Supported))
        {
            await w.WriteLineAsync($"Indisponível: {c.Metric} — {c.Reason}").ConfigureAwait(false);
        }

        foreach (var s in o.Samples)
        {
            var value = s.Value is { } v ? v.ToString("0.##", CultureInfo.InvariantCulture) : "—";
            await w.WriteLineAsync($"  {s.Metric,-36} {value,16} {s.Unit,-15} {s.Quality,-11} {s.Note}").ConfigureAwait(false);
        }
    }
}
