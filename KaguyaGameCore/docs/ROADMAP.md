# Roadmap do Kaguya Game Core

Fonte: Plano Mestre **v1.2** (`docs/spec/`), seções 12 e 15. Cada fase termina com pacote `KGC_Fase_XX_Rev_YY.zip`.
O avanço exige **duas decisões distintas**: liberação técnica da entrega (parecer da Kaguya) e autorização do proprietário.
Nenhuma alteração real no Windows nas Fases 0–2.

## Estado

| Fase | Estado técnico | Autorização do proprietário | Última revisão |
|---|---|---|---|
| 0 — Fundação | Rev 03 **APROVADA COM RESSALVAS** (2026-12-03); ressalvas KGC-016…021 tratadas na Fase 1 Rev 01 | — | Rev 03 |
| 1 — Diagnóstico | Rev 01 entregue, **aguardando auditoria**; execução real no Windows **NOT_RUN** | Concedida em 2026-11-30; aplicada após a liberação técnica de 2026-12-03 | Rev 01 |
| 2–9 | Não iniciadas | Não autorizadas | — |

Legenda de status de tarefa: `[x]` feito e verificado neste ambiente · `[~]` feito, verificação real pendente
(`NOT_RUN`) · `[ ]` pendente.

---

## Fase 0 — Fundação

**Escopo:** inventário de ambiente, ADRs, threat model, skeleton compilável, contratos iniciais, testes de exemplo,
scripts de build/test/export, roadmap.
**Gate:** build/test reais ou impedimentos explícitos; nenhuma mutação no SO.

| # | Tarefa | Status | Evidência |
|---|---|---|---|
| 0.1 | Inventário somente leitura do ambiente e do repositório | [x] | `docs/ENVIRONMENT_INVENTORY.md` |
| 0.2 | `CLAUDE.md` com regras permanentes | [x] | `CLAUDE.md` |
| 0.3 | ADRs: runtime, UI, camadas, segurança, journal, privilégios, testes, ambiente, empacotador, CLI, estados | [x] | `docs/adr/0001`–`0011` |
| 0.4 | Threat model, SAFETY, API_MATRIX (planejada), TEST_PLAN, BENCHMARK_PLAN, DEPENDENCIES | [x] | `docs/` |
| 0.5 | Solução mínima compilável (.NET 10) com avisos como erros | [x] | `evidence/build.log` |
| 0.6 | Contratos essenciais (seção 3.1) | [x] | `src/KGC.Domain`, `src/KGC.Application/Ports` |
| 0.7 | Máquina de estados conceitual (tabela formal de transições) | [x] | ADR 0011, `SessionStateTransitions` |
| 0.8 | Política de segurança deny-by-default + testes | [x] | `DefaultSafetyPolicyTests` |
| 0.9 | Planejador dry-run + prova de zero mutação | [x] | `DryRunActionPlannerTests`, `DryRunZeroMutationTests`, `ArchitectureTests` |
| 0.10 | Adaptador falso (estados e falhas) | [x] | `tests/KGC.UnitTests/Support/FakeProcessSystem.cs` |
| 0.11 | Comando de diagnóstico inofensivo (`kgc doctor`) | [x] | `CliEndToEndTests` |
| 0.12 | Scripts reproduzíveis build/test/diagnóstico/export (bash) | [x] | `scripts/*.sh`, evidências |
| 0.13 | Scripts equivalentes PowerShell | [~] | `scripts/*.ps1` — NOT_RUN (sem Windows/PowerShell no ambiente) |
| 0.14 | Empacotador de revisão verificado | [x] | `ReviewPackagerTests`, ZIP + `.sha256` |
| 0.15 | Build/test no Windows de referência | [~] | NOT_RUN — ambiente da Fase 0 é Linux em nuvem (ADR 0008) |

### Revisão 02 — correções da auditoria da Rev 01

| Achado | Tarefa | Status | Evidência |
|---|---|---|---|
| KGC-001 (P1) | Privacidade em todos os canais do pacote (nomes, resumo, diff, lista de alterações, evidências, imagens, links, mensagens) | [x] | `ReviewPackagerAuditTests.Kgc001_*`, ADR 0009 |
| KGC-002 (P2) | Redação estrutural XML/JSON, validação pós-redação, JUnit × CTRF | [x] | `Kgc002_*`, parser Python na evidência real |
| KGC-003 (P1) | Classificação positiva, identidade estrita, estado tipado, transição exata de EcoQoS | [x] | `DefaultSafetyPolicyTests`, `ProcessIdentityTests`, ADR 0004 |
| KGC-004 (P1) | Tabela de reconciliação, titularidade, ABA, janela, sufixo, capacidade, garantias por API | [x] design | ADR 0005 §§2–5, 7–9; testes REC-* exigidos antes do gate real |
| KGC-005 (P1) | Matriz recurso/alcance/escritor/Recovery, referências, perfis conflitantes | [x] design | ADR 0005 §6, ADR 0006; testes CON-* exigidos antes do gate real |
| KGC-006 (P1) | Somente ações reversíveis; fechamento como sugestão | [x] | ADR 0012, `SomenteAcoesReversiveisSaoRepresentaveis_KGC006` |
| KGC-007 (P2) | Orçamento agregado na leitura, hash por stream, saída parcial, checksum reproduzível; orçamento de medição por recurso | [x] | `Kgc007_*`, `BENCHMARK_PLAN.md` |
| KGC-008 (P2) | Zero ações elegíveis sem sessão confirmada; sugestões informativas | [x] | `SemSessaoConfirmada_*`, `Plan_DryRun_JogoAusente_*` |

### Revisão 03 — correções do plano de correção da Rev 02

| Achado | Tarefa | Status | Evidência |
|---|---|---|---|
| KGC-009 | Snapshot do commit; obrigatório excluído bloqueia; versão da entrada validada; raízes e ancestrais sem links; evidências verificadas antes de descer; junction classificada à parte | [x] (junction: [~] NOT_RUN) | `Kgc009_*`, ADR 0009 |
| KGC-010 | Geração serializada por destino; parciais por execução; marcador; estados consultáveis | [x] | `Kgc010_*` |
| KGC-011 | Validação completa por documento e por par; ausência planejada no manifesto; amostra real do xUnit com ignorado | [x] | `Kgc011_*`, `tests/fixtures/reports/xunit-amostra` |
| KGC-012 | Invariantes I1–I5, tabela A0–A10, alvo morto × inacessível, read-back corrigido, limites de notificação | [x] design | ADR 0005 §§2–5; testes JA/TGT/REC exigidos antes do gate |
| KGC-013 | Git e enumeração limitados (bytes, prazo, itens), menor limite restante | [x] | `Kgc013_*` |
| KGC-014 | Confirmação única autorizável, usada pela política e pela CLI | [x] | `SessionConfirmation`, testes de política/planejador/CLI |
| KGC-015 | Posse por thread (design) e energia indisponível na política | [x] política; [x] design | `PlanoDeEnergia_*`, ADR 0005 §6.2; testes THR exigidos antes do gate |

---

## Fase 1 — Diagnóstico (liberada em 2026-12-03; Rev 01 aguardando auditoria)

**Escopo:** inventário somente leitura, identidade, sensores CPU/RAM/disco, detecção manual de jogo, CLI `doctor`/`inventory`, fixtures.
**Gate:** prova de zero mutação, unidades corretas, falhas tratadas.

| # | Tarefa | Status | Evidência |
|---|---|---|---|
| 1.1 | `KGC.Platform.Windows` com `LibraryImport` somente leitura e `SafeHandle` (ADR 0013) | [~] | Compila; execução real NOT_RUN |
| 1.2 | Allowlist P/Invoke, direitos fixos verificados no IL, layout x64 | [x] | `PlatformWindowsArchitectureTests` (mutação 0x1000→0x1400 reprovada) |
| 1.3 | Inventário com identidade pelo mesmo handle; falhas tratadas sem exceção | [x] lógica · [~] real | `ProcessInventoryAssemblerTests`; `WindowsReadOnlyTests` NOT_RUN |
| 1.4 | Classificação verificada (ADR 0014), sem Authenticode | [x] lógica · [~] real | `ProcessClassifierTests` |
| 1.5 | Detecção manual com inventário real (`plan --dry-run --live`) | [x] lógica · [~] real | `LiveInventoryPlanningTests` |
| 1.6 | Sensores CPU (total, núcleo, frequência, por processo), RAM (sistema, commit, por processo, paginação), disco (PDH) | [x] cálculos · [~] real | `CpuMathTests`, `ProcessCpuUsageTests`, `SystemMetricsTests` |
| 1.7 | CLI `inventory`, `sensors`, `doctor` (schemaVersion 2), caminhos abreviados | [x] contrato · [~] real | `CliEndToEndTests`, `InventoryOutputContractTests`, `PathPrivacyTests` |
| 1.8 | Script de testes reais somente leitura (opt-in) | [~] | `scripts/test-windows-readonly.ps1` — NOT_RUN |
| 1.9 | Ressalvas KGC-016…021 da Rev 03 | [x] | `docs/reviews/Fase_01_Rev_01/RASTREABILIDADE.md` |
| 1.10 | Capability probes registrados em `docs/API_MATRIX.md` | [~] | Matriz preenchida; coluna Probe NOT_RUN |

Pendente para fechar o gate: execução autorizada no Windows de referência (`build.ps1`, `test.ps1`,
`test-windows-readonly.ps1`, `kgc doctor`, `kgc inventory --json`, `kgc sensors --json`) com evidência redigida.

## Fase 2 — Segurança (não autorizada)

**Depende de:** Fase 1.
**Escopo:** SafetyPolicy completa, consentimento (`IConsentStore` com expiração), planner dry-run, journal transacional,
máquina de estados persistida, recovery em ambiente simulado, testes de falhas.
**Gate:** aprovação do rollback e do journal; nenhum otimizador real.

Critérios: escrita durável (flush, arquivo temporário + rename atômico, checksum por registro, versão de schema,
ACL restrita ao usuário), journal truncado/corrompido → bloqueio + evidência preservada, falta de espaço, crash entre
intenção e mutação, crash no rollback, rollback repetido, concorrência (mutex por escopo, executor único por sessão),
alterações manuais posteriores (conflito), dois jogos (sessão compartilhada), alvo desaparecido — tudo com o adaptador falso.

## Fase 3 — CPU e energia (não autorizada)

**Depende de:** Fase 2. Exige **autorização separada** para qualquer teste real.
**Escopo:** adaptadores de prioridade/EcoQoS (`SetPriorityClass`, `SetProcessInformation(ProcessPowerThrottling)` com
leitura-modificação-escrita e snapshot obtido do mesmo handle da chamada), plano de energia opcional
(`PowerGetActiveScheme`/`PowerSetActiveScheme`) **somente se D-02 e a prova de exclusão global forem aprovadas**, recovery
independente (`KGC.Recovery`) com transferência pelo mutex de escritor, testes reais em processo descartável próprio em VM.
**Gate:** testes JA-*, TGT-*, REC-*, THR-* e CON-* aprovados (simulados na Fase 2, reais na Fase 3), rollback/crash test no
Windows, evidência de read-back, decisão D-01 registrada, sem falhas críticas. Se não autorizado a testar: entregar com
testes simulados e status bloqueado para validação real.

## Fase 4 — Telemetria avançada (não autorizada)

GPU/VRAM (DXGI, PDH GPU Engine/Process Memory por LUID/PID), ETW/PresentMon opcional com versão fixada, métricas e
benchmark CSV, dashboard inicial. **Gate:** capabilities corretas, N/D honesto, custo medido.

## Fase 5 — UI e sessões (não autorizada)

WPF/MVVM (ADR 0002), tray, biblioteca, perfis, regras de múltiplos jogos, relatório de sessão.
**Gate:** usabilidade, saída/rollback, proteção contra ações concorrentes.

## Fase 6 — Adaptação (não autorizada)

Shadow mode, regras, histerese, cooldown, avaliação e rollback; ações reversíveis de memória somente por consentimento
específico; fechamento de aplicativos **apenas como sugestão informativa** (ADR 0012).
**Gate:** replay de fixtures, A/B e validação real, sem regressão.

## Fase 7 — Minecraft (não autorizada)

CurseForge/manual, JVM e logs redigidos, benchmark JurassiCouto, importação de métricas (Spark).
**Gate:** teste com instância real autorizada, nenhum save modificado.

## Fase 8 — Extremo/Console (não autorizada)

Integrações cooperativas **reversíveis** (pausa com retomada verificável), biblioteca fullscreen, revisão de recursos
experimentais. Nenhum fechamento direto de aplicativo sem decisão expressa do proprietário (D-03).
**Gate:** consentimentos e limites claros; não substituir Explorer.

## Fase 9 — Release (não autorizada)

Hardening, instalador/desinstalador, licenças, documentação, recuperação, matriz de compatibilidade.
**Gate:** auditoria final, aprovação do proprietário e testes pendentes resolvidos.
