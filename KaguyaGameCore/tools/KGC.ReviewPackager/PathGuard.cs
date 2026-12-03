using System.Runtime.InteropServices;

namespace KGC.ReviewPackager;

/// <summary>Tipo de ponto de redirecionamento de um item do sistema de arquivos.</summary>
public enum ReparseKind
{
    None,

    /// <summary>Link simbólico (Unix ou IO_REPARSE_TAG_SYMLINK no Windows).</summary>
    SymbolicLink,

    /// <summary>Junction/ponto de montagem nativo do Windows (IO_REPARSE_TAG_MOUNT_POINT).</summary>
    Junction,

    /// <summary>Outro reparse point do Windows (por exemplo, arquivos sob demanda de nuvem, deduplicação).</summary>
    OtherReparsePoint,
}

/// <summary>
/// Verificação de links e reparse points (KGC-009). A política é a mesma para todos os tipos: nunca seguir, recusar
/// raízes (projeto, evidências, destino) cujo próprio caminho ou qualquer ancestral seja vinculado, e excluir itens
/// vinculados dentro das árvores. A classificação serve ao relatório: junctions nativas são identificadas separadamente
/// pela marca do reparse point (FindFirstFileW, dwReserved0) — caminho de código exclusivo do Windows, NOT_RUN no ambiente
/// Linux da Fase 0.
/// </summary>
public static class PathGuard
{
    private const uint IoReparseTagMountPoint = 0xA0000003;
    private const uint IoReparseTagSymlink = 0xA000000C;

    public static ReparseKind Classify(FileSystemInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        info.Refresh();
        if (!info.Exists && info.LinkTarget is null)
        {
            return ReparseKind.None;
        }

        var isReparse = info.Attributes.HasFlag(FileAttributes.ReparsePoint);
        if (!isReparse && info.LinkTarget is null)
        {
            return ReparseKind.None;
        }

        if (OperatingSystem.IsWindows())
        {
            return NativeMethods.TryGetReparseTag(info.FullName, out var tag)
                ? tag switch
                {
                    IoReparseTagSymlink => ReparseKind.SymbolicLink,
                    IoReparseTagMountPoint => ReparseKind.Junction,
                    _ => ReparseKind.OtherReparsePoint,
                }
                : ReparseKind.OtherReparsePoint;
        }

        return info.LinkTarget is not null ? ReparseKind.SymbolicLink : ReparseKind.OtherReparsePoint;
    }

    public static string Describe(ReparseKind kind) => kind switch
    {
        ReparseKind.SymbolicLink => "link simbólico",
        ReparseKind.Junction => "junction nativa do Windows",
        ReparseKind.OtherReparsePoint => "reparse point",
        _ => "item comum",
    };

    /// <summary>
    /// Primeiro componente vinculado do caminho absoluto (o próprio caminho ou qualquer ancestral existente), ou nulo.
    /// Raízes vinculadas são recusadas: informe o caminho canônico.
    /// </summary>
    public static (string Component, ReparseKind Kind)? FindLinkedComponent(string fullPath)
    {
        var current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(fullPath));
        var chain = new List<string>();
        while (!string.IsNullOrEmpty(current))
        {
            chain.Add(current);
            var parent = Path.GetDirectoryName(current);
            if (parent is null || parent == current)
            {
                break;
            }

            current = parent;
        }

        chain.Reverse(); // da raiz do sistema de arquivos até o alvo
        foreach (var component in chain)
        {
            FileSystemInfo info = Directory.Exists(component) ? new DirectoryInfo(component) : new FileInfo(component);
            var kind = Classify(info);
            if (kind != ReparseKind.None)
            {
                return (component, kind);
            }
        }

        return null;
    }

    private static class NativeMethods
    {
        private static readonly IntPtr InvalidHandle = new(-1);

        public static bool TryGetReparseTag(string path, out uint tag)
        {
            tag = 0;
            var handle = FindFirstFileW(Path.TrimEndingDirectorySeparator(path), out var data);
            if (handle == InvalidHandle)
            {
                return false;
            }

            FindClose(handle);
            if ((data.FileAttributes & (uint)FileAttributes.ReparsePoint) == 0)
            {
                return false;
            }

            tag = data.Reserved0;
            return true;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr FindFirstFileW(string fileName, out Win32FindData findData);

        [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindClose(IntPtr findFile);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Win32FindData
        {
            public uint FileAttributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
            public uint FileSizeHigh;
            public uint FileSizeLow;
            public uint Reserved0;
            public uint Reserved1;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string FileName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public string AlternateFileName;
        }
    }
}
