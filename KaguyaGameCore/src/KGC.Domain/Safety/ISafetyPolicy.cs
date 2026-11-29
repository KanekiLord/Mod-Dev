using KGC.Domain.Actions;
using KGC.Domain.Processes;

namespace KGC.Domain.Safety;

/// <summary>
/// Política de segurança: nega por padrão. É avaliada de forma independente do planejador
/// (defesa em profundidade) e precisa ser reavaliada imediatamente antes de cada execução real.
/// </summary>
public interface ISafetyPolicy
{
    /// <param name="proposal">Proposta a avaliar.</param>
    /// <param name="target">Observação atual do processo alvo; nula para ações globais.</param>
    /// <param name="context">Contexto da sessão.</param>
    SafetyDecision Evaluate(ActionProposal proposal, ProcessSnapshot? target, SafetyContext context);
}
