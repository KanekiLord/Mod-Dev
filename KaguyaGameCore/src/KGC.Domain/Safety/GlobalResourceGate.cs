namespace KGC.Domain.Safety;

/// <summary>
/// Portão de um recurso global (por exemplo, plano de energia), KGC-015. A ação só pode ser avaliada quando a coordenação
/// de escrita no alcance real (todas as sessões) foi PROVADA e o proprietário a AUTORIZOU. No escopo atual não existe
/// caminho de configuração que ligue estes sinalizadores: o padrão é desativado e a política nega estruturalmente.
/// </summary>
public sealed record GlobalResourceGate(bool CoordinationProven, bool OwnerAuthorized)
{
    public static GlobalResourceGate Disabled { get; } = new(false, false);
}
