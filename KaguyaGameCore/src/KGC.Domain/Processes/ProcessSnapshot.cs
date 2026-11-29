namespace KGC.Domain.Processes;

/// <summary>Observação somente leitura de um processo em um instante.</summary>
/// <param name="Identity">Identidade verificável da instância.</param>
/// <param name="ImageName">Nome da imagem informado pelo sistema (pode não ser confiável).</param>
/// <param name="Access">Acesso obtido sem elevação.</param>
/// <param name="IsElevated">Se o processo está elevado; nulo quando não foi possível determinar.</param>
/// <param name="Priority">Classe de prioridade lida; nula quando não legível.</param>
/// <param name="PowerThrottling">Máscaras de ProcessPowerThrottling lidas; nulas quando não legíveis.</param>
/// <param name="VerifiedCategory">Categoria verificada pela plataforma.</param>
/// <param name="ParentPid">PID do pai informado pelo sistema (não verificado; PIDs são reutilizados).</param>
public sealed record ProcessSnapshot(
    ProcessIdentity Identity,
    string ImageName,
    ProcessAccess Access,
    bool? IsElevated,
    PriorityClass? Priority,
    Actions.PowerThrottlingState? PowerThrottling,
    ProcessCategory VerifiedCategory,
    int? ParentPid = null)
{
    /// <summary>Nome normalizado (minúsculo, sem diretório e sem ".exe").</summary>
    public string NormalizedName => ProcessNames.Normalize(ImageName);
}
