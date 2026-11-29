using System.CommandLine;
using KGC.Cli.Commands;

namespace KGC.Cli;

/// <summary>Ponto de entrada testável da CLI. Códigos de saída: 0 sucesso, 1 entrada inválida, 2 uso incorreto.</summary>
public static class KgcCli
{
    public const int ExitOk = 0;
    public const int ExitInvalidInput = 1;
    public const int ExitUsage = 2;

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        var root = new RootCommand(
            "Kaguya Game Core — CLI da Fase 0 (Fundação). Somente leitura: nenhum comando desta versão altera o sistema.");
        root.Subcommands.Add(DoctorCommand.Create(stdout));
        root.Subcommands.Add(PlanCommand.Create(stdout, stderr));

        var parseResult = root.Parse(args);
        var configuration = new InvocationConfiguration { Output = stdout, Error = stderr };
        var exitCode = parseResult.Invoke(configuration);
        return parseResult.Errors.Count > 0 && exitCode != ExitOk ? ExitUsage : exitCode;
    }
}
