using System.Runtime.Versioning;
using KGC.Application.Inventory;
using KGC.Domain.Processes;
using KGC.Infrastructure.Time;
using KGC.Platform.Windows;

namespace KGC.Cli.Commands;

/// <summary>
/// Raiz de composição do diagnóstico real (Fase 1). Só constrói leitores SOMENTE LEITURA da plataforma; nenhum adaptador
/// mutante existe para ser construído. Chamada apenas sob <c>OperatingSystem.IsWindows()</c>.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsDiagnostics
{
    public const string Source = "windows";

    private WindowsDiagnostics(WindowsProcessNativeReader reader, ProcessInventoryAssembler assembler, IReadOnlyList<PathRoot> roots)
    {
        Reader = reader;
        Assembler = assembler;
        Roots = roots;
    }

    public WindowsProcessNativeReader Reader { get; }

    public ProcessInventoryAssembler Assembler { get; }

    public IReadOnlyList<PathRoot> Roots { get; }

    public static WindowsDiagnostics Create()
    {
        var reader = new WindowsProcessNativeReader();
        var session = reader.CurrentSessionId();
        if (!session.Ok)
        {
            throw new InventoryUnavailableException($"não foi possível ler a sessão atual (erro {session.ErrorCode})");
        }

        var kgcDirectories = new List<WindowsPath>();
        if (WindowsPath.TryParse(AppContext.BaseDirectory.TrimEnd('\\', '/'), out var kgcDir, out _))
        {
            kgcDirectories.Add(kgcDir);
        }

        var windows = Folder(Environment.SpecialFolder.Windows);
        var environment = new ClassificationEnvironment(windows, kgcDirectories, session.Value, reader.CurrentProcessId);
        var assembler = new ProcessInventoryAssembler(reader, new ProcessClassifier(environment), new SystemClock());
        return new WindowsDiagnostics(reader, assembler, BuildRoots(windows, kgcDirectories));
    }

    /// <summary>Identidade verificada do próprio processo (mesmo handle para instante de criação, caminho, sessão e dono).</summary>
    public ProcessIdentity? OwnIdentity()
    {
        var opened = Reader.OpenForQuery(Reader.CurrentProcessId);
        if (!opened.Ok)
        {
            return null;
        }

        using var handle = opened.Value!;
        var created = handle.CreationTimeUtc();
        var session = handle.SessionId();
        var path = handle.ImagePath();
        var owner = handle.Owner();
        if (!created.Ok || !session.Ok)
        {
            return null;
        }

        WindowsPath? exe = path.Ok && WindowsPath.TryParse(path.Value, out var p, out _) ? p : null;
        return new ProcessIdentity(Reader.CurrentProcessId, created.Value, exe, session.Value, owner.Ok ? owner.Value : ProcessOwnerKind.Unknown);
    }

    private static List<PathRoot> BuildRoots(WindowsPath? windows, List<WindowsPath> kgc)
    {
        var roots = new List<PathRoot>();
        void Add(string token, WindowsPath? root)
        {
            if (root is not null)
            {
                roots.Add(new PathRoot(token, root));
            }
        }

        Add("%WINDIR%", windows);
        Add("%PROGRAMFILES%", Folder(Environment.SpecialFolder.ProgramFiles));
        Add("%PROGRAMFILES(X86)%", Folder(Environment.SpecialFolder.ProgramFilesX86));
        Add("%PROGRAMDATA%", Folder(Environment.SpecialFolder.CommonApplicationData));
        Add("%USERPROFILE%", Folder(Environment.SpecialFolder.UserProfile));
        Add("%APPDATA%", Folder(Environment.SpecialFolder.ApplicationData));
        Add("%LOCALAPPDATA%", Folder(Environment.SpecialFolder.LocalApplicationData));
        foreach (var dir in kgc)
        {
            Add("%KGC%", dir);
        }

        return roots;
    }

    private static WindowsPath? Folder(Environment.SpecialFolder folder)
    {
        var raw = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
        return WindowsPath.TryParse(raw, out var path, out _) ? path : null;
    }
}
