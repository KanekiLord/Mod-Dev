namespace KGC.Domain.Processes;

/// <summary>
/// Identidade de uma instância de processo. PID sozinho não identifica um processo:
/// o Windows reutiliza PIDs. A instância é definida por PID + instante de criação obtido
/// do sistema (GetProcessTimes), e, quando ambos os lados conhecem o caminho, pelo caminho.
/// Antes de qualquer ação real, a identidade deve ser verificada novamente no handle aberto.
/// </summary>
public sealed record ProcessIdentity
{
    public ProcessIdentity(int pid, DateTime creationTimeUtc, WindowsPath? executablePath, int sessionId, ProcessOwnerKind owner)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pid);
        ArgumentOutOfRangeException.ThrowIfNegative(sessionId);
        if (creationTimeUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("O instante de criação precisa estar em UTC.", nameof(creationTimeUtc));
        }

        if (creationTimeUtc == default)
        {
            throw new ArgumentException("O instante de criação é obrigatório; sem ele a identidade não é verificável.", nameof(creationTimeUtc));
        }

        Pid = pid;
        CreationTimeUtc = creationTimeUtc;
        ExecutablePath = executablePath;
        SessionId = sessionId;
        Owner = owner;
    }

    public int Pid { get; }

    /// <summary>Instante de criação com precisão de 100 ns (FILETIME convertido).</summary>
    public DateTime CreationTimeUtc { get; }

    /// <summary>Caminho normalizado, quando acessível. Nulo não significa caminho vazio.</summary>
    public WindowsPath? ExecutablePath { get; }

    /// <summary>ID da sessão do Windows (0 = serviços).</summary>
    public int SessionId { get; }

    public ProcessOwnerKind Owner { get; }

    /// <summary>
    /// CORRELAÇÃO entre snapshots (não autoriza nada): verdadeiro se ambas as identidades podem descrever a
    /// mesma instância. PID igual com instante de criação diferente indica PID reutilizado. Caminho ausente em
    /// um dos lados é tolerado. Para autorizar uma ação use <see cref="VerifyForAuthorization"/>.
    /// </summary>
    public bool IsSameInstanceAs(ProcessIdentity other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Pid != other.Pid || CreationTimeUtc != other.CreationTimeUtc)
        {
            return false;
        }

        return ExecutablePath is null || other.ExecutablePath is null || ExecutablePath.Equals(other.ExecutablePath);
    }

    /// <summary>
    /// VERIFICAÇÃO ESTRITA para autorização (KGC-003): exige PID e instante de criação iguais, caminho presente
    /// nos dois lados e igual, mesma sessão e mesmo proprietário conhecido. O adaptador real (Fase 3) deve obter
    /// <paramref name="observed"/> a partir do MESMO handle que será usado na chamada mutante.
    /// </summary>
    public IdentityVerification VerifyForAuthorization(ProcessIdentity observed)
    {
        ArgumentNullException.ThrowIfNull(observed);
        if (ExecutablePath is null || observed.ExecutablePath is null)
        {
            return IdentityVerification.MissingRequiredAttribute;
        }

        if (Owner == ProcessOwnerKind.Unknown || observed.Owner == ProcessOwnerKind.Unknown)
        {
            return IdentityVerification.MissingRequiredAttribute;
        }

        if (Pid != observed.Pid || CreationTimeUtc != observed.CreationTimeUtc || !ExecutablePath.Equals(observed.ExecutablePath))
        {
            return IdentityVerification.DifferentInstance;
        }

        return SessionId != observed.SessionId || Owner != observed.Owner
            ? IdentityVerification.ContextMismatch
            : IdentityVerification.Verified;
    }
}

/// <summary>Resultado da verificação estrita de identidade.</summary>
public enum IdentityVerification
{
    Verified,

    /// <summary>Caminho ou proprietário ausente/desconhecido em algum dos lados: não verificável.</summary>
    MissingRequiredAttribute,

    /// <summary>PID, instante de criação ou caminho diferentes (por exemplo, PID reutilizado).</summary>
    DifferentInstance,

    /// <summary>Mesma instância aparente, mas sessão ou proprietário divergentes.</summary>
    ContextMismatch,
}
