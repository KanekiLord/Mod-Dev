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
    /// Verdadeiro somente se ambas as identidades descrevem a mesma instância de processo.
    /// PID igual com instante de criação diferente indica PID reutilizado.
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
}
