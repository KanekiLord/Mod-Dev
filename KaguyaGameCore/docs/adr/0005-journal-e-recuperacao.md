# ADR 0005 — Journal transacional, reconciliação e coordenação de escrita

**Status:** Proposto (Rev 02; design — implementação na Fase 2, Recovery real na Fase 3) · **Data:** 2026-11-30
**Achados tratados:** KGC-004 (garantias de recuperação), KGC-005 (alcance de exclusão e coordenação)
**Referência:** Plano Mestre v1.1 §4.2–4.3

## 1. Contexto

A Rev 01 prometia "compare-and-restore" como se comparar valores provasse que o estado ainda pertence ao KGC.
Não prova: uma leitura igual ao valor pretendido pode ser mudança de terceiro (problema ABA), leituras e escritas
separadas têm janela entre as chamadas, e um hash encadeado não detecta a perda de um sufixo completo de registros.
Também propunha um mutex `Local\`, insuficiente para recursos que pertencem à máquina inteira.

Este ADR define **o que o KGC pode e não pode garantir**, por estado do journal e por API. Onde a titularidade do
estado não puder ser estabelecida, a ação automática fica desativada ou exige resolução explícita do usuário.

## 2. Formato e durabilidade (inalterado no essencial, com correções)

- Local: `%LOCALAPPDATA%\KaguyaGameCore\journal\`, ACL só do usuário (e SYSTEM). Nunca a pasta do projeto.
- `session-<id>.journal`: JSON Lines append-only; cada linha = `JournalRecord` + `prevHash` + `hash` (SHA-256 da linha
  anterior + conteúdo canônico). O hash detecta corrupção, reordenação e cauda parcial **na cadeia presente**.
- `session-<id>.anchor`: `{schemaVersion, sessionId, lastSequence, lastHash}`; reescrito por arquivo temporário +
  `FlushFileBuffers` + `MoveFileEx(MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)` após cada registro.
  Serve para **detectar perda de sufixo completo** (ver §4, R12). Se journal e âncora forem perdidos juntos, a perda é
  indetectável — limite documentado (ver §7).
- **Critério de publicação durável:** um registro só conta como publicado depois que `FlushFileBuffers` do journal
  retorna sucesso **e** a âncora foi substituída com write-through. A mutação só pode começar após a publicação durável
  do `Prepared`. Falha em qualquer passo ⇒ exceção ⇒ nenhuma mutação.
- **Limites de armazenamento:** journal ≤ 4 MiB e ≤ 10 000 registros por sessão; ao atingir 80%, a sessão vai para
  `Degraded` (sem novas mutações) e restaura. Espaço livre mínimo de 64 MiB no volume para iniciar mutações.
- **Capacidade insuficiente:** no início da sessão, cria-se `reserve.bin` (4 MiB) no mesmo diretório. Se a escrita de um
  registro de **restauração** falhar por falta de espaço, `reserve.bin` é apagado e a escrita é repetida uma vez. Se a
  escrita de um registro de **avanço** falhar, não se aplica e a sessão restaura o lote. A restauração em si é
  idempotente e pode prosseguir mesmo sem o registro de intenção de restauração (ver R10/R6).

## 3. Propriedade (titularidade) do estado

O KGC só é "dono" de um valor quando **todas** as condições valem:
1. existe `Prepared` publicado e um resultado `Applied` publicado com read-back igual ao pretendido;
2. a identidade do alvo foi mantida: para processos, o **mesmo handle** aberto no `Prepared` permaneceu aberto até a
   restauração (enquanto o handle existe, o objeto de processo não é reutilizado), ou, após falha do motor, a identidade
   estrita (PID + criação + caminho + sessão + dono) confere;
3. não há evidência de mudança externa desde o `Applied` (ver garantias por API, §5).

Se 1 ou 2 falham, **não há titularidade**. Se 3 não pode ser verificada pela API, a titularidade é **presumida apenas
segundo a decisão D-01** (§8); até a decisão, a restauração automática nesse caso fica desativada e é oferecida ao
usuário como ação manual confirmada.

## 4. Tabela de reconciliação (Recovery e reinício do Agent)

Notação: **P** = estado anterior registrado · **I** = estado pretendido · **X** = qualquer outro valor · lido = estado atual
lido pelo mesmo handle (ou nova abertura com identidade estrita). Toda decisão é registrada no journal com evidência.

| # | Registro pendente | Leitura atual / evidência | Interpretação | Ação |
|---|---|---|---|---|
| R1 | `Prepared` sem resultado | lido = P | Mutação não ocorreu, ou ocorreu e foi desfeita por terceiro (indistinguível) | Registrar `Skipped (not-applied)`. Nada a restaurar: o estado atual é a linha de base do usuário |
| R2 | `Prepared` sem resultado | lido = I | **Ambíguo**: o KGC pode ter aplicado e perdido a confirmação, ou um terceiro definiu I | Registrar `Uncertain → Conflict`. **Não restaurar automaticamente.** Preservar I, bloquear novas mutações no recurso, pedir resolução ao usuário ("restaurar para P?") |
| R3 | `Prepared` sem resultado | lido = X | Terceiro alterou | `Conflict`; preservar X; bloquear o recurso até resolução ou término do alvo |
| R4 | qualquer | alvo encerrado ou identidade estrita falha (PID reutilizado) | Instância original não existe | `TargetGone`; nunca tocar o processo novo; encerrar o registro |
| R5 | `Applied` (read-back = I) | lido = I, sem evidência de mudança externa | Provável titularidade; ABA possível se a API não notifica mudanças | Restaurar P com compare-and-restore **somente** se a API sustenta a garantia (§5) ou conforme D-01; senão, oferecer restauração manual |
| R6 | `Applied` | lido = P | Já restaurado por alguém | `AlreadyRestored`; encerrar |
| R7 | `Applied` | lido = X | Mudança externa posterior | `Conflict`; preservar X; nunca sobrescrever configuração manual posterior |
| R8 | `Applied` | lido = I, **com** evidência de mudança externa (notificação, versão) | ABA detectado | `Conflict`; preservar; pedir resolução |
| R9 | chamada retornou falha | read-back = P | Falha limpa | `Failed`; bloquear o lote e restaurar o que já foi aplicado |
| R10 | chamada retornou falha ou sucesso | read-back = I com falha, ou ≠ I com sucesso | Read-back inesperado | `Uncertain`; se = P ⇒ como R1; se = I ⇒ como R2; se = X ⇒ como R3 |
| R11 | `RestorePrepared` sem resultado | lido = P | Restauração concluída, confirmação perdida | `Restored` |
| R12 | `RestorePrepared` sem resultado | lido = I | Restauração interrompida antes de escrever | Repetir a restauração (idempotente) sob as mesmas regras de R5 |
| R13 | `RestorePrepared` sem resultado | lido = X | Terceiro alterou durante a restauração | `Conflict`; preservar X |
| R14 | cauda incompleta (última linha truncada ou com hash inválido) | — | Pelo protocolo, a linha não foi publicada: se era `Prepared`, a mutação **não começou**; se era um resultado, volta a valer o `Prepared` anterior | Descartar a linha parcial (preservando cópia como evidência) e aplicar R1–R4 ao `Prepared` |
| R15 | perda de sufixo completo | `anchor.lastSequence` > última sequência válida do journal, ou hash da âncora ≠ hash da última linha | Registros publicados foram perdidos | `Failed`: bloquear todas as mutações, preservar journal e âncora, mostrar instruções manuais. Não adivinhar |
| R16 | journal inválido no meio (hash quebrado) | — | Corrupção | `Failed`, idem R15 |
| R17 | plano de energia original inexistente | P não está mais na lista de esquemas | Não há para onde restaurar | Registrar pendência, preservar a configuração atual, avisar o usuário; nunca escolher alternativa |

Janela entre leitura e escrita: não há compare-and-swap nas APIs de prioridade, EcoQoS e plano de energia. O executor
lê imediatamente antes de escrever, aborta se a leitura diferir de P (`Prepared`) e confirma por read-back; uma mudança
de terceiro **dentro** da janela (µs) pode ser sobrescrita — risco residual documentado por API (§5), mitigado pela
leitura pós-escrita (vira R10).

## 5. Garantias por API (a confirmar por capability probe na Fase 3)

| API | Compare-and-swap | Notificação de mudança externa | Vínculo de identidade | ABA detectável | Restauração automática |
|---|---|---|---|---|---|
| `SetPriorityClass` / `GetPriorityClass` | Não | Não existe | Handle mantido aberto desde o `Prepared` (sem reutilização de PID enquanto aberto) | **Não** | Pendente de D-01; até lá, manual confirmada em R5 |
| `SetProcessInformation(ProcessPowerThrottling)` / `GetProcessInformation` | Não | Não existe | Idem | **Não** | Pendente de D-01; somente o bit de EcoQoS é restaurado, demais bits preservados |
| `PowerSetActiveScheme` / `PowerGetActiveScheme` | Não | `PowerSettingRegisterNotification(GUID_ACTIVE_POWERSCHEME)` enquanto o Agent está vivo | Não se aplica (recurso global) | Sim **apenas enquanto o Agent registrou a notificação continuamente**; após crash, não | Somente com notificação contínua e coordenação entre sessões provada (§6); caso contrário **desativada** |

## 6. Alcance de exclusão e coordenação (KGC-005)

| Recurso | Alcance real | Escritor permitido | Exclusão | Transferência ao Recovery | Referências | Estado |
|---|---|---|---|---|---|---|
| Prioridade de uma instância de processo | Sessão do Windows do dono do processo (política nega outras sessões e usuários) | Executor do Agent da mesma sessão e usuário | Mutex de escritor `Local\KGC-Writer-<hash-do-SID>` (um executor por sessão) | Recovery da mesma sessão, após abandono do mutex | Contagem por jogo ativo que reivindica a mesma ação | Habilitável na Fase 3 após testes de concorrência |
| EcoQoS de uma instância | Idem | Idem | Idem | Idem | Idem | Idem |
| Plano de energia | **Máquina inteira** (todas as sessões e usuários) | No máximo um executor na máquina | Exige exclusão de alcance global (`Global\`) com DACL entre usuários **provada em VM** e detecção de outras sessões interativas | Só o Recovery da sessão dona; se a sessão dona não existe mais, pendência manual | Contagem por todas as sessões KGC da máquina | **Desativado** até prova no alcance real |
| Journal e âncora da sessão | Usuário | Quem detém o mutex de escritor | O próprio mutex de escritor; arquivo aberto com compartilhamento só de leitura | Herdado com o mutex | — | Fase 2 |
| Consentimentos | Usuário | UI/CLI via Agent | Escrita atômica (temporário + rename) | — | — | Fase 2 |

**Transferência Agent → Recovery:** o Agent mantém o mutex de escritor durante toda a sessão e atualiza um heartbeat.
O Recovery aguarda o mutex: se o recebe como **abandonado** (`WAIT_ABANDONED`), o escritor morreu e o Recovery assume e
reconcilia (§4). Heartbeat expirado **com o mutex ainda detido** significa escritor travado: o Recovery **não escreve**
(o escritor pode retomar), mostra o estado e instruções; o usuário pode encerrar o Agent manualmente. Um Agent que
reinicia aguarda o mutex e reconcilia o journal pendente antes de qualquer nova mutação.

**Referências dos jogos ativos:** cada sessão KGC mantém, por recurso, um conjunto de reivindicações
`(sessão, identidade do jogo, estado desejado)`. A restauração do recurso só ocorre quando a **última** reivindicação é
liberada (jogo encerrado com saída confirmada, cancelamento ou pedido do usuário). "Restaurar agora" do usuário libera
todas.

**Perfis conflitantes para o mesmo recurso:**
1. Proteção/preservação/veto em **qualquer** perfil ativo vence: o recurso não é alterado; se já estava alterado, a
   restauração é solicitada e segue §4.
2. Estados desejados diferentes (por exemplo, dois planos de energia): nenhuma nova mudança; o estado atual é mantido e o
   conflito é mostrado ao usuário.
3. Estados desejados iguais: compartilhados, com contagem de referências.

## 7. Limites que o KGC não consegue garantir

- Perda simultânea de journal e âncora (reversão de disco, restauração de backup) é indetectável.
- ABA em APIs sem notificação nem versão (prioridade, EcoQoS) é indetectável (D-01).
- Mudanças de terceiros dentro da janela leitura→escrita podem ser sobrescritas; a leitura pós-escrita detecta o efeito.
- Estado interno de aplicativos não é coberto por nenhuma restauração (fechar aplicativos não é ação; ADR 0012).

## 8. Decisões pendentes do proprietário

- **D-01:** Para prioridade/EcoQoS em R5, aceitar restauração automática quando o handle foi mantido desde o `Prepared` e
  a leitura é igual a I, assumindo o risco residual de ABA (efeito: o processo volta ao estado anterior ao KGC)? Alternativa:
  restauração sempre manual confirmada. **Até a decisão: manual confirmada.**
- **D-02:** Manter o plano de energia desativado no MVP (recomendado) ou investir na prova de exclusão global em VM na Fase 3?

## 9. Testes exigidos antes do gate de ações reais (Fase 2 simulados; Fase 3 em VM)

Cada linha R1–R17 tem um teste com o adaptador falso que injeta a leitura correspondente e verifica a ação e o registro
de evidência; restauração com evidência no journal. Concorrência: duas sessões e o Recovery não escrevem simultaneamente
(mutex de escritor, abandono, travamento); somente a última referência libera o rollback; perfis conflitantes seguem §6.
Lista detalhada em `docs/TEST_PLAN.md`.

## Alternativas consideradas

SQLite (WAL): durável, mas dependência nativa; não resolve ABA nem perda de sufixo. Registro do Windows: não transacional
para este uso. Mutex único `Global\` para tudo: desnecessário para recursos de sessão e problemático entre usuários.
