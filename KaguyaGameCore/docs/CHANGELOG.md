# Changelog

Formato baseado em Keep a Changelog. Versões do projeto seguem `Directory.Build.props`.

## [0.1.0-fase01] — Fase 1, Revisão 01 — 2026-12-03

Diagnóstico somente leitura (Plano Mestre v1.2 §15) e ressalvas KGC-016…021 do parecer da Fase 00 Rev 03.
Rastreabilidade em `docs/reviews/Fase_01_Rev_01/RASTREABILIDADE.md`.

### Plataforma (novo: `KGC.Platform.Windows`, ADR 0013)
- `WindowsProcessNativeReader`: Toolhelp32, `OpenProcess` só com `PROCESS_QUERY_LIMITED_INFORMATION`, leituras pelo mesmo
  handle (criação, caminho, sessão, dono por `TOKEN_QUERY` sem armazenar SID, elevação, prioridade, EcoQoS, CPU, memória),
  primeiro plano, processadores lógicos ativos.
- `WindowsSystemTelemetryProvider`: `GetSystemTimes`, `GlobalMemoryStatusEx`, `K32GetPerformanceInfo`, PDH em inglês
  (núcleos, discos físicos, paginação, frequência).

### Aplicação e domínio
- `IProcessNativeReader`/`IProcessQueryHandle`, `ProcessClassifier` (ADR 0014), `ProcessInventoryAssembler`,
  `NativeProcessInventory`, `PathPrivacy`, `CpuMath`, `ProcessCpuUsage`, `SystemMetrics`.
- `WindowsPath.IsUnder`; `MetricUnit.CountPerSecond` e `MetricUnit.Ratio`.
- Defeito evitado pelo invariante do domínio: `% Processor Performance` passa de 100 com turbo; publicado como razão.

### CLI
- Novos: `kgc inventory [--json] [--cpu-interval-ms]`, `kgc sensors [--json] [--interval-ms]`,
  `kgc plan --dry-run --live`. `doctor` com `schemaVersion` 2 (sondagens, escopo do interop, elevação real no Windows).
- Código de saída 3 (plataforma sem suporte) e 4 (leitura indisponível).

### Testes
- `PlatformWindowsArchitectureTests` (allowlist, APIs mutantes, direitos no IL, layout), `IlCallScanner`, testes de
  inventário, classificação, CPU, sensores, privacidade, contrato JSON e cadeia inventário → detecção → planejador.
- `WindowsReadOnlyTests` (opt-in, NOT_RUN fora do Windows) e `scripts/test-windows-readonly.ps1`.

### Ressalvas da Fase 00 Rev 03 (commit `bd2184d`)
- KGC-016 hash dos bytes brutos das evidências; KGC-017 enumeração limitada durante a leitura; KGC-018 suíte toda ignorada
  ⇒ INCONCLUSIVE, CTRF malformado vira erro, suítes duplicadas inválidas; KGC-019 planejador revalida qualquer detector;
  KGC-020 ADR 0005 (ordem do `NotApplied`, falha da thread escritora no .NET); KGC-021 trava de arquivo no destino.

### Documentação
- ADRs 0013 e 0014; ARCHITECTURE, API_MATRIX (Fase 1), SAFETY, THREAT_MODEL (T37–T42), TEST_PLAN (Fase 1), ROADMAP,
  HYPOTHESES (H-27–H-36).

### Mutações no sistema operacional
- Nenhuma. Nenhuma execução no Windows nesta revisão (NOT_RUN).

## [0.0.3-fase00] — Fase 0, Revisão 03 — 2026-12-03

Correções do plano de correção da Rev 02 (KGC-009 a KGC-015). Rastreabilidade em
`docs/reviews/Fase_00_Rev_03/RASTREABILIDADE.md`.

### Domínio e aplicação
- KGC-014: `SessionConfirmation` (confirmação única, só por `TryCreate`), `GameDetectionStatus.CandidateNotAuthorizable`,
  `GameDetectionResult.Confirmation`; `SafetyContext.Confirmation` substitui o antigo campo de jogo confirmado; política nega
  tudo com confirmação incoerente (`InconsistentSessionConfirmation`).
- KGC-015: `GlobalResourceGate` e `SafetyContext.PowerPlanGate` (desativado por padrão); motivos
  `ResourceCoordinationNotProven` e `OwnerAuthorizationMissing`.

### Empacotador de revisão
- KGC-009: snapshot do commit (`sourceSnapshot` no manifesto), `PathGuard` (componentes vinculados em raízes e
  ancestrais; classificação de junction nativa no Windows), obrigatório excluído bloqueia, versão da entrada validada,
  evidências percorridas com verificação antes de descer e leitura verificada antes/depois.
- KGC-010: `Publication` (mutex por destino, parciais por execução, marcador `.zip.publishing`, estados
  `Absent/Complete/Incomplete/Corrupt`, `--inspect`).
- KGC-011: `TestReportValidator`, seção `testReports` no manifesto (manifesto `schemaVersion` 2), status `INVALID` nunca
  publicado.
- KGC-013: `BoundedProcess` (limite de bytes, prazo, drenagem do stderr), `GitInfo` limitado, limite de enumeração.
- Defeito encontrado pelos testes e corrigido: stderr acima do limite deixava de ser drenado e travava o processo filho.

### Documentação
- ADR 0005 reescrito (invariantes I1–I5, A0–A10, alvo morto × inacessível, read-back corrigido, limites de notificação,
  posse por thread); ADRs 0004, 0006, 0009 revisados; SAFETY, API_MATRIX, THREAT_MODEL (T28–T36), TEST_PLAN (JA/TGT/THR e
  matriz de fase e ambiente), ROADMAP, HYPOTHESES (H-23–H-26).

### Mutações no sistema operacional
- Nenhuma.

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
