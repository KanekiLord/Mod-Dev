namespace KGC.ReviewPackager;

/// <summary>Parâmetros de uma geração de pacote de revisão.</summary>
public sealed record PackagerOptions
{
    /// <summary>Raiz do projeto (diretório que contém KaguyaGameCore.sln).</summary>
    public required string ProjectRoot { get; init; }

    /// <summary>Fase com dois dígitos, por exemplo "00".</summary>
    public required string Phase { get; init; }

    /// <summary>Revisão com dois dígitos, por exemplo "01".</summary>
    public required string Revision { get; init; }

    public required string OutputDirectory { get; init; }

    /// <summary>Diretório de evidências reais (build.log, test.log, relatórios, environment.json).</summary>
    public string? EvidenceDirectory { get; init; }

    /// <summary>Arquivo REVIEW_SUMMARY.md de origem (escrito pelo engenheiro).</summary>
    public required string SummaryFile { get; init; }

    /// <summary>Commit base para diff (revisão anterior ou commit anterior ao projeto).</summary>
    public string? BaseCommit { get; init; }

    /// <summary>Permite empacotar com alterações não commitadas (registrado no manifesto).</summary>
    public bool AllowDirty { get; init; }

    /// <summary>Limite do ZIP; acima dele a geração falha (divisão em partes ainda não implementada).</summary>
    public long MaxZipBytes { get; init; } = 200L * 1024 * 1024;

    public long MaxFileBytes { get; init; } = 5L * 1024 * 1024;

    /// <summary>Limite agregado de entradas no pacote (fontes, evidências e arquivos gerados), aplicado na leitura.</summary>
    public int MaxTotalFiles { get; init; } = 2000;

    /// <summary>Limite agregado de bytes não compactados, aplicado na leitura (KGC-007).</summary>
    public long MaxTotalBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>Instante de criação; injetável para testes.</summary>
    public DateTimeOffset CreatedUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Executável git; nulo desabilita integração com git.</summary>
    public string? GitExecutable { get; init; } = "git";

    public string PackageName => $"KGC_Fase_{Phase}_Rev_{Revision}";
}
