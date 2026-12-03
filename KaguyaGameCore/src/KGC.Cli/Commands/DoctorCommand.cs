using System.CommandLine;
using System.Globalization;
using KGC.Cli.Output;

namespace KGC.Cli.Commands;

/// <summary>'kgc doctor': diagnóstico inofensivo do runtime. Não lê processos nem altera estado.</summary>
internal static class DoctorCommand
{
    public static Command Create(TextWriter stdout)
    {
        var json = new Option<bool>("--json") { Description = "Saída em JSON (contrato estável, schemaVersion 2)." };
        var command = new Command("doctor", "Diagnóstico somente leitura do runtime e das capacidades desta versão.") { json };
        command.SetAction(parseResult =>
        {
            var report = DoctorReport.Collect(DateTimeOffset.UtcNow);
            if (parseResult.GetValue(json))
            {
                stdout.WriteLine(CliJson.Serialize(report));
            }
            else
            {
                WriteText(stdout, report);
            }

            return KgcCli.ExitOk;
        });
        return command;
    }

    private static void WriteText(TextWriter w, DoctorReport r)
    {
        var inv = CultureInfo.InvariantCulture;
        w.WriteLine($"Kaguya Game Core {r.Version} — fase {r.Phase}");
        w.WriteLine($"Runtime:        {r.Runtime.Framework} ({r.Runtime.RuntimeIdentifier}, {r.Runtime.ProcessArchitecture})");
        w.WriteLine($"Sistema:        {r.Platform.OsDescription} [{r.Platform.Family}, {r.Platform.OsArchitecture}]");
        w.WriteLine(string.Create(inv, $"Processadores:  {r.Platform.LogicalProcessors} lógicos"));
        w.WriteLine(r.Platform.TotalAvailableMemoryBytes is { } mem
            ? string.Create(inv, $"Memória:        {mem / (1024.0 * 1024 * 1024):F1} GiB visíveis ao runtime")
            : "Memória:        N/D");
        w.WriteLine($"Modo:           {r.Safety.Mode}; adaptadores mutantes registrados: {r.Safety.MutatingAdaptersRegistered}");
        w.WriteLine($"Elevado:        {(r.Safety.Elevated switch { true => "sim", false => "não", null => "?" })} — {r.Safety.ElevationNote}");
        w.WriteLine("Capacidades:");
        foreach (var c in r.Capabilities)
        {
            w.WriteLine($"  - {c.Name,-30} {c.Status,-16} {c.Detail}");
        }

        w.WriteLine("Sondagens:");
        foreach (var p in r.Probes)
        {
            w.WriteLine($"  - {p.Name,-30} {p.Status,-16} {p.Detail}");
        }

        foreach (var note in r.Notes)
        {
            w.WriteLine($"Nota: {note}");
        }
    }
}
