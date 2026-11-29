using System.Collections.Frozen;
using KGC.Domain.Processes;

namespace KGC.Domain.Safety;

/// <summary>
/// Catálogo de nomes protegidos. NÃO é exaustivo e não substitui a categoria verificada pela
/// plataforma: serve apenas como camada adicional de negação. Um nome ausente daqui não
/// torna um processo elegível para ações.
/// </summary>
public static class ProtectedProcessCatalog
{
    private static readonly FrozenDictionary<string, ProcessCategory> Names = new Dictionary<string, ProcessCategory>(StringComparer.Ordinal)
    {
        // Núcleo do sistema e sessão de login
        ["system"] = ProcessCategory.CriticalSystem,
        ["idle"] = ProcessCategory.CriticalSystem,
        ["registry"] = ProcessCategory.CriticalSystem,
        ["memory compression"] = ProcessCategory.CriticalSystem,
        ["secure system"] = ProcessCategory.CriticalSystem,
        ["smss"] = ProcessCategory.CriticalSystem,
        ["csrss"] = ProcessCategory.CriticalSystem,
        ["wininit"] = ProcessCategory.CriticalSystem,
        ["winlogon"] = ProcessCategory.CriticalSystem,
        ["services"] = ProcessCategory.CriticalSystem,
        ["lsass"] = ProcessCategory.CriticalSystem,
        ["lsaiso"] = ProcessCategory.CriticalSystem,
        ["svchost"] = ProcessCategory.SystemService,
        ["dwm"] = ProcessCategory.CriticalSystem,
        ["fontdrvhost"] = ProcessCategory.CriticalSystem,
        ["logonui"] = ProcessCategory.CriticalSystem,
        ["userinit"] = ProcessCategory.CriticalSystem,
        ["sihost"] = ProcessCategory.CriticalSystem,
        ["explorer"] = ProcessCategory.CriticalSystem,
        ["conhost"] = ProcessCategory.SystemService,
        ["dllhost"] = ProcessCategory.SystemService,
        ["taskhostw"] = ProcessCategory.SystemService,
        ["runtimebroker"] = ProcessCategory.SystemService,
        ["spoolsv"] = ProcessCategory.SystemService,
        ["wmiprvse"] = ProcessCategory.SystemService,
        ["taskmgr"] = ProcessCategory.SystemService,

        // Segurança, atualização e criptografia
        ["msmpeng"] = ProcessCategory.Security,
        ["mpdefendercoreservice"] = ProcessCategory.Security,
        ["nissrv"] = ProcessCategory.Security,
        ["mssense"] = ProcessCategory.Security,
        ["securityhealthservice"] = ProcessCategory.Security,
        ["securityhealthsystray"] = ProcessCategory.Security,
        ["smartscreen"] = ProcessCategory.Security,
        ["wuauclt"] = ProcessCategory.Security,
        ["usoclient"] = ProcessCategory.Security,
        ["mousocoreworker"] = ProcessCategory.Security,
        ["trustedinstaller"] = ProcessCategory.Security,
        ["tiworker"] = ProcessCategory.Security,
        ["msiexec"] = ProcessCategory.Security,
        ["consent"] = ProcessCategory.Security,

        // Áudio
        ["audiodg"] = ProcessCategory.Audio,

        // Entrada e acessibilidade
        ["ctfmon"] = ProcessCategory.Input,
        ["textinputhost"] = ProcessCategory.Input,
        ["tabtip"] = ProcessCategory.Input,
        ["narrator"] = ProcessCategory.Accessibility,
        ["magnify"] = ProcessCategory.Accessibility,
        ["osk"] = ProcessCategory.Accessibility,
        ["atbroker"] = ProcessCategory.Accessibility,

        // Anti-cheat conhecidos (lista parcial; a categoria verificada tem precedência)
        ["easyanticheat"] = ProcessCategory.AntiCheat,
        ["easyanticheat_eos"] = ProcessCategory.AntiCheat,
        ["beservice"] = ProcessCategory.AntiCheat,
        ["vgc"] = ProcessCategory.AntiCheat,
        ["vgtray"] = ProcessCategory.AntiCheat,
        ["faceitservice"] = ProcessCategory.AntiCheat,
        ["faceit"] = ProcessCategory.AntiCheat,
        ["gameguard"] = ProcessCategory.AntiCheat,

        // Componentes do próprio KGC
        ["kgc"] = ProcessCategory.KgcComponent,
        ["kgc.cli"] = ProcessCategory.KgcComponent,
        ["kgc.agent"] = ProcessCategory.KgcComponent,
        ["kgc.recovery"] = ProcessCategory.KgcComponent,
        ["kgc.desktop"] = ProcessCategory.KgcComponent,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Retorna a categoria protegida associada ao nome, se houver.</summary>
    public static bool TryGetProtectedCategory(string imageName, out ProcessCategory category) =>
        Names.TryGetValue(ProcessNames.Normalize(imageName), out category);

    public static IEnumerable<string> AllNames => Names.Keys;
}
