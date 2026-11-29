# ADR 0004 — Política de segurança deny-by-default e precedência

**Status:** Proposto · **Data:** 2026-11-29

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

## Alternativas
Lista de permissões por nome: rejeitada (falsificável, PID/nome reutilizados). Política dentro do planejador: rejeitada
(sem defesa em profundidade).

## Consequências
O catálogo de nomes protegidos é parcial; a verificação real de categoria (Fase 1) é a defesa principal. A política deve
ser reavaliada imediatamente antes de cada execução real.
