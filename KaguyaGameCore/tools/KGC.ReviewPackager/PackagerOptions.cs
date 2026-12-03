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

    /// <summary>Executável git; nulo desabilita integração com git (modo sistema de arquivos, não verificável).</summary>
    public string? GitExecutable { get; init; } = "git";

    /// <summary>Exige fontes a partir do commit (snapshot verificável). A CLI liga por padrão.</summary>
    public bool RequireGitSnapshot { get; init; }

    /// <summary>Limite de bytes de cada saída do git (KGC-013); sempre combinado com o orçamento agregado restante.</summary>
    public long GitMaxOutputBytes { get; init; } = 16L * 1024 * 1024;

    /// <summary>Prazo de cada chamada ao git (KGC-013).</summary>
    public TimeSpan GitTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Limite de itens enumerados (selecionados + excluídos) em fontes e em evidências (KGC-013).</summary>
    public int MaxEnumeratedEntries { get; init; } = 20000;

    /// <summary>Formatos de relatório cuja ausência é planejada e declarada no manifesto (KGC-011).</summary>
    public IReadOnlyList<PlannedAbsence> PlannedAbsentReportFormats { get; init; } =
        [new("trx", "não produzido pelo runner configurado (xUnit v3 + Microsoft.Testing.Platform sem extensão TRX); ver H-07")];

    /// <summary>Gancho de teste chamado em cada etapa da publicação (injeção de pausa ou falha).</summary>
    public Action<PublishStep>? StepHook { get; init; }

    public string PackageName => $"KGC_Fase_{Phase}_Rev_{Revision}";
}
