using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace KGC.Platform.Windows;

/// <summary>Handle do kernel fechado por CloseHandle (processo, token, snapshot Toolhelp).</summary>
[SupportedOSPlatform("windows")]
internal sealed class SafeKernelHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SafeKernelHandle()
        : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle() => NativeMethods.CloseHandle(handle);
}

/// <summary>Consulta PDH fechada por PdhCloseQuery.</summary>
[SupportedOSPlatform("windows")]
internal sealed class SafePdhQueryHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SafePdhQueryHandle()
        : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle() => NativeMethods.PdhCloseQuery(handle) == 0;
}
