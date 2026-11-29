# Changelog

Formato baseado em Keep a Changelog. Versões do projeto seguem `Directory.Build.props`.

## [0.0.1-fase00] — Fase 0, Revisão 01 — 2026-11-29

### Adicionado
- Solução `.NET 10` (`KaguyaGameCore.sln`) com `KGC.Domain`, `KGC.Application`, `KGC.Infrastructure`, `KGC.Cli`,
  `tools/KGC.ReviewPackager`, `tests/KGC.UnitTests`, `tests/KGC.IntegrationTests`.
- Contratos: `ProcessIdentity`, `ProcessSnapshot`, `WindowsPath`, `ActionProposal`, `ActionResult`/`ActionOutcome`,
  `ActionState`, `TelemetrySample`, `SessionState` + `SessionStateTransitions`, `GameProfile`, `JournalRecordStatus`.
- Portas: `IProcessInventory`, `IGameDetector`, `ITelemetryProvider`, `IActionPlanner`, `IActionExecutor`,
  `IRecoveryJournal`, `IPowerPlanAdapter`, `IClock`, `IConsentStore`.
- `DefaultSafetyPolicy` (deny-by-default, precedência do plano mestre) e `ProtectedProcessCatalog`.
- `ManualPathGameDetector`, `DryRunActionPlanner`, `PlanDryRunUseCase`.
- `SystemClock`, `GameProfileJsonReader` (estrito), `FixtureProcessInventory` (somente fixtures sintéticas).
- CLI `kgc doctor` e `kgc plan --dry-run`.
- Adaptador falso `FakeProcessSystem` e testes de contrato do executor.
- Testes de arquitetura (dependências, P/Invoke, portas mutantes, APIs proibidas).
- Empacotador de revisão com allowlist, sanitização, varredura de segredos, manifesto, árvore, diff e verificação.
- Scripts `build`, `test`, `collect-diagnostics`, `export-review` em `.sh` (executados) e `.ps1` (NOT_RUN).
- Documentação: CLAUDE.md, README, ROADMAP, ARCHITECTURE, SAFETY, THREAT_MODEL, API_MATRIX, TEST_PLAN, BENCHMARK_PLAN,
  DEPENDENCIES, ENVIRONMENT_INVENTORY, HYPOTHESES, ADRs 0001–0011.

### Corrigido durante a revisão (antes da entrega)
- Sanitizador de evidências não detectava usuário/máquina seguidos de `_` (formato padrão de nome de relatório do xUnit);
  fronteira de palavra corrigida e teste de regressão adicionado.
- Relatórios de teste com nome padrão `usuário_máquina_…`: scripts passaram a usar nomes fixos; empacotador recusa nomes
  de evidência com dados pessoais.
- Telemetria transitiva do runner de testes desativada explicitamente nos scripts.

### Mutações no sistema operacional
- Nenhuma.
