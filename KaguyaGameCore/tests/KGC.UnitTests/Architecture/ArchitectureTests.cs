using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using KGC.Application.Ports;

namespace KGC.UnitTests.Architecture;

/// <summary>
/// Provas estruturais (Fases 0 e 1): dependências unidirecionais, ausência de P/Invoke fora de KGC.Platform.Windows, ausência de
/// implementações de portas mutantes e ausência de referências a APIs .NET que alteram processos,
/// registro ou serviços nos assemblies do produto.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Category", "Safety")]
public sealed class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(KGC.Domain.Processes.ProcessIdentity).Assembly;
    private static readonly Assembly ApplicationLayer = typeof(IActionExecutor).Assembly;
    private static readonly Assembly Infrastructure = typeof(KGC.Infrastructure.Time.SystemClock).Assembly;
    private static readonly Assembly Cli = typeof(KGC.Cli.KgcCli).Assembly;

    public static TheoryData<string> ProductAssemblies() => [Domain.GetName().Name!, ApplicationLayer.GetName().Name!, Infrastructure.GetName().Name!, Cli.GetName().Name!];

    private static Assembly ByName(string name) => new[] { Domain, ApplicationLayer, Infrastructure, Cli }.Single(a => a.GetName().Name == name);

    private static string[] KgcReferences(Assembly assembly) =>
        [.. assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(n => n.StartsWith("KGC.", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    [Fact]
    public void SomenteAcoesReversiveisSaoRepresentaveis_KGC006()
    {
        // Fechar aplicativos é sugestão informativa, não ação do executor (Plano Mestre v1.1 §4.3).
        Assert.Equal(["SetPowerPlan", "SetProcessEcoQoS", "SetProcessPriority"], Enum.GetNames<KGC.Domain.Actions.ActionKind>().Order(StringComparer.Ordinal));
        Assert.Equal(["CompareAndRestore"], Enum.GetNames<KGC.Domain.Actions.RollbackCapability>());
        Assert.Null(typeof(KGC.Domain.Profiles.GameProfile).GetProperty("AllowAppClose"));
    }

    [Fact]
    public void DependenciasSaoUnidirecionais()
    {
        Assert.Empty(KgcReferences(Domain));
        Assert.Equal(["KGC.Domain"], KgcReferences(ApplicationLayer));
        Assert.DoesNotContain("KGC.Cli", KgcReferences(Infrastructure));
        // Fase 1 (ADR 0013): a CLI é raiz de composição e pode referenciar SOMENTE a plataforma somente leitura.
        Assert.Equal(["KGC.Application", "KGC.Domain", "KGC.Infrastructure", "KGC.Platform.Windows"], KgcReferences(Cli));
    }

    [Theory]
    [MemberData(nameof(ProductAssemblies))]
    public void NenhumAssemblyDoProduto_ContemPInvoke(string assemblyName)
    {
        var pinvokes = ByName(assemblyName).GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            .Select(m => $"{m.DeclaringType}.{m.Name}")
            .ToList();

        Assert.Empty(pinvokes);
    }

    [Theory]
    [MemberData(nameof(ProductAssemblies))]
    public void NenhumAssemblyDoProduto_ImplementaPortaMutante(string assemblyName)
    {
        var implementations = ByName(assemblyName).GetTypes()
            .Where(t => typeof(IActionExecutor).IsAssignableFrom(t) || typeof(IPowerPlanAdapter).IsAssignableFrom(t) || typeof(IRecoveryJournal).IsAssignableFrom(t))
            .Where(t => !t.IsInterface)
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(implementations);
    }

    private static readonly (string Namespace, string Name)[] ForbiddenTypes =
    [
        ("System.Diagnostics", "Process"),
        ("System.Diagnostics", "ProcessStartInfo"),
        ("Microsoft.Win32", "Registry"),
        ("Microsoft.Win32", "RegistryKey"),
        ("System.ServiceProcess", "ServiceController"),
        ("System.Runtime.InteropServices", "Marshal"),
    ];

    [Fact]
    public void NenhumAssemblyDoProduto_ReferenciaApisQueAlteramProcessosRegistroOuServicos()
    {
        var forbidden = ForbiddenTypes.ToHashSet();
        var found = new List<string>();

        foreach (var assembly in new[] { Domain, ApplicationLayer, Infrastructure, Cli })
        {
            using var stream = File.OpenRead(assembly.Location);
            using var pe = new PEReader(stream);
            var reader = pe.GetMetadataReader();
            foreach (var handle in reader.TypeReferences)
            {
                var reference = reader.GetTypeReference(handle);
                var ns = reader.GetString(reference.Namespace);
                var name = reader.GetString(reference.Name);
                if (forbidden.Contains((ns, name)))
                {
                    found.Add($"{assembly.GetName().Name}: {ns}.{name}");
                }
            }
        }

        Assert.Empty(found);
    }
}
