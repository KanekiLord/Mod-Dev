using System.Diagnostics;

namespace KGC.ReviewPackager;

/// <summary>Situação de uma execução limitada.</summary>
public enum BoundedRunStatus
{
    Completed,

    /// <summary>A saída excedeu o limite de bytes: leitura interrompida e processo encerrado.</summary>
    OutputLimitExceeded,

    /// <summary>O prazo expirou: processo encerrado.</summary>
    TimedOut,

    /// <summary>O executável não pôde ser iniciado.</summary>
    Unavailable,
}

/// <summary>Resultado de <see cref="BoundedProcess.Run"/>. <see cref="StdOut"/> nunca excede o limite pedido.</summary>
public sealed record BoundedRunResult(BoundedRunStatus Status, int ExitCode, byte[] StdOut, long StdErrBytes, string Diagnostic)
{
    public bool Succeeded => Status == BoundedRunStatus.Completed && ExitCode == 0;
}

/// <summary>
/// Executa um processo filho SEM shell, lendo stdout e stderr em paralelo com limite de bytes e prazo (KGC-013).
/// Acima do limite ou do prazo, a leitura para e o processo — sempre um filho criado aqui — é encerrado com a sua
/// própria árvore (por exemplo, auxiliares do git). Nunca é usado para processos do usuário.
/// </summary>
public static class BoundedProcess
{
    /// <summary>stderr nunca é materializado: só é contado (e drenado até o fim) para não bloquear o filho.</summary>
    private const int StdErrLimit = 0;

    public static BoundedRunResult Run(string executable, string workingDirectory, IReadOnlyList<string> arguments, long maxStdOutBytes, TimeSpan timeout, IReadOnlyDictionary<string, string>? environment = null)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (maxStdOutBytes < 0)
        {
            maxStdOutBytes = 0;
        }

        var psi = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        if (environment is not null)
        {
            foreach (var (key, value) in environment)
            {
                psi.Environment[key] = value;
            }
        }

        Process? process;
        try
        {
            process = Process.Start(psi);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return new BoundedRunResult(BoundedRunStatus.Unavailable, -1, [], 0, "executável indisponível");
        }

        if (process is null)
        {
            return new BoundedRunResult(BoundedRunStatus.Unavailable, -1, [], 0, "executável indisponível");
        }

        using (process)
        {
            process.StandardInput.Close();
            using var cts = new CancellationTokenSource();
            var stdout = ReadBoundedAsync(process.StandardOutput.BaseStream, maxStdOutBytes, keepBytes: true, cts.Token);
            var stderr = ReadBoundedAsync(process.StandardError.BaseStream, StdErrLimit, keepBytes: false, cts.Token);

            var clock = Stopwatch.StartNew();
            var status = BoundedRunStatus.Completed;
            if (!stdout.Wait(timeout))
            {
                status = BoundedRunStatus.TimedOut;
            }
            else if (stdout.Result.Exceeded)
            {
                status = BoundedRunStatus.OutputLimitExceeded; // encerrar já, sem esperar o restante
            }
            else
            {
                var remaining = timeout - clock.Elapsed;
                if (remaining < TimeSpan.Zero || !stderr.Wait(remaining) || !process.WaitForExit((int)Math.Max(0, (timeout - clock.Elapsed).TotalMilliseconds)))
                {
                    status = BoundedRunStatus.TimedOut;
                }
            }

            if (status != BoundedRunStatus.Completed)
            {
                Terminate(process);
                cts.Cancel();
                try
                {
                    Task.WhenAll(stdout, stderr).Wait(TimeSpan.FromSeconds(5));
                }
                catch (AggregateException)
                {
                    // leitura cancelada após encerramento: esperado
                }
            }

            var outBytes = stdout.IsCompletedSuccessfully ? stdout.Result.Bytes : [];
            var errBytes = stderr.IsCompletedSuccessfully ? stderr.Result.Total : 0;
            var exitCode = process.HasExited ? process.ExitCode : -1;
            var diagnostic = status switch
            {
                BoundedRunStatus.OutputLimitExceeded => $"saída excedeu o limite de {maxStdOutBytes} bytes; processo encerrado",
                BoundedRunStatus.TimedOut => $"prazo de {timeout.TotalSeconds:0.#} s expirou; processo encerrado",
                _ => exitCode == 0 ? "ok" : $"código de saída {exitCode}",
            };
            return new BoundedRunResult(status, exitCode, outBytes, errBytes, diagnostic);
        }
    }

    private static void Terminate(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch (InvalidOperationException)
        {
            // já terminou
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // sem permissão para encerrar o próprio filho: improvável; o resultado já está marcado como falho
        }
    }

    private static async Task<(byte[] Bytes, long Total, bool Exceeded)> ReadBoundedAsync(Stream stream, long limit, bool keepBytes, CancellationToken cancellationToken)
    {
        using var kept = new MemoryStream();
        var buffer = new byte[16 * 1024];
        long total = 0;
        while (true)
        {
            int read;
            try
            {
                read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (IOException)
            {
                break;
            }

            if (read == 0)
            {
                break;
            }

            var room = limit - total;
            if (read > room)
            {
                if (!keepBytes)
                {
                    // stderr: continuar drenando e descartando, senão o filho bloqueia escrevendo no pipe
                    total += read;
                    continue;
                }

                if (room > 0)
                {
                    kept.Write(buffer, 0, (int)room);
                }

                total += read;
                return (kept.ToArray(), total, true); // stdout: interromper; o processo será encerrado
            }

            if (keepBytes)
            {
                kept.Write(buffer, 0, read);
            }

            total += read;
        }

        return (kept.ToArray(), total, false);
    }
}
