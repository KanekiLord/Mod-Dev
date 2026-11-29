# ADR 0005 — Journal transacional e recuperação

**Status:** Proposto (design; implementação na Fase 2, Recovery na Fase 3) · **Data:** 2026-11-29

## Contexto
§4.2–4.3: persistir intenção antes de mutar; gravação durável com flush, permissões restritivas, schema versionado,
validação e proteção contra corrupção; se não puder gravar, não aplicar; Recovery independente.

## Decisão (design)
- Local: `%LOCALAPPDATA%\KaguyaGameCore\journal\<sessionId>.journal`, ACL somente do usuário (e SYSTEM), nunca a pasta do projeto.
- Formato: JSON Lines append-only; cada linha = `JournalRecord` (schemaVersion, sessionId, actionId, sequência monotônica,
  status, tipo, identidade do alvo, estado anterior, pretendido, observado, instante) + **SHA-256 encadeado** (hash da
  linha anterior + conteúdo), detectando truncamento, reordenação e corrupção.
- Durabilidade: `FileStream` com `FileOptions.WriteThrough` + `Flush(flushToDisk: true)` após cada registro; criação via
  arquivo temporário + rename para o cabeçalho. Falha de escrita ⇒ exceção ⇒ executor não muta.
- Fluxo por ação: validar → abrir e verificar identidade → ler anterior → `Prepared` → revalidar → executar → read-back →
  `Applied`/`Skipped`/`Failed`; interrupção ⇒ Recovery trata `Prepared` sem resultado como `Uncertain` e reconcilia lendo
  o estado real.
- Rollback: ordem inversa, compare-and-restore (restaura só se o estado atual for o que o KGC aplicou), idempotente;
  conflito preserva o estado novo; PID reutilizado/processo morto ⇒ `TargetGone`; plano de energia original inexistente ⇒
  não escolher alternativa sem aviso.
- Concorrência: mutex nomeado por usuário/escopo (`Local\KGC-<escopo>`), um executor por sessão, mudanças globais serializadas.
- Journal inválido ⇒ `SessionState.Failed`, bloqueio de mutações, cópia de evidência, instruções ao usuário.
- Recovery: processo separado sem UI e sem motor adaptativo; heartbeat do motor com timeout conservador; reconcilia ao
  iniciar. Recuperação automática após reinício só depois de instalar (com autorização) e testar mecanismo de inicialização.

## Alternativas
SQLite (WAL): durável, mas dependência nativa e esquema mais pesado; reavaliar se o histórico justificar (§3).
Registro do Windows: rejeitado (não é transacional para este uso e dificulta evidência).

## Consequências
A Fase 2 precisa de testes de falha com injeção (erro após intenção, falha após mutação, crash no rollback, truncamento,
falta de espaço). Backup de configurações não garante estado interno de aplicativos encerrados.
