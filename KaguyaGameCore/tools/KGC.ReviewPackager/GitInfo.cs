using System.Text;

namespace KGC.ReviewPackager;

/// <summary>Resultado de uma consulta git limitada.</summary>
public sealed record GitResult(bool Ok, string Text, byte[] Bytes, string Diagnostic);

/// <summary>Entrada de árvore de um commit (<c>git ls-tree -r -l -z</c>).</summary>
public sealed record GitTreeEntry(string Mode, string Type, string ObjectId, long Size, string Path);

/// <summary>
/// Consultas somente leitura ao git, sem shell, com argumentos fixos, limite de bytes e prazo por chamada (KGC-013).
/// O chamador informa o menor limite restante (por arquivo, por saída git e pelo orçamento agregado).
/// </summary>
public sealed class GitInfo
{
    private static readonly IReadOnlyDictionary<string, string> GitEnvironment = new Dictionary<string, string>
    {
        ["GIT_TERMINAL_PROMPT"] = "0",
        ["GIT_PAGER"] = "cat",
        ["GIT_OPTIONAL_LOCKS"] = "0",
        ["LC_ALL"] = "C",
    };

    private const long SmallOutput = 64 * 1024;

    private readonly string? _git;
    private readonly string _workingDirectory;
    private readonly TimeSpan _timeout;

    public GitInfo(string? gitExecutable, string workingDirectory, TimeSpan? timeout = null)
    {
        _git = gitExecutable;
        _workingDirectory = workingDirectory;
        _timeout = timeout ?? TimeSpan.FromSeconds(60);
    }

    public bool IsAvailable => _git is not null && Run(SmallOutput, "rev-parse", "--is-inside-work-tree").Ok;

    public string? HeadCommit() => Run(SmallOutput, "rev-parse", "HEAD") is { Ok: true } r ? r.Text.Trim() : null;

    public string? RepositoryRoot() => Run(SmallOutput, "rev-parse", "--show-toplevel") is { Ok: true } r ? r.Text.Trim() : null;

    /// <summary>Verdadeiro se há alterações não commitadas sob a raiz do projeto (ignorados não contam).</summary>
    public bool? IsDirty(long maxBytes) =>
        Run(maxBytes, "status", "--porcelain", "--untracked-files=all", "--", ".") is { Ok: true } r ? r.Bytes.Length > 0 : null;

    public bool CommitExists(string commit) => Run(SmallOutput, "cat-file", "-e", commit + "^{commit}").Ok;

    /// <summary>Lista a árvore do commit sob a raiz do projeto (caminhos relativos a ela), com tamanho de cada blob.</summary>
    public (IReadOnlyList<GitTreeEntry>? Entries, string Diagnostic) ListTree(string commit, long maxBytes, int maxEntries)
    {
        var result = Run(maxBytes, "ls-tree", "-r", "-l", "-z", commit, "--", ".");
        if (!result.Ok)
        {
            return (null, $"git ls-tree: {result.Diagnostic}");
        }

        var entries = new List<GitTreeEntry>();
        foreach (var record in result.Text.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            if (entries.Count >= maxEntries)
            {
                return (null, $"o commit tem mais de {maxEntries} entradas sob a raiz (limite de enumeração)");
            }

            // formato: "<modo> SP <tipo> SP <objeto> SP* <tamanho> TAB <caminho>"
            var tab = record.IndexOf('\t', StringComparison.Ordinal);
            var meta = tab > 0 ? record[..tab].Split(' ', StringSplitOptions.RemoveEmptyEntries) : [];
            if (meta.Length != 4)
            {
                return (null, "saída inválida de git ls-tree");
            }

            var size = long.TryParse(meta[3], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : -1;
            entries.Add(new GitTreeEntry(meta[0], meta[1], meta[2], size, record[(tab + 1)..]));
        }

        return (entries, "ok");
    }

    /// <summary>Lê um blob com limite de bytes.</summary>
    public GitResult ReadBlob(string objectId, long maxBytes) => Run(maxBytes, "cat-file", "blob", objectId);

    /// <summary>Diff restrito aos caminhos informados (allowlist). Arquivos binários aparecem sem conteúdo.</summary>
    public GitResult Diff(string baseCommit, string commit, IReadOnlyList<string> pathspecs, long maxBytes) =>
        Run(maxBytes, [.. new[] { "diff", "--no-color", "--no-ext-diff", "--no-textconv", "--relative", baseCommit, commit, "--" }, .. pathspecs]);

    public GitResult ChangedFiles(string baseCommit, string commit, IReadOnlyList<string> pathspecs, long maxBytes) =>
        Run(maxBytes, [.. new[] { "diff", "--name-status", "--no-color", "--no-renames", "--relative", baseCommit, commit, "--" }, .. pathspecs]);

    /// <summary>Nomes (NUL-separados) de todos os arquivos tocados pelo diff, para validação contra a allowlist.</summary>
    public GitResult ChangedNames(string baseCommit, string commit, IReadOnlyList<string> pathspecs, long maxBytes) =>
        Run(maxBytes, [.. new[] { "diff", "--name-only", "-z", "--no-renames", "--relative", baseCommit, commit, "--" }, .. pathspecs]);

    private GitResult Run(long maxBytes, params string[] args)
    {
        if (_git is null)
        {
            return new GitResult(false, string.Empty, [], "git não configurado");
        }

        var result = BoundedProcess.Run(_git, _workingDirectory, args, maxBytes, _timeout, GitEnvironment);
        return result.Succeeded
            ? new GitResult(true, Encoding.UTF8.GetString(result.StdOut), result.StdOut, "ok")
            : new GitResult(false, string.Empty, [], result.Diagnostic);
    }
}
