using System.Diagnostics;

namespace KGC.ReviewPackager;

/// <summary>Consultas somente leitura ao git, sem shell, com argumentos fixos.</summary>
public sealed class GitInfo
{
    private readonly string? _git;
    private readonly string _workingDirectory;

    public GitInfo(string? gitExecutable, string workingDirectory)
    {
        _git = gitExecutable;
        _workingDirectory = workingDirectory;
    }

    public bool IsAvailable => _git is not null && Run("rev-parse", "--is-inside-work-tree").ExitCode == 0;

    public string? HeadCommit() => RunOk("rev-parse", "HEAD")?.Trim();

    public string? RepositoryRoot() => RunOk("rev-parse", "--show-toplevel")?.Trim();

    /// <summary>Verdadeiro se há alterações não commitadas sob a raiz do projeto (ignorados não contam).</summary>
    public bool? IsDirty() => RunOk("status", "--porcelain", "--untracked-files=all", "--", ".") is { } s ? s.Length > 0 : null;

    /// <summary>Diff restrito aos caminhos informados (allowlist). Arquivos binários aparecem sem conteúdo.</summary>
    public string? Diff(string baseCommit, IReadOnlyList<string> pathspecs) =>
        RunOk([.. new[] { "diff", "--no-color", "--no-ext-diff", "--relative", baseCommit, "HEAD", "--" }, .. pathspecs]);

    public string? ChangedFiles(string baseCommit, IReadOnlyList<string> pathspecs) =>
        RunOk([.. new[] { "diff", "--name-status", "--no-color", "--no-renames", "--relative", baseCommit, "HEAD", "--" }, .. pathspecs]);

    /// <summary>Nomes (NUL-separados) de todos os arquivos tocados pelo diff, para validação contra a allowlist.</summary>
    public IReadOnlyList<string>? ChangedNames(string baseCommit, IReadOnlyList<string> pathspecs) =>
        RunOk([.. new[] { "diff", "--name-only", "-z", "--no-renames", "--relative", baseCommit, "HEAD", "--" }, .. pathspecs])
            ?.Split('\0', StringSplitOptions.RemoveEmptyEntries);

    public bool CommitExists(string commit) => Run("cat-file", "-e", commit + "^{commit}").ExitCode == 0;

    private string? RunOk(params string[] args)
    {
        var (code, stdout) = Run(args);
        return code == 0 ? stdout : null;
    }

    private (int ExitCode, string StdOut) Run(params string[] args)
    {
        if (_git is null)
        {
            return (-1, string.Empty);
        }

        var psi = new ProcessStartInfo(_git)
        {
            WorkingDirectory = _workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
        psi.Environment["GIT_PAGER"] = "cat";

        try
        {
            using var process = Process.Start(psi);
            if (process is null)
            {
                return (-1, string.Empty);
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(60_000))
            {
                // Somente o processo git filho criado por esta ferramenta; nunca uma árvore de processos.
                process.Kill(entireProcessTree: false);
                return (-1, string.Empty);
            }

            return (process.ExitCode, stdoutTask.GetAwaiter().GetResult());
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return (-1, string.Empty);
        }
    }
}
