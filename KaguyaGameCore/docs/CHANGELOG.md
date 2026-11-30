# Changelog

Formato baseado em Keep a Changelog. Versões do projeto seguem `Directory.Build.props`.

## [0.0.2-fase00] — Fase 0, Revisão 02 — 2026-11-30

Correções do parecer da Kaguya sobre a Rev 01 (REPROVADA). Rastreabilidade por achado em
`docs/reviews/Fase_00_Rev_02/RASTREABILIDADE.md`.

### Segurança e domínio
- KGC-003: `ProcessIdentity.VerifyForAuthorization` (identidade estrita) separada de `IsSameInstanceAs` (correlação);
  política exige classificação positiva (`UserApplication`), estado anterior igual ao snapshot tipado, transições exatas
  (Normal → AboveNormal/BelowNormal; EcoQoS só liga o bit de execução). Novos motivos: `RequiredAttributeMissing`,
  `IdentityContextMismatch`, `CategoryNotVerified`, `ObservedStateMismatch`, `UnauthorizedStateTransition`, `NoConfirmedSession`.
- KGC-008: sem sessão de jogo confirmada, o planejador só produz `InformationalOnly`; `ActionPlan.SessionConfirmed`;
  política nega ações de segundo plano e de energia sem jogo confirmado.
- KGC-006: removidos `ActionKind.CloseApplication`, `RollbackCapability.NotReversible` e o campo de perfil `allowAppClose`
  (agora rejeitado como propriedade desconhecida). ADR 0012.

### CLI
- `kgc plan --json` passou para `schemaVersion: 2` (`sessionConfirmed`, `summary.informationalOnly`).
- `kgc doctor` lista o plano de energia como desativado até D-02 e o fechamento de aplicativos como não suportado.

### Empacotador de revisão
- KGC-001: critérios de privacidade/segredo em nomes, resumo, diff (inclusive linhas removidas), lista de alterações,
  evidências, exclusões e mensagens; diff restrito à allowlist e excluído com justificativa quando não validável; resumo
  obrigatoriamente em `docs/reviews/`; imagens excluídas; raiz, evidências e resumo vinculados recusados; segredos nunca
  ecoados.
- KGC-002: `StructuredRedactor` (XML/JSON com parser e serializador, DTD proibida), validação pós-redação, conferência JUnit
  × CTRF, remoção de BOM UTF-8.
- KGC-007: limites agregados de arquivos e bytes aplicados antes da leitura, SHA-256 por stream, `.zip` e `.sha256` como
  parciais verificados, limpeza garantida; ZIP reproduzível para mesmas entradas e `createdUtc`.

### Documentação
- ADR 0005 reescrito (titularidade, tabela de reconciliação R1–R17, garantias por API, limites de armazenamento, âncora
  contra perda de sufixo, matriz de exclusão por recurso, transferência Agent → Recovery, referências, perfis conflitantes).
- ADRs 0003, 0004, 0006, 0009 revisados; ADR 0012 novo. SAFETY, THREAT_MODEL (T21–T27), TEST_PLAN (REC-*/CON-*),
  ARCHITECTURE, API_MATRIX, BENCHMARK_PLAN (orçamento por recurso), ROADMAP, CLAUDE.md, HYPOTHESES (H-19–H-22).
- Parecer da Rev 01 arquivado literalmente; decisões técnicas e do proprietário registradas separadamente; Plano Mestre
  v1.1 copiado em `docs/spec/`.

### Mutações no sistema operacional
- Nenhuma.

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
