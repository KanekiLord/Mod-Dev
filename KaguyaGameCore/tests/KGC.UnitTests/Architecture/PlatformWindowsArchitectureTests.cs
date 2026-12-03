using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KGC.Application.Ports;
using KGC.Platform.Windows;

namespace KGC.UnitTests.Architecture;

/// <summary>
/// Provas estruturais da Fase 1 (ADR 0013): KGC.Platform.Windows é o ÚNICO assembly com P/Invoke; só declara entradas
/// da allowlist somente leitura; abre processos apenas com PROCESS_QUERY_LIMITED_INFORMATION e tokens apenas com
/// TOKEN_QUERY; não implementa portas mutantes; e as estruturas nativas têm o tamanho documentado do Windows x64.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Category", "Safety")]
public sealed class PlatformWindowsArchitectureTests
{
    private static readonly Assembly Platform = typeof(WindowsProcessNativeReader).Assembly;

    /// <summary>Allowlist somente leitura (docs/API_MATRIX.md). Acrescentar entrada exige ADR e revisão.</summary>
    private static readonly string[] AllowedEntryPoints =
    [
        "advapi32.dll!EqualSid",
        "advapi32.dll!GetLengthSid",
        "advapi32.dll!GetTokenInformation",
        "advapi32.dll!IsWellKnownSid",
        "advapi32.dll!OpenProcessToken",
        "kernel32.dll!CloseHandle",
        "kernel32.dll!CreateToolhelp32Snapshot",
        "kernel32.dll!GetActiveProcessorCount",
        "kernel32.dll!GetPriorityClass",
        "kernel32.dll!GetProcessInformation",
        "kernel32.dll!GetProcessTimes",
        "kernel32.dll!GetSystemTimes",
        "kernel32.dll!GlobalMemoryStatusEx",
        "kernel32.dll!K32GetPerformanceInfo",
        "kernel32.dll!K32GetProcessMemoryInfo",
        "kernel32.dll!OpenProcess",
        "kernel32.dll!Process32FirstW",
        "kernel32.dll!Process32NextW",
        "kernel32.dll!ProcessIdToSessionId",
        "kernel32.dll!QueryFullProcessImageNameW",
        "pdh.dll!PdhAddEnglishCounterW",
        "pdh.dll!PdhCloseQuery",
        "pdh.dll!PdhCollectQueryData",
        "pdh.dll!PdhGetFormattedCounterArrayW",
        "pdh.dll!PdhGetFormattedCounterValue",
        "pdh.dll!PdhOpenQueryW",
        "user32.dll!GetForegroundWindow",
        "user32.dll!GetWindowThreadProcessId",
    ];

    private static List<(MethodInfo Method, DllImportAttribute Import)> PInvokes() =>
        [.. Platform.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            .Select(m => (m, m.GetCustomAttribute<DllImportAttribute>()!))];

    [Fact]
    public void SomenteEntradasDaAllowlistSomenteLeitura_SaoDeclaradas()
    {
        var declared = PInvokes().Select(p => $"{p.Import.Value.ToLowerInvariant()}!{p.Import.EntryPoint}").Distinct().Order(StringComparer.Ordinal).ToArray();

        Assert.NotEmpty(declared);
        Assert.Empty(declared.Except(AllowedEntryPoints, StringComparer.Ordinal));
    }

    [Fact]
    public void ApisMutantesConhecidas_NaoSaoDeclaradas()
    {
        string[] mutating =
        [
            "SetPriorityClass", "SetProcessInformation", "TerminateProcess", "SetProcessAffinityMask", "SetProcessWorkingSetSize",
            "SetProcessWorkingSetSizeEx", "EmptyWorkingSet", "NtSuspendProcess", "NtResumeProcess", "SuspendThread", "ResumeThread",
            "PowerSetActiveScheme", "PowerWriteACValueIndex", "PowerWriteDCValueIndex", "RegSetValueExW", "RegCreateKeyExW",
            "RegDeleteValueW", "ChangeServiceConfigW", "ControlService", "CreateRemoteThread", "WriteProcessMemory",
            "VirtualAllocEx", "AdjustTokenPrivileges", "SetThreadPriority", "DebugActiveProcess", "NtSetInformationProcess",
        ];
        var entries = PInvokes().Select(p => p.Import.EntryPoint ?? p.Method.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.All(mutating, name => Assert.DoesNotContain(name, entries));
    }

    [Fact]
    public void DireitosDeAcesso_SaoSomenteConsultaLimitadaETokenQuery()
    {
        Assert.Equal([0x1000u], Enum.GetValues<ProcessAccessRights>().Select(v => (uint)v));
        Assert.Equal([0x0008u], Enum.GetValues<TokenAccessRights>().Select(v => (uint)v));
    }

    [Theory]
    [InlineData("OpenProcess", "OpenProcessForQuery", 0x1000L)]
    [InlineData("OpenProcessToken", "OpenTokenForQuery", 0x0008L)]
    public void AberturaDeProcessoEToken_SoPeloPontoUnicoComDireitoFixo(string wrapper, string onlyCaller, long access)
    {
        var call = Assert.Single(IlCallScanner.Scan(Platform), c => c.Callee.DeclaringType == typeof(NativeMethods) && c.Callee.Name == wrapper);
        Assert.Equal(onlyCaller, call.Caller.Name);
        Assert.Equal(typeof(NativeMethods), call.Caller.DeclaringType);
        Assert.Equal(access, call.PrecedingConstants[0]);

        var import = Assert.Single(typeof(NativeMethods).GetMethods(BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public), m => m.Name == wrapper);
        Assert.True(import.IsPrivate, $"{wrapper} deve ser privado: o acesso só pode ser escolhido pelo ponto único.");
    }

    [Fact]
    public void DependenciasDaPlataforma_SaoUnidirecionais()
    {
        var references = Platform.GetReferencedAssemblies().Select(a => a.Name!).Where(n => n.StartsWith("KGC.", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
        Assert.Equal(["KGC.Application", "KGC.Domain"], references);

        foreach (var layer in new[] { typeof(KGC.Domain.Processes.ProcessIdentity).Assembly, typeof(IActionExecutor).Assembly, typeof(KGC.Infrastructure.Time.SystemClock).Assembly })
        {
            Assert.DoesNotContain(layer.GetReferencedAssemblies(), a => a.Name == Platform.GetName().Name);
        }
    }

    [Fact]
    public void Plataforma_NaoImplementaPortaMutante()
    {
        var implementations = Platform.GetTypes()
            .Where(t => !t.IsInterface && (typeof(IActionExecutor).IsAssignableFrom(t) || typeof(IPowerPlanAdapter).IsAssignableFrom(t) || typeof(IRecoveryJournal).IsAssignableFrom(t)))
            .ToList();

        Assert.Empty(implementations);
    }

    [Fact]
    public void Plataforma_NaoReferenciaApisGerenciadasQueAlteramProcessosRegistroOuServicos()
    {
        (string, string)[] forbidden =
        [
            ("System.Diagnostics", "Process"),
            ("System.Diagnostics", "ProcessStartInfo"),
            ("Microsoft.Win32", "Registry"),
            ("Microsoft.Win32", "RegistryKey"),
            ("System.ServiceProcess", "ServiceController"),
        ];
        using var stream = File.OpenRead(Platform.Location);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        var found = reader.TypeReferences
            .Select(h => reader.GetTypeReference(h))
            .Select(r => (reader.GetString(r.Namespace), reader.GetString(r.Name)))
            .Where(forbidden.Contains)
            .ToList();

        Assert.Empty(found);
    }

    [Fact]
    public void ClassesNativasPublicas_ExigemWindows()
    {
        foreach (var type in new[] { typeof(WindowsProcessNativeReader), typeof(WindowsSystemTelemetryProvider) })
        {
            Assert.Contains(type.GetCustomAttributes<System.Runtime.Versioning.SupportedOSPlatformAttribute>(), a => a.PlatformName == "windows");
        }
    }

    /// <summary>Tamanhos documentados das estruturas Win32 em x64 (layout sequencial; mesmo cálculo em qualquer SO).</summary>
    [Fact]
    public void EstruturasNativas_TemTamanhoDoWindowsX64()
    {
        Assert.SkipUnless(IntPtr.Size == 8, "verificação de layout definida para processos de 64 bits");

        // Só calcula o layout gerenciado (sequencial); nenhuma chamada nativa ocorre, por isso vale em qualquer SO.
#pragma warning disable CA1416
        Assert.Equal(568, Unsafe.SizeOf<NativeMethods.ProcessEntry32W>());
        Assert.Equal(64, Unsafe.SizeOf<NativeMethods.MemoryStatusEx>());
        Assert.Equal(80, Unsafe.SizeOf<NativeMethods.ProcessMemoryCountersEx>());
        Assert.Equal(104, Unsafe.SizeOf<NativeMethods.PerformanceInformation>());
        Assert.Equal(12, Unsafe.SizeOf<NativeMethods.ProcessPowerThrottlingState>());
        Assert.Equal(16, Unsafe.SizeOf<NativeMethods.PdhFmtCounterValue>());
        Assert.Equal(24, Unsafe.SizeOf<NativeMethods.PdhFmtCounterValueItem>());
#pragma warning restore CA1416
    }
}
