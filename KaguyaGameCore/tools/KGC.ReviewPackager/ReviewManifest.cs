namespace KGC.ReviewPackager;

/// <summary>REVIEW_MANIFEST.json (schemaVersion 1). Não contém o hash de si mesmo.</summary>
public sealed record ReviewManifest(
    int SchemaVersion,
    string Phase,
    string Revision,
    string PackageName,
    string ProjectVersion,
    DateTimeOffset CreatedUtc,
    string? Commit,
    string? BaseCommit,
    bool? WorkingTreeDirty,
    string SourceSnapshot,
    IReadOnlyList<ManifestFile> Files,
    TestSummary TestSummary,
    TestReportsSection TestReports,
    IReadOnlyList<EvidenceSource> EvidenceSources,
    IReadOnlyList<string> ExcludedCategories,
    IReadOnlyList<Exclusion> Exclusions,
    string Tool);

public sealed record ManifestFile(string Path, long Size, string Sha256);

/// <summary>
/// Evidência como foi LIDA (antes da redação): tamanho e SHA-256 dos bytes brutos (KGC-016). Permite ao proprietário
/// conferir que o conteúdo publicado deriva exatamente do arquivo local, sem expor o conteúdo bruto.
/// </summary>
public sealed record EvidenceSource(string Path, long RawSize, string RawSha256);

/// <summary>
/// Resumo de testes agregado somente depois de todos os relatórios validados (KGC-011). Status: PASS, FAIL ou
/// NOT_RUN (sem relatório). Relatório inválido impede a publicação. Source: CTRF usados.
/// </summary>
public sealed record TestSummary(string Status, int Total, int Passed, int Failed, int Skipped, int Other, IReadOnlyList<string> Source);
