using System.CommandLine;
using KGC.Application.Detection;
using KGC.Application.Inventory;
using KGC.Application.Planning;
using KGC.Application.Ports;
using KGC.Cli.Output;
using KGC.Domain.Processes;
using KGC.Domain.Safety;
using KGC.Infrastructure.Fixtures;
using KGC.Infrastructure.Profiles;
using KGC.Infrastructure.Time;

namespace KGC.Cli.Commands;

/// <summary>
/// 'kgc plan --dry-run --profile &lt;perfil&gt; (--snapshot &lt;fixture&gt; | --live)'. A fixture é sintética; '--live'
/// usa o inventário real somente leitura da Fase 1 (Windows). Nenhum adaptador mutante é construído neste comando.
/// </summary>
internal static class PlanCommand
{
    public static Command Create(TextWriter stdout, TextWriter stderr)
    {
        var dryRun = new Option<bool>("--dry-run") { Description = "Obrigatório: apenas planeja, nunca executa." };
        var snapshot = new Option<FileInfo>("--snapshot") { Description = "Instantâneo sintético de processos (JSON, schemaVersion 1)." };
        var live = new Option<bool>("--live") { Description = "Usa o inventário real somente leitura (exige Windows)." };
        var profile = new Option<FileInfo>("--profile") { Description = "Perfil de jogo (JSON, schemaVersion 1).", Required = true };
        var json = new Option<bool>("--json") { Description = "Saída em JSON (contrato estável, schemaVersion 2)." };

        var command = new Command("plan", "Planeja ações para um perfil sem executá-las (dry-run).") { dryRun, snapshot, live, profile, json };
        command.Validators.Add(r =>
        {
            if ((r.GetValue(snapshot) is null) == !r.GetValue(live))
            {
                r.AddError("Informe exatamente uma origem: --snapshot <fixture> ou --live.");
            }
        });
        command.SetAction(async (parseResult, cancellationToken) =>
        {
            if (!parseResult.GetValue(dryRun))
            {
                await stderr.WriteLineAsync("Erro: esta versão só permite planejamento com --dry-run. Nenhuma ação real está disponível.").ConfigureAwait(false);
                return KgcCli.ExitUsage;
            }

            var profileResult = GameProfileJsonReader.Load(parseResult.GetRequiredValue(profile).FullName);
            if (!profileResult.IsSuccess)
            {
                await WriteErrorsAsync(stderr, "perfil", profileResult.Errors).ConfigureAwait(false);
                return KgcCli.ExitInvalidInput;
            }

            IProcessInventory inventory;
            IReadOnlyList<ProcessIdentity> kgcProcesses = [];
            if (parseResult.GetValue(live))
            {
                if (!OperatingSystem.IsWindows())
                {
                    await stderr.WriteLineAsync("Indisponível: --live exige Windows. Nesta plataforma use --snapshot <fixture>.").ConfigureAwait(false);
                    return KgcCli.ExitUnsupportedPlatform;
                }

                try
                {
                    var diagnostics = WindowsDiagnostics.Create();
                    inventory = new NativeProcessInventory(diagnostics.Assembler, WindowsDiagnostics.Source);
                    kgcProcesses = diagnostics.OwnIdentity() is { } own ? [own] : [];
                }
                catch (InventoryUnavailableException ex)
                {
                    await stderr.WriteLineAsync($"Inventário indisponível: {ex.Message}").ConfigureAwait(false);
                    return KgcCli.ExitUnavailable;
                }
            }
            else
            {
                var inventoryResult = FixtureProcessInventory.Load(parseResult.GetValue(snapshot)!.FullName);
                if (!inventoryResult.IsSuccess)
                {
                    await WriteErrorsAsync(stderr, "instantâneo", inventoryResult.Errors).ConfigureAwait(false);
                    return KgcCli.ExitInvalidInput;
                }

                inventory = inventoryResult.Value!;
            }

            var planner = new DryRunActionPlanner(new ManualPathGameDetector(), new DefaultSafetyPolicy(), new SystemClock());
            var useCase = new PlanDryRunUseCase(inventory, planner);
            ActionPlan plan;
            try
            {
                plan = await useCase.ExecuteAsync(profileResult.Value!, kgcProcesses, userVetoes: [], cancellationToken).ConfigureAwait(false);
            }
            catch (InventoryUnavailableException ex)
            {
                await stderr.WriteLineAsync($"Inventário indisponível: {ex.Message}").ConfigureAwait(false);
                return KgcCli.ExitUnavailable;
            }

            var output = PlanOutput.From(plan);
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

    private static async Task WriteErrorsAsync(TextWriter stderr, string what, IReadOnlyList<string> errors)
    {
        await stderr.WriteLineAsync($"Erro: {what} inválido.").ConfigureAwait(false);
        foreach (var error in errors)
        {
            await stderr.WriteLineAsync($"  - {error}").ConfigureAwait(false);
        }
    }

    private static async Task WriteTextAsync(TextWriter w, PlanOutput o)
    {
        await w.WriteLineAsync($"PLANO (DRY-RUN) {o.PlanId}").ConfigureAwait(false);
        await w.WriteLineAsync($"Perfil: {o.ProfileId} | Modo: {o.Mode} | Jogo: {o.GameDetection}{(o.GamePid is { } pid ? $" (PID {pid})" : string.Empty)}").ConfigureAwait(false);
        if (!o.SessionConfirmed)
        {
            await w.WriteLineAsync("SEM SESSÃO DE JOGO CONFIRMADA: somente diagnóstico e sugestões informativas.").ConfigureAwait(false);
        }

        if (o.InputIsSynthetic)
        {
            await w.WriteLineAsync("ATENÇÃO: entrada sintética. Este plano não comprova comportamento real do Windows.").ConfigureAwait(false);
        }

        await w.WriteLineAsync().ConfigureAwait(false);
        if (o.Actions.Count == 0)
        {
            await w.WriteLineAsync("Nenhuma proposta.").ConfigureAwait(false);
        }

        var index = 1;
        foreach (var a in o.Actions)
        {
            await w.WriteLineAsync($"{index++}. [{a.Disposition}] {a.Kind} → {a.Target}").ConfigureAwait(false);
            await w.WriteLineAsync($"   de: {a.ObservedState}  para: {a.DesiredState}").ConfigureAwait(false);
            await w.WriteLineAsync($"   motivo: {a.Explanation}{(a.DenialReason is null ? string.Empty : $" ({a.DenialReason})")}").ConfigureAwait(false);
            await w.WriteLineAsync($"   risco: {a.Risk} | consentimento: {(a.RequiresConsent ? "sim" : "não")} | rollback: {a.Rollback}").ConfigureAwait(false);
        }

        await w.WriteLineAsync().ConfigureAwait(false);
        foreach (var note in o.Notes)
        {
            await w.WriteLineAsync($"Nota: {note}").ConfigureAwait(false);
        }

        var s = o.Summary;
        await w.WriteLineAsync($"Resumo: {s.Total} propostas | elegíveis após consentimento: {s.EligibleAfterConsent} | bloqueadas: {s.BlockedByPolicy} | descartadas: {s.SkippedByPlanner} | sem mudança: {s.NoChangeNeeded} | informativas: {s.InformationalOnly} | executadas: {s.ActionsExecuted}").ConfigureAwait(false);
    }
}
