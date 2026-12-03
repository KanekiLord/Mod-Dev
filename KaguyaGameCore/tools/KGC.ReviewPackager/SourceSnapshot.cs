namespace KGC.ReviewPackager;

/// <summary>Arquivo de fonte do snapshot, com leitor limitado pelo menor limite restante.</summary>
public sealed record SnapshotFile(string RelativePath, long Size, Func<long, SnapshotRead> Read);

/// <summary>Resultado de leitura de um arquivo do snapshot.</summary>
public sealed record SnapshotRead(byte[]? Bytes, string? Error);

/// <summary>
/// Conjunto de fontes a empacotar (KGC-009). No modo <c>git-commit</c>, o conteúdo vem dos objetos do commit (imutável e
/// verificável pelo hash do commit): links versionados (modo 120000) e submódulos são excluídos, e nenhuma leitura passa
/// pelo sistema de arquivos. No modo <c>filesystem</c> (git indisponível), cada arquivo é lido com verificação antes e
/// depois da leitura (tipo, tamanho e data); o resultado é marcado como não verificável no manifesto.
/// </summary>
public sealed record SourceSnapshot(
    string Kind,
    string? Commit,
    IReadOnlyList<SnapshotFile> Files,
    IReadOnlyList<Exclusion> Exclusions,
    IReadOnlyList<string> Errors)
{
    public const string GitCommitKind = "git-commit";
    public const string FilesystemKind = "filesystem-nao-verificavel";

    public static SourceSnapshot FromGit(GitInfo git, string commit, PackagerOptions options, Func<long> remainingBudget)
    {
        ArgumentNullException.ThrowIfNull(git);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(remainingBudget);

        var listLimit = Math.Min(options.GitMaxOutputBytes, remainingBudget());
        var (entries, diagnostic) = git.ListTree(commit, listLimit, options.MaxEnumeratedEntries);
        if (entries is null)
        {
            return new SourceSnapshot(GitCommitKind, commit, [], [], [$"snapshot do commit indisponível: {diagnostic}"]);
        }

        var files = new List<SnapshotFile>();
        var exclusions = new List<Exclusion>();
        var errors = new List<string>();
        foreach (var entry in entries.OrderBy(e => e.Path, StringComparer.Ordinal))
        {
            if (entry.Mode == "120000")
            {
                exclusions.Add(new Exclusion(entry.Path, "link simbólico versionado não é seguido"));
                continue;
            }

            if (entry.Type != "blob" || entry.Mode is not ("100644" or "100755"))
            {
                exclusions.Add(new Exclusion(entry.Path, $"entrada de árvore não suportada (modo {entry.Mode}, {entry.Type})"));
                continue;
            }

            var (decision, reason) = SourceSelector.Classify(entry.Path);
            if (decision == PathDecision.Error)
            {
                errors.Add($"{reason}: {entry.Path}");
                continue;
            }

            if (decision == PathDecision.Exclude)
            {
                exclusions.Add(new Exclusion(entry.Path, reason));
                continue;
            }

            var objectId = entry.ObjectId;
            var size = entry.Size;
            files.Add(new SnapshotFile(entry.Path, size, limit =>
            {
                if (size < 0 || size > limit)
                {
                    return new SnapshotRead(null, $"blob com {size} bytes excede o limite restante de {limit} bytes");
                }

                var blob = git.ReadBlob(objectId, limit);
                return !blob.Ok
                    ? new SnapshotRead(null, $"leitura do blob falhou: {blob.Diagnostic}")
                    : blob.Bytes.LongLength != size
                        ? new SnapshotRead(null, "tamanho do blob difere do registrado na árvore")
                        : new SnapshotRead(blob.Bytes, null);
            }));
        }

        return new SourceSnapshot(GitCommitKind, commit, files, exclusions, errors);
    }

    public static SourceSnapshot FromFilesystem(string root, PackagerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var (selected, exclusions, errors) = SourceSelector.Select(root, options.MaxFileBytes, options.MaxEnumeratedEntries);
        var files = selected.Select(f => new SnapshotFile(f.RelativePath, f.Size, limit => ReadChecked(f.FullPath, limit))).ToList();
        return new SourceSnapshot(FilesystemKind, null, files, exclusions, errors);
    }

    /// <summary>
    /// Leitura com proteção equivalente a snapshot para o modo sistema de arquivos e para evidências: recusa links,
    /// limita bytes e confirma, depois de ler, que o item continua sendo o mesmo arquivo comum (tipo, tamanho, data).
    /// </summary>
    public static SnapshotRead ReadChecked(string fullPath, long limit)
    {
        var before = new FileInfo(fullPath);
        if (PathGuard.Classify(before) != ReparseKind.None || !before.Exists)
        {
            return new SnapshotRead(null, "item não é arquivo comum (link ou ausente)");
        }

        if (before.Length > limit)
        {
            return new SnapshotRead(null, $"arquivo com {before.Length} bytes excede o limite restante de {limit} bytes");
        }

        var (length, written) = (before.Length, before.LastWriteTimeUtc);
        byte[] bytes;
        try
        {
            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.SequentialScan);
            using var buffer = new MemoryStream((int)Math.Min(length, int.MaxValue));
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (buffer.Length + read > limit)
                {
                    return new SnapshotRead(null, "arquivo cresceu durante a leitura além do limite");
                }

                buffer.Write(chunk, 0, read);
            }

            bytes = buffer.ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new SnapshotRead(null, $"falha de leitura ({ex.GetType().Name})");
        }

        var after = new FileInfo(fullPath);
        if (PathGuard.Classify(after) != ReparseKind.None || !after.Exists || after.Length != length ||
            after.LastWriteTimeUtc != written || bytes.LongLength != length)
        {
            return new SnapshotRead(null, "arquivo mudou durante a leitura (tipo, tamanho ou data); gere o pacote novamente");
        }

        return new SnapshotRead(bytes, null);
    }
}
