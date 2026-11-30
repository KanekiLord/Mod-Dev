# Arquitetura

Estado: Fase 0. Decisões detalhadas em `docs/adr/`. Este documento descreve o que existe e para onde cada peça vai.

## Camadas e dependências

```text
            ┌──────────────┐  ┌─────────────┐  ┌──────────────┐
            │  KGC.Cli     │  │  KGC.Agent  │  │ KGC.Desktop  │   (Agent: Fase 3+, Desktop: Fase 5)
            └──────┬───────┘  └──────┬──────┘  └──────┬───────┘
                   │  composição (composition root)   │
                   ▼                                  ▼
            ┌───────────────────────────────────────────────┐
            │ KGC.Application  — casos de uso, planejador,   │
            │   detector, PORTAS (interfaces)                │
            └──────────────────────┬────────────────────────┘
                                   ▼
            ┌───────────────────────────────────────────────┐
            │ KGC.Domain — entidades, invariantes, política  │
            │   de segurança pura (sem I/O, sem P/Invoke)    │
            └───────────────────────────────────────────────┘
   Implementam portas da Application:
            KGC.Infrastructure  (relógio, JSON validado; Fase 2: journal, consentimento, logs)
            KGC.Platform.Windows (Fase 1: leitura; Fase 3: mutação autorizada)
   Independente:
            KGC.Recovery (Fase 3): rollback sem UI e sem motor adaptativo, lendo apenas o journal
```

Regras verificadas por teste (`tests/KGC.UnitTests/Architecture/ArchitectureTests.cs`):

- `KGC.Domain` não referencia nenhum assembly `KGC.*`.
- `KGC.Application` referencia somente `KGC.Domain`.
- `KGC.Infrastructure` não referencia a CLI; a CLI não referencia `Platform` na Fase 0.
- Nenhum assembly do produto contém método P/Invoke.
- Nenhum assembly do produto implementa `IActionExecutor`, `IPowerPlanAdapter` ou `IRecoveryJournal` na Fase 0.
- Nenhum assembly do produto referencia `System.Diagnostics.Process`, `ProcessStartInfo`, `Microsoft.Win32.Registry`,
  `RegistryKey`, `ServiceController` ou `Marshal`.

## Projetos

| Projeto | Alvo | Responsabilidade | Fase |
|---|---|---|---|
| `src/KGC.Domain` | net10.0 | Tipos de valor e invariantes; `DefaultSafetyPolicy` | 0 |
| `src/KGC.Application` | net10.0 | Portas; `ManualPathGameDetector`; `DryRunActionPlanner`; `PlanDryRunUseCase` | 0 |
| `src/KGC.Infrastructure` | net10.0 | `SystemClock`; `GameProfileJsonReader`; `FixtureProcessInventory` | 0 |
| `src/KGC.Cli` | net10.0 (exe `kgc`) | `doctor`, `plan --dry-run` | 0 |
| `tools/KGC.ReviewPackager` | net10.0 | Pacote de revisão (ferramenta de dev, não distribuída) | 0 |
| `tests/KGC.UnitTests` | net10.0 | Unidade, segurança, arquitetura; adaptador falso | 0 |
| `tests/KGC.IntegrationTests` | net10.0 | CLI em processo; empacotador em diretórios temporários | 0 |
| `src/KGC.Platform.Windows` | net10.0-windows | P/Invoke, sensores, ações reais | 1 (leitura), 3 (mutação) |
| `src/KGC.Agent`, `src/KGC.Recovery` | net10.0-windows | Sessão do usuário; recuperação independente | 3 |
| `src/KGC.Desktop` | net10.0-windows (WPF) | UI MVVM | 5 |
| `tests/KGC.WindowsSmokeTests` | net10.0-windows | Smoke tests mutantes opt-in (`Category=WindowsSmoke`) | 3 |

## Contratos (seção 3.1 do plano mestre)

| Contrato | Tipo | Onde |
|---|---|---|
| `ProcessIdentity` | PID + instante de criação (UTC, 100 ns) + caminho normalizado + sessão + classe de proprietário; `IsSameInstanceAs` (correlação) × `VerifyForAuthorization` (autorização estrita) | Domain/Processes |
| `ProcessSnapshot` | Observação somente leitura (acesso, elevação, prioridade, throttling, categoria verificada) | Domain/Processes |
| `ActionProposal` | ID, alvo, justificativa, estado observado/desejado, escopo, risco, pré-condições, consentimento, elevação, rollback | Domain/Actions |
| `ActionOutcome` / `ActionResult` | Applied, Skipped, Unsupported, Denied, Failed, Conflict, Restored, AlreadyRestored, TargetGone + código, instante, evidência, mensagem | Domain/Actions |
| `ActionKind` | Somente ações reversíveis: SetProcessPriority, SetProcessEcoQoS, SetPowerPlan (ADR 0012) | Domain/Actions |
| `TelemetrySample` | monotônico + UTC, origem, métrica, unidade, qualidade; indisponível ≠ zero | Domain/Telemetry |
| `SessionState` + transições | Tabela formal (ADR 0011) | Domain/Sessions |
| `GameProfile` | Perfil validado (schemaVersion 1) | Domain/Profiles |
| `ISafetyPolicy` | Decisão independente do planejador | Domain/Safety |
| `IProcessInventory`, `IGameDetector`, `ITelemetryProvider`, `IActionPlanner`, `IActionExecutor`, `IRecoveryJournal`, `IPowerPlanAdapter`, `IClock`, `IConsentStore` | Portas | Application/Ports |

Diferenças em relação à sugestão do plano mestre (justificadas nos ADRs 0003 e 0009):
`ISafetyPolicy` ficou no Domain (política pura); `TelemetrySample` carrega um valor por métrica (série = várias
amostras); o empacotador de revisão é uma ferramenta separada em `tools/` e não um comando do produto.

## Fluxo `plan --dry-run` (Fase 0)

```text
kgc plan --dry-run --snapshot F --profile P
  → GameProfileJsonReader.Load(P)        (JSON estrito; rejeita High/RealTime, campos desconhecidos, alvos protegidos)
  → FixtureProcessInventory.Load(F)      (exige "synthetic": true)
  → PlanDryRunUseCase(inventory, planner)   ← nenhuma porta mutante no construtor
      → ManualPathGameDetector           (somente caminho cadastrado; 2+ instâncias = ambíguo)
      → DryRunActionPlanner              (propõe; nunca sobrescreve estado não-Normal)
          ├─ sem sessão confirmada → regras viram InformationalOnly (zero elegíveis, sessionConfirmed=false) [KGC-008]
          └─ com sessão confirmada → DefaultSafetyPolicy.Evaluate (cada proposta, independente; identidade estrita,
                                     classificação positiva, estado tipado, transição exata) [KGC-003]
  → saída texto/JSON schemaVersion 2 (summary.actionsExecuted = 0, summary.informationalOnly)
```

## Fluxo futuro de uma ação real (Fases 2–3, não implementado)

Validar permissão → abrir alvo e verificar identidade no handle → ler estado anterior → persistir intenção
(`Prepared`) → revalidar política/consentimento/estado → executar → ler estado real → persistir resultado
(`Applied`/`Skipped`/`Failed`/`Uncertain`). Rollback na ordem inversa, compare-and-restore. Ver `docs/SAFETY.md` e ADR 0005.

## Coordenação de escrita (planejado, KGC-005)

A matriz recurso × alcance × escritor × exclusão × Recovery está no ADR 0005 §6. Resumo: recursos de processo pertencem à
sessão do Windows e usam um mutex de escritor por sessão (`Local\`); o plano de energia é global e fica desativado até
prova de exclusão no alcance real; o Recovery assume somente ao receber o mutex abandonado; a restauração de um recurso
compartilhado por dois jogos só ocorre na liberação da última referência; perfis conflitantes seguem "proteção vence,
divergência não altera".

## Dados locais (planejado)

Diretório por usuário (`%LOCALAPPDATA%\KaguyaGameCore\`) com ACL restrita ao usuário: `journal/`, `profiles/`,
`logs/` (rotação), `consent/`. Nunca a pasta do projeto. Fase 0 não grava nada fora de `artifacts/` (ignorado pelo git).
