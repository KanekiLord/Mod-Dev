using System.CommandLine;
using System.Globalization;
using KGC.Application.Inventory;
using KGC.Application.Telemetry;
using KGC.Cli.Output;

namespace KGC.Cli.Commands;

/// <summary>'kgc inventory': inventário real de processos, somente leitura (Fase 1). Exige Windows.</summary>
internal static class InventoryCommand
{
    public static Command Create(TextWriter stdout, TextWriter stderr)
    {
        var json = new Option<bool>("--json") { Description = "Saída em JSON (contrato estável, schemaVersion 1)." };
        var interval = new Option<int>("--cpu-interval-ms")
        {
            Description = "Intervalo entre duas capturas para medir CPU por processo (0 desativa; 250 a 10000 ms).",
            DefaultValueFactory = _ => 1000,
        };
        interval.Validators.Add(r =>
        {
            if (r.GetValueOrDefault<int>() is not 0 and (< 250 or > 10_000))
            {
                r.AddError("--cpu-interval-ms deve ser 0 ou estar entre 250 e 10000.");
            }
        });
        var command = new Command("inventory", "Inventário somente leitura dos processos visíveis, com identidade verificada e classificação.") { json, interval };
        command.SetAction(parseResult =>
        {
            if (!OperatingSystem.IsWindows())
            {
                stderr.WriteLine("Indisponível: o inventário real exige Windows. Nesta plataforma use 'plan --dry-run --snapshot <fixture>'.");
                return KgcCli.ExitUnsupportedPlatform;
            }

            InventoryOutput output;
            try
            {
                var diagnostics = WindowsDiagnostics.Create();
                var ms = parseResult.GetValue(interval);
                var first = diagnostics.Assembler.Capture();
                if (ms == 0)
                {
                    output = InventoryOutput.From(first, WindowsDiagnostics.Source, diagnostics.Roots);
                }
                else
                {
                    Thread.Sleep(ms);
                    var second = diagnostics.Assembler.Capture();
                    output = InventoryOutput.From(second, WindowsDiagnostics.Source, diagnostics.Roots, ProcessCpuUsage.Compute(first, second), ms);
                }
            }
            catch (InventoryUnavailableException ex)
            {
                stderr.WriteLine($"Inventário indisponível: {ex.Message}");
                return KgcCli.ExitUnavailable;
            }

            if (parseResult.GetValue(json))
            {
                stdout.WriteLine(CliJson.Serialize(output));
            }
            else
            {
                WriteText(stdout, output);
            }

            return KgcCli.ExitOk;
        });
        return command;
    }

    private static void WriteText(TextWriter w, InventoryOutput o)
    {
        w.WriteLine($"INVENTÁRIO (somente leitura) — {o.Processes.Count} identificados, {o.Unidentified.Count} sem identidade, {o.ExitedDuringRead} encerrados durante a leitura");
        w.WriteLine($"Sessão atual: {o.CurrentSessionId} | processadores lógicos: {o.LogicalProcessors}");
        w.WriteLine($"Por categoria: {string.Join(", ", o.CountByCategory.Select(kv => $"{kv.Key}={kv.Value}"))}");
        w.WriteLine();
        w.WriteLine($"{"PID",7}  {"Categoria",-15} {"Prioridade",-12} {"Elev.",-5} {"1º pl.",-6} {"CPU %",7} {"WS MiB",8} Nome / caminho");
        foreach (var p in o.Processes)
        {
            var elevated = p.Elevated switch { true => "sim", false => "não", null => "?" };
            var cpu = p.CpuPercent is { } c ? c.ToString("0.0", CultureInfo.InvariantCulture) : "N/D";
            var ws = p.WorkingSetBytes is { } b ? (b / 1048576d).ToString("0", CultureInfo.InvariantCulture) : "N/D";
            w.WriteLine($"{p.Pid,7}  {p.Category,-15} {p.Priority ?? "?",-12} {elevated,-5} {(p.Foreground ? "sim" : string.Empty),-6} {cpu,7} {ws,8} {p.Name}  {p.Path ?? "(caminho inacessível)"}");
        }

        if (o.Unidentified.Count > 0)
        {
            w.WriteLine();
            w.WriteLine("Sem identidade verificada (nunca elegíveis a ações):");
            foreach (var u in o.Unidentified)
            {
                w.WriteLine($"{u.Pid,7}  {u.Name}: {u.Reason}");
            }
        }

        w.WriteLine();
        foreach (var note in o.Notes)
        {
            w.WriteLine($"Nota: {note}");
        }
    }
}
