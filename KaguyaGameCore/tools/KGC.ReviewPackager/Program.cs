using System.CommandLine;
using KGC.ReviewPackager;

var root = new Option<DirectoryInfo>("--root") { Description = "Raiz do projeto (contém KaguyaGameCore.sln).", Required = true };
var phase = new Option<string>("--phase") { Description = "Fase com dois dígitos (ex.: 00).", Required = true };
var revision = new Option<string>("--revision") { Description = "Revisão com dois dígitos (ex.: 01).", Required = true };
var output = new Option<DirectoryInfo>("--output") { Description = "Diretório de saída do ZIP.", Required = true };
var evidence = new Option<DirectoryInfo?>("--evidence") { Description = "Diretório de evidências reais." };
var summary = new Option<FileInfo>("--summary") { Description = "REVIEW_SUMMARY.md de origem.", Required = true };
var baseCommit = new Option<string?>("--base-commit") { Description = "Commit base para changes/diff.patch." };
var allowDirty = new Option<bool>("--allow-dirty") { Description = "Permite alterações não commitadas (registrado no manifesto)." };

var command = new RootCommand("Gera o pacote de revisão KGC_Fase_XX_Rev_YY.zip (ferramenta de desenvolvimento, somente leitura sobre o projeto).")
{
    root, phase, revision, output, evidence, summary, baseCommit, allowDirty,
};

command.SetAction(parseResult =>
{
    var options = new PackagerOptions
    {
        ProjectRoot = parseResult.GetRequiredValue(root).FullName,
        Phase = parseResult.GetRequiredValue(phase),
        Revision = parseResult.GetRequiredValue(revision),
        OutputDirectory = parseResult.GetRequiredValue(output).FullName,
        EvidenceDirectory = parseResult.GetValue(evidence)?.FullName,
        SummaryFile = parseResult.GetRequiredValue(summary).FullName,
        BaseCommit = parseResult.GetValue(baseCommit),
        AllowDirty = parseResult.GetValue(allowDirty),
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
