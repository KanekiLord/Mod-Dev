using KGC.Domain.Processes;
using KGC.Domain.Profiles;

namespace KGC.Domain.Safety;

/// <summary>Contexto imutável para avaliação de segurança.</summary>
public sealed record SafetyContext
{
    /// <summary>Aplicativos preservados por padrão (seção 4.1): nunca alvo de redução ou fechamento.</summary>
    public static IReadOnlyList<string> DefaultPreservedApps { get; } = ["discord", "obs64", "obs32", "obs"];

    public required GameProfile Profile { get; init; }

    /// <summary>Instância do jogo confirmada pelo detector; nula se não confirmada ou ambígua.</summary>
    public ProcessIdentity? ConfirmedGame { get; init; }

    /// <summary>Sessão interativa do usuário atual.</summary>
    public required int CurrentSessionId { get; init; }

    /// <summary>Processos do próprio KGC (motor, agente, recovery, UI, CLI).</summary>
    public required IReadOnlyList<ProcessIdentity> KgcProcesses { get; init; }

    /// <summary>Vetos explícitos do usuário (nome normalizado ou caminho absoluto).</summary>
    public IReadOnlyList<string> UserVetoes { get; init; } = [];

    /// <summary>Lista de preservação global (padrão: Discord e OBS).</summary>
    public IReadOnlyList<string> PreservedApps { get; init; } = DefaultPreservedApps;
}
