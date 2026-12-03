using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using KGC.Application.Inventory;
using KGC.Domain.Actions;
using KGC.Domain.Processes;

namespace KGC.Platform.Windows;

/// <summary>
/// Leitor nativo SOMENTE LEITURA do Windows (Fase 1, ADR 0013). Processos são abertos apenas com
/// PROCESS_QUERY_LIMITED_INFORMATION; tokens apenas com TOKEN_QUERY. Nenhuma API de alteração é declarada.
/// SIDs nunca saem desta classe: só a classificação <see cref="ProcessOwnerKind"/>.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProcessNativeReader : IProcessNativeReader
{
    private readonly byte[]? currentUserSid;

    public WindowsProcessNativeReader()
    {
        CurrentProcessId = Environment.ProcessId;
        var count = NativeMethods.GetActiveProcessorCount(NativeMethods.AllProcessorGroups);
        LogicalProcessorCount = count > 0 ? (int)count : Environment.ProcessorCount;
        currentUserSid = ReadOwnUserSid();
    }

    public int CurrentProcessId { get; }

    /// <summary>Processadores lógicos ativos em todos os grupos (GetActiveProcessorCount), sem efeito de afinidade.</summary>
    public int LogicalProcessorCount { get; }

    public NativeResult<int> CurrentSessionId() =>
        NativeMethods.ProcessIdToSessionId((uint)CurrentProcessId, out var session)
            ? NativeResult.Success((int)session)
            : NativeResult.Failure<int>(Marshal.GetLastPInvokeError());

    public unsafe NativeResult<IReadOnlyList<RawProcessEntry>> EnumerateProcesses()
    {
        using var snapshot = NativeMethods.CreateToolhelp32Snapshot(NativeMethods.Th32csSnapProcess, 0);
        if (snapshot.IsInvalid)
        {
            return NativeResult.Failure<IReadOnlyList<RawProcessEntry>>(Marshal.GetLastPInvokeError());
        }

        var entries = new List<RawProcessEntry>();
        var entry = new NativeMethods.ProcessEntry32W { Size = (uint)sizeof(NativeMethods.ProcessEntry32W) };
        var ok = NativeMethods.Process32First(snapshot, &entry);
        while (ok)
        {
            var name = new string(entry.ExeFile, 0, LengthOf(entry.ExeFile, 260));
            entries.Add(new RawProcessEntry((int)entry.ProcessId, (int)entry.ParentProcessId, name, (int)entry.Threads));
            entry.Size = (uint)sizeof(NativeMethods.ProcessEntry32W);
            ok = NativeMethods.Process32Next(snapshot, &entry);
        }

        var error = Marshal.GetLastPInvokeError();
        return error is NativeMethods.ErrorNoMoreFiles or 0
            ? NativeResult.Success<IReadOnlyList<RawProcessEntry>>(entries)
            : NativeResult.Failure<IReadOnlyList<RawProcessEntry>>(error);
    }

    public NativeResult<IProcessQueryHandle> OpenForQuery(int pid)
    {
        if (pid <= 0)
        {
            return NativeResult.Failure<IProcessQueryHandle>(Win32Errors.InvalidParameter);
        }

        var handle = NativeMethods.OpenProcessForQuery((uint)pid);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            return NativeResult.Failure<IProcessQueryHandle>(error);
        }

        return NativeResult.Success<IProcessQueryHandle>(new WindowsProcessQueryHandle(handle, pid, currentUserSid));
    }

    public int? ForegroundProcessId()
    {
        var window = NativeMethods.GetForegroundWindow();
        if (window == 0)
        {
            return null;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out var pid);
        return pid == 0 ? null : (int)pid;
    }

    private static unsafe int LengthOf(char* text, int max)
    {
        var length = 0;
        while (length < max && text[length] != '\0')
        {
            length++;
        }

        return length;
    }

    private static byte[]? ReadOwnUserSid()
    {
        using var own = NativeMethods.OpenProcessForQuery((uint)Environment.ProcessId);
        if (own.IsInvalid)
        {
            return null;
        }

        var user = TokenReader.ReadUserSid(own);
        return user.Ok ? user.Value : null;
    }
}

/// <summary>
/// Handle de consulta limitada. Enquanto existir, o objeto de processo permanece referenciado e o PID não é reutilizado;
/// por isso todas as leituras de um processo usam este mesmo handle (e ProcessIdToSessionId é chamado com ele aberto).
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsProcessQueryHandle(SafeKernelHandle handle, int pid, byte[]? currentUserSid) : IProcessQueryHandle
{
    private const int MaxImagePathChars = 32_768;

    public NativeResult<DateTime> CreationTimeUtc() =>
        NativeMethods.GetProcessTimes(handle, out var creation, out _, out _, out _)
            ? NativeResult.Success(DateTime.FromFileTimeUtc(creation))
            : NativeResult.Failure<DateTime>(Marshal.GetLastPInvokeError());

    public NativeResult<CpuTimes> CpuTimes() =>
        NativeMethods.GetProcessTimes(handle, out _, out _, out var kernel, out var user)
            ? NativeResult.Success(new CpuTimes(kernel, user))
            : NativeResult.Failure<CpuTimes>(Marshal.GetLastPInvokeError());

    public unsafe NativeResult<string> ImagePath()
    {
        for (var capacity = 512; capacity <= MaxImagePathChars; capacity *= 4)
        {
            var buffer = new char[capacity];
            var size = (uint)capacity;
            fixed (char* p = buffer)
            {
                if (NativeMethods.QueryFullProcessImageName(handle, 0, p, ref size))
                {
                    return NativeResult.Success(new string(buffer, 0, (int)size));
                }
            }

            var error = Marshal.GetLastPInvokeError();
            if (error != NativeMethods.ErrorInsufficientBuffer)
            {
                return NativeResult.Failure<string>(error);
            }
        }

        return NativeResult.Failure<string>(NativeMethods.ErrorInsufficientBuffer);
    }

    public NativeResult<int> SessionId() =>
        NativeMethods.ProcessIdToSessionId((uint)pid, out var session)
            ? NativeResult.Success((int)session)
            : NativeResult.Failure<int>(Marshal.GetLastPInvokeError());

    public NativeResult<ProcessOwnerKind> Owner()
    {
        var sid = TokenReader.ReadUserSid(handle);
        if (!sid.Ok)
        {
            return NativeResult.Failure<ProcessOwnerKind>(sid.ErrorCode);
        }

        return NativeResult.Success(TokenReader.Classify(sid.Value!, currentUserSid));
    }

    public NativeResult<bool> IsElevated() => TokenReader.ReadElevation(handle);

    public NativeResult<PriorityClass> Priority()
    {
        var value = NativeMethods.GetPriorityClass(handle);
        if (value == 0)
        {
            return NativeResult.Failure<PriorityClass>(Marshal.GetLastPInvokeError());
        }

        return Enum.IsDefined((PriorityClass)value)
            ? NativeResult.Success((PriorityClass)value)
            : NativeResult.Failure<PriorityClass>(Win32Errors.Unknown);
    }

    public unsafe NativeResult<PowerThrottlingState> PowerThrottling()
    {
        var state = new NativeMethods.ProcessPowerThrottlingState { Version = NativeMethods.ProcessPowerThrottlingCurrentVersion };
        return NativeMethods.GetProcessInformation(handle, NativeMethods.ProcessPowerThrottlingClass, &state, (uint)sizeof(NativeMethods.ProcessPowerThrottlingState))
            ? NativeResult.Success(new PowerThrottlingState(state.ControlMask, state.StateMask))
            : NativeResult.Failure<PowerThrottlingState>(Marshal.GetLastPInvokeError());
    }

    public unsafe NativeResult<ProcessMemory> Memory()
    {
        var counters = new NativeMethods.ProcessMemoryCountersEx { Size = (uint)sizeof(NativeMethods.ProcessMemoryCountersEx) };
        return NativeMethods.GetProcessMemoryInfo(handle, &counters, counters.Size)
            ? NativeResult.Success(new ProcessMemory(counters.WorkingSetSize, counters.PrivateUsage))
            : NativeResult.Failure<ProcessMemory>(Marshal.GetLastPInvokeError());
    }

    public void Dispose() => handle.Dispose();
}

/// <summary>Leitura de token com TOKEN_QUERY. O SID bruto nunca é exposto fora da plataforma nem registrado.</summary>
[SupportedOSPlatform("windows")]
internal static unsafe class TokenReader
{
    public static NativeResult<byte[]> ReadUserSid(SafeKernelHandle process)
    {
        if (!NativeMethods.OpenTokenForQuery(process, out var token))
        {
            var error = Marshal.GetLastPInvokeError();
            token.Dispose();
            return NativeResult.Failure<byte[]>(error);
        }

        using (token)
        {
            _ = NativeMethods.GetTokenInformation(token, NativeMethods.TokenUserClass, null, 0, out var needed);
            if (needed == 0)
            {
                return NativeResult.Failure<byte[]>(Marshal.GetLastPInvokeError());
            }

            var buffer = new byte[needed];
            fixed (byte* p = buffer)
            {
                if (!NativeMethods.GetTokenInformation(token, NativeMethods.TokenUserClass, p, needed, out _))
                {
                    return NativeResult.Failure<byte[]>(Marshal.GetLastPInvokeError());
                }

                // TOKEN_USER { SID_AND_ATTRIBUTES { PSID Sid; DWORD Attributes; } }: o SID aponta para dentro do buffer.
                var sid = *(void**)p;
                var length = NativeMethods.GetLengthSid(sid);
                return NativeResult.Success(new ReadOnlySpan<byte>(sid, (int)length).ToArray());
            }
        }
    }

    public static ProcessOwnerKind Classify(byte[] sid, byte[]? currentUser)
    {
        fixed (byte* s = sid)
        {
            if (NativeMethods.IsWellKnownSid(s, NativeMethods.WinLocalSystemSid)
                || NativeMethods.IsWellKnownSid(s, NativeMethods.WinLocalServiceSid)
                || NativeMethods.IsWellKnownSid(s, NativeMethods.WinNetworkServiceSid))
            {
                return ProcessOwnerKind.System;
            }

            if (currentUser is null)
            {
                return ProcessOwnerKind.Unknown;
            }

            fixed (byte* c = currentUser)
            {
                return NativeMethods.EqualSid(s, c) ? ProcessOwnerKind.CurrentUser : ProcessOwnerKind.OtherUser;
            }
        }
    }

    public static NativeResult<bool> ReadElevation(SafeKernelHandle process)
    {
        if (!NativeMethods.OpenTokenForQuery(process, out var token))
        {
            var error = Marshal.GetLastPInvokeError();
            token.Dispose();
            return NativeResult.Failure<bool>(error);
        }

        using (token)
        {
            uint elevated = 0; // TOKEN_ELEVATION { DWORD TokenIsElevated; }
            return NativeMethods.GetTokenInformation(token, NativeMethods.TokenElevationClass, &elevated, sizeof(uint), out _)
                ? NativeResult.Success(elevated != 0)
                : NativeResult.Failure<bool>(Marshal.GetLastPInvokeError());
        }
    }
}
