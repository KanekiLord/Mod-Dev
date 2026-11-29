namespace KGC.Application.Ports;

/// <summary>Plano de energia existente na máquina.</summary>
public sealed record PowerScheme(Guid SchemeGuid, string FriendlyName);

/// <summary>
/// Porta de plano de energia (PowerGetActiveScheme/PowerSetActiveScheme). Contém operação MUTANTE;
/// implementação real somente na Fase 3, com autorização separada para teste real.
/// </summary>
public interface IPowerPlanAdapter
{
    ValueTask<IReadOnlyList<PowerScheme>> ListSchemesAsync(CancellationToken cancellationToken);

    ValueTask<Guid?> ReadActiveSchemeAsync(CancellationToken cancellationToken);

    /// <summary>Ativa <paramref name="desired"/> somente se o ativo ainda for <paramref name="expectedCurrent"/>; confirma por read-back.</summary>
    ValueTask<bool> SetActiveSchemeAsync(Guid expectedCurrent, Guid desired, CancellationToken cancellationToken);
}
