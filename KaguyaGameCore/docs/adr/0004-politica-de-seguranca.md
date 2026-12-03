# ADR 0004 — Política de segurança deny-by-default e precedência

**Status:** Proposto (revisado nas Revs 02 e 03 — KGC-003, KGC-008, KGC-014, KGC-015) · **Data:** 2026-11-29, revisado 2026-11-30

## Contexto
§2 e §4.1: proteção do sistema > veto explícito do usuário > perfil do jogo > regras globais > heurísticas; negar por
padrão; identidade e categoria verificadas têm precedência sobre nomes; ignorar inacessíveis, elevados e de outros usuários.

## Decisão
`DefaultSafetyPolicy` avalia cada proposta de forma independente do planejador, nesta ordem, retornando o primeiro motivo
de negação (`DenialReason`):
1. Proteção do sistema: alvo/identidade, KGC, categoria verificada, nome protegido (imagem **e** arquivo do caminho),
   sessão, proprietário, elevação (indeterminada = negada), acesso, estado proibido (High/RealTime/Idle), ação não habilitada.
2. Veto do usuário e lista de preservação (Discord/OBS + `protectedApps`).
3. Perfil: Diagnóstico nega tudo; Leve só jogo; Gamer+ segundo plano por caminho exato e ação exata; anti-cheat
   `Unknown`/`Present` bloqueia o jogo; estado anterior desconhecido bloqueia.
Permitido ⇒ `RequiresConsent = true` sempre. Nomes só negam; autorização exige identidade confirmada ou caminho exato.

## Revisão 02
- **Identidade:** correlação (`IsSameInstanceAs`, tolera caminho ausente) separada da verificação estrita para autorização
  (`VerifyForAuthorization`: PID, criação, caminho presente e igual, mesma sessão e mesmo dono conhecido). Falta de
  atributo ⇒ `RequiredAttributeMissing`; divergência de sessão/dono ⇒ `IdentityContextMismatch`.
- **Classificação positiva:** ações de processo exigem `VerifiedCategory = UserApplication`. `Unverified` ⇒
  `CategoryNotVerified` (somente leitura). Na Fase 0 só fixtures sintéticas declaram categoria; a classificação real é da
  plataforma (Fase 1).
- **Estado tipado:** o estado anterior da proposta precisa ser do tipo da ação e igual ao snapshot atual
  (`ObservedStateMismatch`/`PreviousStateUnknown`). Transições autorizadas: jogo Normal → AboveNormal; segundo plano
  Normal → BelowNormal; EcoQoS somente ligar o bit de execução nas duas máscaras, preservando todos os demais bits e
  recusando transição nula (`UnauthorizedStateTransition`).
- **Sessão confirmada:** ações de segundo plano e plano de energia exigem jogo confirmado (`NoConfirmedSession`), além de
  o planejador já não as propor como elegíveis sem sessão.
- O adaptador real (Fase 3) precisa obter o snapshot usado na decisão a partir do **mesmo handle** que fará a chamada.
- A política avalia ações de avanço; restaurações seguem a tabela de reconciliação do ADR 0005.

## Revisão 03
- **Confirmação única (KGC-014):** `SessionConfirmation` só é criada por `TryCreate` a partir de um único candidato por
  caminho cuja identidade seja autorizável na sessão (caminho igual ao cadastrado, sessão interativa atual, dono atual,
  `UserApplication`). Candidato sem isso ⇒ `GameDetectionStatus.CandidateNotAuthorizable`. O mesmo objeto vai para o
  contexto da política e para o plano/CLI (`sessionConfirmed`). A política nega tudo (`InconsistentSessionConfirmation`)
  se a confirmação não for coerente com o perfil, o caminho, a sessão e o dono avaliados.
- **Energia (KGC-015):** portão `GlobalResourceGate` avaliado antes de qualquer outra regra de plano de energia.

## Alternativas
Lista de permissões por nome: rejeitada (falsificável, PID/nome reutilizados). Política dentro do planejador: rejeitada
(sem defesa em profundidade).

## Consequências
O catálogo de nomes protegidos é parcial; a verificação real de categoria (Fase 1) é a defesa principal. A política deve
ser reavaliada imediatamente antes de cada execução real.
