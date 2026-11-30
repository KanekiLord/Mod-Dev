# ADR 0003 — Camadas, portas e contratos

**Status:** Proposto · **Data:** 2026-11-29

## Contexto
§3: separar domínio das APIs Windows; a UI jamais chama API de mutação; adaptador falso para testes; dependências
unidirecionais; Recovery executa rollback sem UI e sem motor adaptativo. §3.1 sugere contratos mínimos.

## Decisão
- `KGC.Domain`: tipos de valor, invariantes e **política de segurança pura** (`ISafetyPolicy`, `DefaultSafetyPolicy`).
  A política fica no Domain porque é regra de negócio sem I/O e precisa ser reutilizada por Recovery/Agent.
- `KGC.Application`: portas com I/O (`IProcessInventory`, `IGameDetector`, `ITelemetryProvider`, `IActionPlanner`,
  `IActionExecutor`, `IRecoveryJournal`, `IPowerPlanAdapter`, `IClock`, `IConsentStore`), detector e planejador.
- `KGC.Infrastructure`: implementações sem API mutante do Windows. `KGC.Platform.Windows`: P/Invoke (Fase 1+).
- Testes de arquitetura protegem as regras (dependências, ausência de P/Invoke, de portas mutantes e de APIs proibidas).
- Contratos: `ProcessIdentity` usa instante de criação UTC com precisão de 100 ns, `IsSameInstanceAs` para correlação e `VerifyForAuthorization` para autorização (Rev 02, KGC-003); `TelemetrySample`
  tem um valor por métrica (H-15); `ActionState` é hierarquia fechada (`PriorityState`, `PowerThrottlingState`,
  `PowerPlanState`, `UnknownState`); estado desconhecido nunca é aplicável.
- JSON de entrada é **estrito**: campos desconhecidos rejeitados, enums só como texto, sem comentários/vírgulas finais,
  limites de tamanho e profundidade. Fixtures precisam declarar `"synthetic": true`.

## Alternativas
`ISafetyPolicy` na Application (sugestão do plano): rejeitado por acoplar regra pura à camada de orquestração.
Contêiner de DI: desnecessário com poucos serviços; composição manual na CLI.

## Consequências
Novas portas mutantes exigem atualização dos testes de arquitetura (lista permitida por fase).
