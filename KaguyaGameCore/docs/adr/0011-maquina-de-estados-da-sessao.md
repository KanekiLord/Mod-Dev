# ADR 0011 — Máquina de estados da sessão

**Status:** Proposto (conceitual; persistência na Fase 2) · **Data:** 2026-11-29

## Contexto
§4.2: `Idle → Detecting → Planning → AwaitingConsent → Applying → Active → Restoring → Restored`; ramos `Degraded`,
`RecoveryRequired`, `Failed`; UI/CLI refletem estado persistido; cancelamento em cada transição segura.

## Decisão
Tabela formal em `SessionStateTransitions` (testada):

| De | Para |
|---|---|
| Idle | Detecting |
| Detecting | Planning, Idle (cancelar / jogo não encontrado) |
| Planning | AwaitingConsent, Active (plano vazio: só monitorar), Idle (cancelar) |
| AwaitingConsent | Applying, Idle (cancelar / negado) |
| Applying | Active, Degraded, Restoring (falha essencial / cancelar), RecoveryRequired |
| Active | Restoring (fim / cancelar), Degraded, RecoveryRequired |
| Degraded | Active, Restoring, RecoveryRequired |
| Restoring | Restored, RecoveryRequired, Failed |
| RecoveryRequired | Restoring, Failed |
| Failed | RecoveryRequired (nova reconciliação explícita) |
| Restored | Idle |

Invariantes: estados que podem conter mutação (`Applying`, `Active`, `Degraded`, `Restoring`, `RecoveryRequired`, `Failed`)
nunca vão direto a `Idle`; `Restoring`, `RecoveryRequired`, `Failed`, `Restored` bloqueiam novas mutações; todo estado
alcança `Idle` ou `Restored`.

## Consequências
Adaptação (Fase 6) e entrada de segundo jogo em sessão compartilhada (Fase 5) exigirão `Active → Planning` ou subestado;
será decidido em ADR própria.
