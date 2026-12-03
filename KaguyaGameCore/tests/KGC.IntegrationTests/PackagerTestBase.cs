using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using KGC.ReviewPackager;

namespace KGC.IntegrationTests;

/// <summary>Projeto sintético mínimo em diretório temporário próprio, com auxiliares de git e de leitura do ZIP.</summary>
public abstract class PackagerTestBase : IDisposable
{
    protected static readonly DateTimeOffset Created = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    protected PackagerTestBase()
    {
        Work = Path.Combine(Path.GetTempPath(), "kgc-rev03-" + Guid.NewGuid().ToString("N"));
        Root = Path.Combine(Work, "KaguyaGameCore");
        Evidence = Path.Combine(Work, "evidence");
        Output = Path.Combine(Work, "out");
        Summary = Path.Combine(Root, "docs", "reviews", "Fase_00_Rev_03", "REVIEW_SUMMARY.md");
        foreach (var file in new[] { "KaguyaGameCore.sln", "global.json", "Directory.Packages.props", "CLAUDE.md", "README.md", ".gitignore" })
        {
            Write(Path.Combine(Root, file), "conteúdo de " + file);
        }

        Write(Path.Combine(Root, "Directory.Build.props"), "<Project><PropertyGroup><Version>0.0.3</Version></PropertyGroup></Project>");
        Write(Path.Combine(Root, "src", "A.cs"), "namespace A;");
        Write(Path.Combine(Root, "tests", "T.cs"), "namespace T;");
        Write(Path.Combine(Root, "tools", "P.cs"), "namespace P;");
        Write(Path.Combine(Root, "docs", "ROADMAP.md"), "# Roadmap");
        Write(Path.Combine(Root, "scripts", "build.sh"), "dotnet build");
        Write(Summary, "# Resumo da revisão 03");
        Directory.CreateDirectory(Evidence);
    }

    protected string Work { get; }

    protected string Root { get; }

    protected string Evidence { get; }

    protected string Output { get; }

    protected string Summary { get; }

    protected const string PackageName = "KGC_Fase_00_Rev_03";

    public void Dispose()
    {
        try
        {
            Directory.Delete(Work, recursive: true);
        }
        catch (IOException)
        {
        }

        GC.SuppressFinalize(this);
    }

    protected static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    protected PackagerOptions Options(string? git = null, string? baseCommit = null) => new()
    {
        ProjectRoot = Root,
        Phase = "00",
        Revision = "03",
        OutputDirectory = Output,
        EvidenceDirectory = Evidence,
        SummaryFile = Summary,
        GitExecutable = git,
        BaseCommit = baseCommit,
        CreatedUtc = Created,
    };

    protected EvidenceSanitizer Sanitizer() => new(Root, Work, "/home/pessoa-rev03", "pessoarev03", "MAQUINA-REV03", null);

    protected static Dictionary<string, byte[]> ReadZip(string zip)
    {
        using var archive = ZipFile.OpenRead(zip);
        return archive.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var s = e.Open();
            using var m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        });
    }

    protected static string Entry(Dictionary<string, byte[]> zip, string relative) => Encoding.UTF8.GetString(zip[$"{PackageName}/{relative}"]);

    /// <summary>Arquivos do destino, exceto a trava de coordenação (não é artefato de revisão; KGC-021).</summary>
    protected string[] OutputFiles() => Directory.Exists(Output)
        ? [.. Directory.GetFiles(Output).Select(Path.GetFileName).OfType<string>().Where(n => n != Publication.LockFileName).Order(StringComparer.Ordinal)]
        : [];

    protected void AssertNoArtifacts() => Assert.Empty(OutputFiles());

    /// <summary>Verifica que nenhum byte do ZIP nem as mensagens contêm o valor sentinela.</summary>
    protected static void AssertValueAbsent(PackageResult result, string sentinel)
    {
        Assert.All(result.Errors, e => Assert.DoesNotContain(sentinel, e, StringComparison.Ordinal));
        if (result.ZipPath is not null)
        {
            foreach (var (name, bytes) in ReadZip(result.ZipPath))
            {
                Assert.DoesNotContain(sentinel, name + Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
            }
        }
    }

    protected static void SkipWithoutSymlinks(Action create)
    {
        try
        {
            create();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            Assert.Skip($"links simbólicos indisponíveis neste ambiente: {ex.GetType().Name}");
        }
    }

    protected bool Git(params string[] args) => RunGit(args).Code == 0;

    protected string GitOutput(params string[] args) => RunGit(args).Out.Trim();

    protected void InitGitOrSkip()
    {
        if (!Git("init", "-q"))
        {
            Assert.Skip("git indisponível neste ambiente.");
        }
    }

    protected void Commit(string message)
    {
        Assert.True(Git("add", "-A"));
        Assert.True(Git("-c", "user.name=kgc-teste", "-c", "user.email=kgc-teste@invalid", "-c", "core.symlinks=true", "commit", "-q", "-m", message));
    }

    private (int Code, string Out) RunGit(string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo("git") { WorkingDirectory = Root, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args)
            {
                psi.ArgumentList.Add(a);
            }

            using var p = Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, output);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return (-1, string.Empty);
        }
    }
}
