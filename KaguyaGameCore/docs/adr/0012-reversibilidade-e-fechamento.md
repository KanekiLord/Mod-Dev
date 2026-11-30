# ADR 0012 — Somente ações reversíveis; fechamento de aplicativos como sugestão

**Status:** Proposto (Rev 02 — KGC-006) · **Data:** 2026-11-30
**Referência:** Plano Mestre v1.1 §§2, 4.3, 6, 12

## Contexto
A Rev 01 mantinha `ActionKind.CloseApplication`, `RollbackCapability.NotReversible` e o campo de perfil `allowAppClose`,
ainda que a política negasse a ação. Fechar um aplicativo pode perder estado que nenhuma restauração recupera, o que
contradiz a garantia transversal de reversibilidade.

## Decisão
- O executor é limitado a ações **reversíveis**: `SetProcessPriority`, `SetProcessEcoQoS`, `SetPowerPlan` (este ainda
  desativado, ADR 0005 D-02). `CloseApplication` e `NotReversible` foram **removidos** dos tipos: uma proposta de fechamento
  não é representável. Um teste de arquitetura fixa a lista.
- `allowAppClose` saiu do schema do perfil; por ser propriedade desconhecida, perfis que o contenham são rejeitados.
- Fechar aplicativos passa a ser **sugestão informativa**: o KGC pode indicar que o usuário feche um aplicativo por conta
  própria (Fases 5–6, telas de Otimização/Processos), sem botão que encerre processos.
- Pausas de sincronização (modo Extremo) só com integração documentada do aplicativo, consentimento e retorno verificável
  ao estado anterior; até existir tal integração, também são sugestão.
- Qualquer exceção (por exemplo, fechamento cooperativo com diálogo de salvamento) exige **decisão expressa do
  proprietário** e revisão da especificação antes de entrar no executor (D-03).

## Classificação das ações

| Ação | Reversível? | Situação |
|---|---|---|
| Prioridade AboveNormal (jogo) / BelowNormal (segundo plano) | Sim, com as garantias do ADR 0005 | Fase 3, após gate |
| EcoQoS (somente o bit de execução) | Sim, idem | Fase 3, após gate |
| Plano de energia existente | Sim, recurso global | Desativado até prova de exclusão (D-02) |
| Fechar aplicativo | **Não** | Sugestão informativa |
| Pausar sincronização/download | Depende de integração | Sugestão até integração verificável |
| Afinidade/CPU sets, prioridade de memória | Experimental | Fora do MVP |

## Consequências
O contrato JSON de perfil mudou sem aumentar `schemaVersion` porque nenhum perfil foi distribuído (pré-lançamento);
registrado no CHANGELOG. Modos Extremo/Console não ganham ações destrutivas.
