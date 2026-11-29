# ADR 0006 — Fronteiras de privilégio e IPC

**Status:** Proposto · **Data:** 2026-11-29

## Contexto
§3.2: primeira versão na sessão interativa como usuário normal; negação de acesso não justifica elevar tudo; broker só com
necessidade comprovada; serviço não interage com UI/sessão 0; IPC autenticado; nenhum endpoint de rede.

## Decisão
- Fases 0–5: **sem elevação**. Processos inacessíveis sem elevação são ignorados (`InsufficientAccess`).
- Sem serviço Windows, sem tarefa agendada, sem inicialização automática até autorização específica.
- IPC (Fase 3+): named pipes locais com ACL restrita ao SID do usuário atual, `PipeOptions.CurrentUserOnly`, verificação
  de sessão do cliente, protocolo versionado com tamanho máximo de mensagem, comandos de uma lista fechada, sem rede.
- Broker elevado: fora do escopo; se surgir necessidade comprovada, exigirá ADR própria, UAC explícito, lista fechada de
  operações, validação de caller e argumentos, e nunca execução arbitrária de PowerShell/comandos.

## Consequências
Algumas otimizações ficarão indisponíveis para processos elevados; isso é aceito e comunicado na UI/CLI.
