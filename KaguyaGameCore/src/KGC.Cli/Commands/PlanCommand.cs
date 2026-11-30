using System.CommandLine;
using KGC.Application.Detection;
using KGC.Application.Planning;
using KGC.Cli.Output;
using KGC.Domain.Safety;
using KGC.Infrastructure.Fixtures;
using KGC.Infrastructure.Profiles;
using KGC.Infrastructure.Time;

namespace KGC.Cli.Commands;

/// <summary>
/// 'kgc plan --dry-run --snapshot &lt;fixture&gt; --profile &lt;perfil&gt;'. Na Fase 0 o único inventário
/// disponível é a fixture sintética; o inventário real é escopo da Fase 1. Nenhum adaptador mutante
/// é construído neste comando.
/// </summary>
internal static class PlanCommand
{
    public static Command Create(TextWriter stdout, TextWriter stderr)
    {
        var dryRun = new Option<bool>("--dry-run") { Description = "Obrigatório: apenas planeja, nunca executa." };
        var snapshot = new Option<FileInfo>("--snapshot") { Description = "Instantâneo sintético de processos (JSON, schemaVersion 1).", Required = true };
        var profile = new Option<FileInfo>("--profile") { Description = "Perfil de jogo (JSON, schemaVersion 1).", Required = true };
        var json = new Option<bool>("--json") { Description = "Saída em JSON (contrato estável, schemaVersion 2)." };

        var command = new Command("plan", "Planeja ações para um perfil sem executá-las (dry-run).") { dryRun, snapshot, profile, json };
        command.SetAction(async (parseResult, cancellationToken) =>
        {
            if (!parseResult.GetValue(dryRun))
            {
                await stderr.WriteLineAsync("Erro: a Fase 0 só permite planejamento com --dry-run. Nenhuma ação real está disponível.").ConfigureAwait(false);
                return KgcCli.ExitUsage;
            }

            var profileResult = GameProfileJsonReader.Load(parseResult.GetRequiredValue(profile).FullName);
            if (!profileResult.IsSuccess)
            {
                await WriteErrorsAsync(stderr, "perfil", profileResult.Errors).ConfigureAwait(false);
                return KgcCli.ExitInvalidInput;
            }

            var inventoryResult = FixtureProcessInventory.Load(parseResult.GetRequiredValue(snapshot).FullName);
            if (!inventoryResult.IsSuccess)
            {
                await WriteErrorsAsync(stderr, "instantâneo", inventoryResult.Errors).ConfigureAwait(false);
                return KgcCli.ExitInvalidInput;
            }

            var planner = new DryRunActionPlanner(new ManualPathGameDetector(), new DefaultSafetyPolicy(), new SystemClock());
            var useCase = new PlanDryRunUseCase(inventoryResult.Value!, planner);
            var plan = await useCase.ExecuteAsync(profileResult.Value!, kgcProcesses: [], userVetoes: [], cancellationToken).ConfigureAwait(false);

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
