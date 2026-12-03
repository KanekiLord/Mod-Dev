using System.CommandLine;
using KGC.ReviewPackager;

var root = new Option<DirectoryInfo>("--root") { Description = "Raiz do projeto (contém KaguyaGameCore.sln), caminho canônico." };
var phase = new Option<string>("--phase") { Description = "Fase com dois dígitos (ex.: 00).", Required = true };
var revision = new Option<string>("--revision") { Description = "Revisão com dois dígitos (ex.: 01).", Required = true };
var output = new Option<DirectoryInfo>("--output") { Description = "Diretório de destino do ZIP.", Required = true };
var evidence = new Option<DirectoryInfo?>("--evidence") { Description = "Diretório de evidências reais." };
var summary = new Option<FileInfo?>("--summary") { Description = "REVIEW_SUMMARY.md de origem (em docs/reviews/, versionado)." };
var baseCommit = new Option<string?>("--base-commit") { Description = "Commit base para changes/diff.patch." };
var allowDirty = new Option<bool>("--allow-dirty") { Description = "Permite árvore com alterações não commitadas (o pacote continua sendo o commit)." };
var allowFilesystem = new Option<bool>("--allow-filesystem-snapshot") { Description = "Permite gerar sem git (snapshot não verificável, marcado no manifesto)." };
var inspect = new Option<bool>("--inspect") { Description = "Somente consulta o estado de publicação da revisão no destino (nada é escrito)." };

var command = new RootCommand("Gera o pacote de revisão KGC_Fase_XX_Rev_YY.zip a partir do snapshot do commit (ferramenta de desenvolvimento).")
{
    root, phase, revision, output, evidence, summary, baseCommit, allowDirty, allowFilesystem, inspect,
};

command.SetAction(parseResult =>
{
    var packageName = $"KGC_Fase_{parseResult.GetRequiredValue(phase)}_Rev_{parseResult.GetRequiredValue(revision)}";
    var outputDir = parseResult.GetRequiredValue(output).FullName;
    if (parseResult.GetValue(inspect))
    {
        var state = Publication.Inspect(outputDir, packageName);
        Console.WriteLine($"{packageName}: {state.State} — {state.Detail}");
        foreach (var partial in state.ForeignPartials)
        {
            Console.WriteLine($"  parcial de outra execução: {partial}");
        }

        return state.State is PublicationState.Complete or PublicationState.Absent ? 0 : 2;
    }

    if (parseResult.GetValue(root) is not { } rootDir || parseResult.GetValue(summary) is not { } summaryFile)
    {
        Console.Error.WriteLine("ERRO: --root e --summary são obrigatórios para gerar o pacote.");
        return 1;
    }

    var options = new PackagerOptions
    {
        ProjectRoot = rootDir.FullName,
        Phase = parseResult.GetRequiredValue(phase),
        Revision = parseResult.GetRequiredValue(revision),
        OutputDirectory = outputDir,
        EvidenceDirectory = parseResult.GetValue(evidence)?.FullName,
        SummaryFile = summaryFile.FullName,
        BaseCommit = parseResult.GetValue(baseCommit),
        AllowDirty = parseResult.GetValue(allowDirty),
        RequireGitSnapshot = !parseResult.GetValue(allowFilesystem),
    };

    var result = ReviewPackageBuilder.Build(options);
    foreach (var warning in result.Warnings)
    {
        Console.WriteLine($"AVISO: {warning}");
    }

    if (!result.Success)
    {
        foreach (var error in result.Errors)
        {
            Console.Error.WriteLine($"ERRO: {error}");
        }

        Console.Error.WriteLine("Pacote NÃO gerado.");
        return 1;
    }

    Console.WriteLine($"Exclusões reportadas: {result.Exclusions.Count} (ver REVIEW_EXCLUSIONS.txt no pacote)");
    Console.WriteLine($"Arquivos no pacote: {result.FileCount}");
    Console.WriteLine($"ZIP verificado: {result.ZipPath}");
    Console.WriteLine($"SHA-256: {result.Sha256}");
    return 0;
});

return command.Parse(args).Invoke();
