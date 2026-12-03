# ADR 0006 — Fronteiras de privilégio e IPC

**Status:** Proposto (revisado nas Revs 02 e 03 — KGC-005, KGC-015) · **Data:** 2026-11-29, revisado 2026-11-30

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

## Alcance entre sessões (KGC-005)
- Sessões interativas simultâneas (troca rápida de usuário, RDP) executam Agents independentes. A política nega processos de
  outras sessões e usuários, então recursos de processo são disjuntos e usam exclusão `Local\` por sessão (ADR 0005 §6).
- Recursos globais (plano de energia) não podem usar exclusão `Local\`. Antes de habilitá-los é preciso provar em VM:
  criação/abertura de objeto `Global\` por usuário padrão, DACL que permita a outra sessão KGC detectar o detentor sem
  conceder escrita, detecção de outras sessões interativas (`WTSEnumerateSessions`) e comportamento com Agent travado.
  Até lá, recursos globais ficam **desativados** (D-02).
- O IPC nunca cruza sessões: o pipe aceita somente clientes do mesmo SID e da mesma sessão (`GetNamedPipeClientSessionId`).
- Recovery e Agent coordenam pelo mutex de escritor e pelo heartbeat (ADR 0005 §6); nenhum dos dois expõe comando de
  mutação por IPC a terceiros.
- **Posse por thread (KGC-015):** o mutex de escritor pertence à thread que o adquiriu. Toda escrita (journal, âncora,
  heartbeat, API mutante) ocorre na thread escritora dedicada, verificada por `WriterToken` (thread + epoch). Perda da
  thread, worker ativo, handoff limpo e escritor travado seguem o contrato do ADR 0005 §6.2.
- **Recursos globais na política (KGC-015):** a avaliação de plano de energia passa primeiro por
  `SafetyContext.PowerPlanGate` (`GlobalResourceGate.Disabled` por padrão): sem coordenação provada ⇒
  `ResourceCoordinationNotProven`; sem autorização ⇒ `OwnerAuthorizationMissing`. Não há caminho de configuração que abra
  o portão no escopo atual; a indisponibilidade é estrutural, não uma mensagem de aviso.

## Consequências
Algumas otimizações ficarão indisponíveis para processos elevados; isso é aceito e comunicado na UI/CLI.
