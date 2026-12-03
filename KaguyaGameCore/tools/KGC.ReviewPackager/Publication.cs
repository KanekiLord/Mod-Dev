using System.Security.Cryptography;
using System.Text;

namespace KGC.ReviewPackager;

/// <summary>Estado de uma revisão no diretório de destino.</summary>
public enum PublicationState
{
    /// <summary>Nem ZIP, nem sidecar, nem marcador: a revisão pode ser gerada.</summary>
    Absent,

    /// <summary>ZIP e sidecar presentes, sem marcador, e o sidecar confere com o ZIP.</summary>
    Complete,

    /// <summary>Publicação interrompida: marcador presente, ou ZIP sem sidecar, ou sidecar sem ZIP.</summary>
    Incomplete,

    /// <summary>ZIP e sidecar presentes, sem marcador, mas o hash ou o nome no sidecar não conferem.</summary>
    Corrupt,
}

/// <summary>Resultado da inspeção; <see cref="ForeignPartials"/> são parciais de outras execuções (nunca apagados).</summary>
public sealed record PublicationInspection(PublicationState State, string Detail, IReadOnlyList<string> ForeignPartials);

/// <summary>Etapas de publicação, na ordem (pontos de injeção de falha nos testes).</summary>
public enum PublishStep
{
    LockAcquired,
    ZipPartialWritten,
    Verified,
    HashPartialWritten,
    MarkerWritten,
    ZipRenamed,
    HashRenamed,
    Completed,
}

/// <summary>Simula a morte do processo em uma etapa: a limpeza NÃO roda (uso exclusivo de testes).</summary>
public sealed class SimulatedCrashException : Exception
{
    public SimulatedCrashException()
        : base("Interrupção simulada da publicação.")
    {
    }

    public SimulatedCrashException(string message)
        : base(message)
    {
    }

    public SimulatedCrashException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Regras de publicação (KGC-010):
/// <list type="bullet">
/// <item>Uma geração por destino: mutex nomeado (mesma sessão, mesma grafia) E trava exclusiva de arquivo no destino
/// (qualquer grafia, outras sessões); execução concorrente é recusada (KGC-010, KGC-021).</item>
/// <item>Parciais com identificador da execução (<c>.zip.&lt;id&gt;.partial</c>); a limpeza remove só o que esta execução criou.</item>
/// <item>Marcador <c>.zip.publishing</c> criado antes das renomeações e removido depois do sidecar. A renomeação do ZIP é o
/// ponto sem retorno: falha depois dela deixa o marcador e o estado <see cref="PublicationState.Incomplete"/>.</item>
/// <item>Revisões são imutáveis: qualquer estado diferente de <see cref="PublicationState.Absent"/> impede nova geração.</item>
/// </list>
/// </summary>
public static class Publication
{
    public static string ZipPath(string outputDir, string packageName) => Path.Combine(outputDir, packageName + ".zip");

    public static string SidecarPath(string outputDir, string packageName) => ZipPath(outputDir, packageName) + ".sha256";

    public static string MarkerPath(string outputDir, string packageName) => ZipPath(outputDir, packageName) + ".publishing";

    public static PublicationInspection Inspect(string outputDir, string packageName)
    {
        var zip = ZipPath(outputDir, packageName);
        var sidecar = SidecarPath(outputDir, packageName);
        var marker = MarkerPath(outputDir, packageName);
        var foreign = Directory.Exists(outputDir)
            ? Directory.EnumerateFiles(outputDir, packageName + ".zip*.partial").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).ToList()
            : [];

        var (hasZip, hasSidecar, hasMarker) = (File.Exists(zip), File.Exists(sidecar), File.Exists(marker));
        if (hasMarker)
        {
            return new(PublicationState.Incomplete, "publicação interrompida: marcador .publishing presente", foreign);
        }

        if (hasZip != hasSidecar)
        {
            return new(PublicationState.Incomplete, hasZip ? "ZIP presente sem sidecar .sha256" : "sidecar .sha256 presente sem ZIP", foreign);
        }

        if (!hasZip)
        {
            return new(PublicationState.Absent, "revisão ainda não publicada", foreign);
        }

        string expected;
        using (var stream = File.OpenRead(zip))
        {
            expected = $"{Convert.ToHexStringLower(SHA256.HashData(stream))}  {Path.GetFileName(zip)}\n";
        }

        return File.ReadAllText(sidecar, Encoding.UTF8) == expected
            ? new(PublicationState.Complete, "ZIP e sidecar consistentes", foreign)
            : new(PublicationState.Corrupt, "sidecar não confere com o ZIP", foreign);
    }

    /// <summary>Exclusão por destino entre execuções e processos. Nulo se outra geração detém o destino.</summary>
    public static DestinationLock? TryAcquire(string outputDir)
    {
        var canonical = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDir));
        if (OperatingSystem.IsWindows())
        {
            canonical = canonical.ToUpperInvariant();
        }

        var name = "KGC.ReviewPackager." + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))[..32];
        var mutex = new Mutex(initiallyOwned: false, name);
        try
        {
            if (!mutex.WaitOne(TimeSpan.Zero))
            {
                mutex.Dispose();
                return null;
            }
        }
        catch (AbandonedMutexException)
        {
            // geração anterior morreu segurando o destino: a posse passa a esta; o estado é verificado por Inspect
        }

        // KGC-021: o mutex nomeado é local à sessão do Windows (namespace Local\) e derivado do caminho LEXICAL. A trava
        // de arquivo no próprio diretório de destino vale para o objeto de arquivo — portanto para qualquer grafia do
        // caminho e para outras sessões e usuários com acesso ao diretório. Nunca é apagada (apagar arquivo travado gera
        // corrida); é um arquivo vazio de coordenação, não um artefato de revisão.
        FileStream? lockFile = null;
        try
        {
            lockFile = new FileStream(Path.Combine(canonical, LockFileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            lockFile?.Dispose();
            mutex.ReleaseMutex();
            mutex.Dispose();
            return null;
        }

        return new DestinationLock(mutex, lockFile);
    }

    /// <summary>Arquivo de coordenação do destino (trava exclusiva enquanto uma geração roda).</summary>
    public const string LockFileName = ".kgc-review.lock";

    /// <summary>Posse do destino; deve ser liberada na mesma thread que a obteve.</summary>
    public sealed class DestinationLock(Mutex mutex, FileStream lockFile) : IDisposable
    {
        public void Dispose()
        {
            lockFile.Dispose();
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }
}
