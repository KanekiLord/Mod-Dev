using KGC.Application.Ports;
using KGC.Domain.Processes;
using KGC.Domain.Telemetry;

namespace KGC.Application.Inventory;

/// <summary>Processo identificado com fatos complementares do inventário.</summary>
public sealed record ProcessInventoryEntry(
    ProcessSnapshot Snapshot,
    string CategoryReason,
    int ThreadCount,
    bool IsForeground,
    CpuTimes? CpuTimes,
    MonotonicTimestamp ReadAt,
    ProcessMemory? Memory = null);

/// <summary>Processo listado pela enumeração cuja identidade não pôde ser estabelecida (permanece somente leitura).</summary>
public sealed record UnidentifiedProcess(int Pid, string ImageName, string Reason, int ErrorCode);

/// <summary>Resultado de uma captura de inventário somente leitura.</summary>
public sealed record ProcessInventoryCapture(
    DateTimeOffset CapturedAtUtc,
    int CurrentSessionId,
    int LogicalProcessorCount,
    IReadOnlyList<ProcessInventoryEntry> Entries,
    IReadOnlyList<UnidentifiedProcess> Unidentified,
    int ExitedDuringRead,
    IReadOnlyList<string> Notes);

/// <summary>
/// Monta o inventário a partir do leitor nativo (Fase 1). Falhas são esperadas e tratadas sem exceção: processo
/// encerrado entre enumeração e abertura, acesso negado, atributos ilegíveis. Cada processo é lido inteiramente pelo
/// mesmo handle, e o nome exibido vem do caminho lido pelo handle quando disponível (a enumeração pode estar defasada).
/// </summary>
public sealed class ProcessInventoryAssembler(IProcessNativeReader reader, ProcessClassifier classifier, IClock clock)
{
    public ProcessInventoryCapture Capture()
    {
        var session = reader.CurrentSessionId();
        if (!session.Ok)
        {
            throw new InventoryUnavailableException($"sessão do processo atual ilegível (erro {session.ErrorCode})");
        }

        var listing = reader.EnumerateProcesses();
        if (!listing.Ok || listing.Value is null)
        {
            throw new InventoryUnavailableException($"enumeração de processos falhou (erro {listing.ErrorCode})");
        }

        var foreground = reader.ForegroundProcessId();
        var entries = new List<ProcessInventoryEntry>();
        var unidentified = new List<UnidentifiedProcess>();
        var notes = new List<string>();
        var exited = 0;

        foreach (var raw in listing.Value.OrderBy(p => p.Pid))
        {
            if (raw.Pid == 0)
            {
                unidentified.Add(new UnidentifiedProcess(0, raw.ImageName, "pseudo-processo ocioso do sistema", 0));
                continue;
            }

            var opened = reader.OpenForQuery(raw.Pid);
            if (!opened.Ok || opened.Value is null)
            {
                if (opened.ErrorCode == Win32Errors.InvalidParameter)
                {
                    exited++; // encerrou entre a enumeração e a abertura
                    continue;
                }

                unidentified.Add(new UnidentifiedProcess(raw.Pid, raw.ImageName, Describe(opened.ErrorCode, "abertura para consulta limitada"), opened.ErrorCode));
                continue;
            }

            using var handle = opened.Value;
            var entry = Read(raw, handle, foreground, out var problem, out var code);
            if (entry is null)
            {
                unidentified.Add(new UnidentifiedProcess(raw.Pid, raw.ImageName, problem!, code));
                continue;
            }

            if (problem is not null)
            {
                notes.Add($"PID {raw.Pid}: {problem}");
            }

            entries.Add(entry);
        }

        if (exited > 0)
        {
            notes.Add($"{exited} processo(s) encerraram durante a leitura e foram ignorados.");
        }

        return new ProcessInventoryCapture(clock.UtcNow, session.Value, reader.LogicalProcessorCount, entries, unidentified, exited, notes);
    }

    private ProcessInventoryEntry? Read(RawProcessEntry raw, IProcessQueryHandle handle, int? foreground, out string? problem, out int code)
    {
        problem = null;
        code = 0;

        var creation = handle.CreationTimeUtc();
        if (!creation.Ok)
        {
            (problem, code) = (Describe(creation.ErrorCode, "instante de criação"), creation.ErrorCode);
            return null;
        }

        var sessionId = handle.SessionId();
        if (!sessionId.Ok)
        {
            (problem, code) = (Describe(sessionId.ErrorCode, "sessão"), sessionId.ErrorCode);
            return null;
        }

        var pathRead = handle.ImagePath();
        WindowsPath? path = null;
        if (pathRead.Ok && pathRead.Value is not null && !WindowsPath.TryParse(pathRead.Value, out path, out _))
        {
            path = null;
        }

        var owner = handle.Owner();
        var elevated = handle.IsElevated();
        var priority = handle.Priority();
        var throttling = handle.PowerThrottling();
        var memory = handle.Memory();
        var cpu = handle.CpuTimes();
        var readAt = clock.GetMonotonic();

        var imageName = raw.ImageName;
        if (path is not null)
        {
            if (!string.Equals(ProcessNames.Normalize(path.FileName), ProcessNames.Normalize(raw.ImageName), StringComparison.Ordinal))
            {
                problem = "nome da enumeração difere do caminho lido pelo handle (enumeração defasada); usado o nome do caminho";
            }

            imageName = path.FileName;
        }

        var ownerKind = owner.Ok ? owner.Value : ProcessOwnerKind.Unknown;
        bool? isElevated = elevated.Ok ? elevated.Value : null;
        var identity = new ProcessIdentity(raw.Pid, DateTime.SpecifyKind(creation.Value, DateTimeKind.Utc), path, sessionId.Value, ownerKind);
        var (category, reason) = classifier.Classify(new ProcessFacts(raw.Pid, imageName, path, sessionId.Value, ownerKind, isElevated));

        var snapshot = new ProcessSnapshot(
            identity,
            imageName,
            ProcessAccess.QueryLimited, // a Fase 1 nunca solicita direitos de alteração
            isElevated,
            priority.Ok ? priority.Value : null,
            throttling.Ok ? throttling.Value : null,
            category,
            raw.ParentPid);

        return new ProcessInventoryEntry(snapshot, reason, raw.ThreadCount, foreground == raw.Pid, cpu.Ok ? cpu.Value : null, readAt, memory.Ok ? memory.Value : null);
    }

    private static string Describe(int code, string what) => code switch
    {
        Win32Errors.AccessDenied => $"acesso negado ({what})",
        Win32Errors.InvalidParameter => $"processo encerrado durante a leitura ({what})",
        _ => $"falha na leitura ({what}, erro {code})",
    };
}

/// <summary>Porta de inventário sobre o leitor nativo (usada por <c>plan --dry-run</c> com dados reais).</summary>
public sealed class NativeProcessInventory(ProcessInventoryAssembler assembler, string source) : IProcessInventory
{
    public ValueTask<InventorySnapshot> CaptureAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var capture = assembler.Capture();
        return ValueTask.FromResult(new InventorySnapshot(
            capture.CapturedAtUtc,
            source,
            IsSynthetic: false,
            capture.CurrentSessionId,
            [.. capture.Entries.Select(e => e.Snapshot)]));
    }
}
