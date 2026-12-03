# ADR 0005 — Journal transacional, reconciliação e coordenação de escrita

**Status:** Proposto (Rev 03 + ressalvas KGC-020 na Fase 1; design — implementação e testes simulados na Fase 2, Recovery real na Fase 3) · **Data:** 2026-12-03
**Achados tratados:** KGC-004 e KGC-005 (Rev 02); KGC-012 e KGC-015 (Rev 03)
**Referência:** Plano Mestre v1.1 §4.2–4.3

## 1. Contexto

Comparar valores não prova que um estado pertence ao KGC (ABA, janela entre leitura e escrita), um hash encadeado não
detecta a perda de um sufixo completo, e recursos globais não podem usar exclusão local. A Rev 02 introduziu journal +
âncora, a tabela R1–R17 e a matriz de exclusão. A auditoria da Rev 02 pediu (KGC-012): precedência e invariantes de
publicação entre journal e âncora sem sobreposição de casos; separar alvo morto de alvo inacessível ou de identidade
indeterminada; corrigir a garantia atribuída ao read-back; documentar limites de notificação e de prova por API; e
(KGC-015) a posse do mutex por thread e o vínculo de toda escrita com essa posse.

## 2. Formato, publicação durável e invariantes

- Local: `%LOCALAPPDATA%\KaguyaGameCore\journal\`, ACL só do usuário (e SYSTEM). Nunca a pasta do projeto.
- `session-<id>.journal`: JSON Lines append-only. Linha 0 = cabeçalho (`SessionStart`, schemaVersion, sessionId, epoch).
  Cada linha N ≥ 1 = `JournalRecord` + `epoch` + `prevHash` + `hash` (SHA-256 da linha anterior + conteúdo canônico).
- `session-<id>.anchor`: `{schemaVersion, sessionId, seq, hash, epoch, unappliedPrepared}`, sempre substituído por arquivo temporário +
  `FlushFileBuffers` + `MoveFileEx(MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)`.

**Ordem de publicação** (só a thread escritora, §6.2): (1) acrescentar a linha N e `FlushFileBuffers` do journal;
(2) substituir a âncora por `(N, hash_N, epoch)`; (3) só então seguir para o próximo passo. Criação de sessão: cabeçalho
(linha 0) publicado e âncora `(0, hash_0)` gravada **antes** de qualquer registro.

**Invariantes** (verificados pelo reconciliador; violação ⇒ `Failed`):
- **I1** — `âncora.seq ∈ {J, J−1}`, onde J é a última linha completa e válida do journal (âncora nunca à frente e nunca mais
  de uma linha atrás).
- **I2** — `âncora.hash` é o hash da linha `âncora.seq`.
- **I3** — uma mutação referente ao `Prepared` da linha P só é executada depois de `âncora.seq ≥ P`. "Intenção durável" =
  linha publicada **e** ancorada. Logo, um `Prepared` não ancorado nunca teve mutação.
- **I4** — todo resultado (`Applied`, `Skipped`, `Failed`, `Uncertain`, `Restored`, `Conflict`, `NotApplied`) referencia
  um `Prepared` anterior da mesma sessão e do mesmo `epoch` ou de epoch anterior já reconciliado; `NotApplied` pode
  referenciar o `Prepared` marcado em `âncora.unappliedPrepared` (§3.1).
- **I5** — `epoch` não decresce ao longo do journal (§6.2).
- **I6** (KGC-020) — um `Prepared` cuja sequência está em `âncora.unappliedPrepared` **nunca** é executado e precisa ser
  seguido de um registro `NotApplied` (epoch da recuperação) antes de qualquer outro registro.

**Limites de armazenamento:** journal ≤ 4 MiB e ≤ 10 000 registros por sessão; ao atingir 80%, `Degraded` (sem novas
mutações) e restauração. Espaço livre mínimo de 64 MiB para iniciar mutações. **Capacidade insuficiente:** `reserve.bin`
(4 MiB) criado no início da sessão; falta de espaço ao gravar registro de **restauração** ⇒ apagar a reserva e repetir uma
vez; falta de espaço ao gravar registro de **avanço** ⇒ não aplicar e restaurar o lote.

## 3. Reconciliação journal × âncora (precedência e casos sem sobreposição)

Avaliada **antes** da tabela de ações (§4), na ordem abaixo; o primeiro item que se aplica decide.

**Pré-passo T (entrada parcial):** se a última linha do journal estiver truncada ou com hash inválido **e todas as
anteriores formarem cadeia válida**, ela é copiada para a evidência e descartada; J passa a ser a linha anterior. Linha
inválida em qualquer outra posição ⇒ `Failed` (corrupção no meio).

| # | Condição (J = última linha completa e válida após T) | Interpretação | Decisão |
|---|---|---|---|
| A0 | Cabeçalho ausente/ilegível, âncora ilegível ou de schema desconhecido, `sessionId` divergente entre os dois | Estrutura inválida | `Failed`: bloquear mutações, preservar evidência, instruções manuais |
| A1 | Journal e âncora ausentes | Nenhuma sessão | `Idle` |
| A2 | Âncora ausente, journal só com o cabeçalho | Queda durante a criação da sessão (antes da âncora 0); por I3 nenhuma mutação | Sessão descartada (evidência preservada) ⇒ `Idle` |
| A3 | Âncora ausente, journal com linhas além do cabeçalho | Âncora perdida | `Failed` |
| A4 | `âncora.seq > J` | Âncora à frente: perda de sufixo, ou linha ancorada que ficou parcial | `Failed` |
| A5 | `âncora.seq = J` e hash confere | Coerente | Reconciliar as ações (§4) |
| A6 | `âncora.seq = J` e hash não confere | Journal divergente (substituído/bifurcado) | `Failed` |
| A7 | `âncora.seq = J − 1`, hash confere com a linha J−1 | Queda entre o flush da linha J e a atualização da âncora | Linha J é aceita. Se for resultado de um `Prepared` ancorado ⇒ reancorar em J e reconciliar (§4). Se for `Prepared` ⇒ por I3 **não houve mutação** ⇒ publicar `NotApplied` na ordem de §3.1 |
| A8 | `âncora.seq = J − 1` e hash não confere | Divergente | `Failed` |
| A9 | `âncora.seq < J − 1` | Viola I1 | `Failed` |
| A10 | Resultado sem `Prepared` correspondente, ou `epoch` decrescente | Viola I4/I5 | `Failed` |

### 3.1. Ordem de publicação do `NotApplied` na retomada (KGC-020)

Executada pela nova thread escritora (epoch E+1), sem nenhuma mutação, em três passos; cada ponto de queda leva a um
estado reconhecido e reentrante:

| Passo | Escrita | Queda logo depois ⇒ próxima reconciliação |
|---|---|---|
| 1 | Âncora := `(J, hash_J, E+1, unappliedPrepared = J)` com write-through. Registra de forma durável a DECISÃO "J não aplicado" ao mesmo tempo em que ancora J | A5 com `unappliedPrepared = J`: por I6, J não é reconciliado como R1/R2; segue para o passo 2 |
| 2 | Acrescentar `NotApplied(J+1 → J, epoch E+1)` + `FlushFileBuffers` | A7 com a linha J+1 sendo `NotApplied` de J: aceita (I4 admite `NotApplied` para o `Prepared` marcado em `unappliedPrepared`); segue para o passo 3 |
| 3 | Âncora := `(J+1, hash_{J+1}, E+1, unappliedPrepared = null)` | A5 coerente; J encerrado como `NotApplied` |

Antes do passo 1 a situação continua sendo A7 e o procedimento recomeça. Nenhum passo reescreve linhas existentes.
O mesmo protocolo vale para o `Prepared` de uma restauração (`RestorePrepared`).

A0–A9 são mutuamente exclusivos (âncora ausente: A1/A2/A3 conforme o journal; âncora presente: comparação de `seq` com
J). A10 é verificado sobre o journal aceito em A5 ou A7, antes da reconciliação das ações; se violado, prevalece `Failed`.

Limite declarado: a perda **simultânea** de journal e âncora (reversão de disco, restauração de backup) é indetectável.

## 4. Reconciliação das ações (após A5/A7)

Notação: **P** anterior registrado · **I** pretendido · **X** outro valor · leitura feita pelo mesmo handle mantido desde o
`Prepared` ou, após queda do motor, por nova abertura com identidade estrita.

### 4.1. Situação do alvo (KGC-012) — avaliada antes da leitura de estado

| Código | Evidência | Classificação | Decisão |
|---|---|---|---|
| T-DEAD | `OpenProcess` falha com `ERROR_INVALID_PARAMETER` **e** o PID não aparece na enumeração | Alvo morto | `TargetGone`; encerrar o registro (a instância morta não precisa de restauração) |
| T-REUSED | PID existe, mas o instante de criação difere | PID reutilizado; instância original morta | `TargetGone`; **nunca** tocar o processo novo |
| T-INACCESSIBLE | `ERROR_ACCESS_DENIED` ou informação parcial (sem caminho, dono ou criação) | Alvo possivelmente vivo, mas não verificável | **Pendência** (`Uncertain`): manter o registro aberto, bloquear novas mutações no recurso, tentar de novo na próxima reconciliação; nunca `TargetGone` |
| T-UNDETERMINED | Abertura ok, mas identidade estrita não pôde ser estabelecida (atributo ausente) | Identidade indeterminada | Igual a T-INACCESSIBLE |
| T-OK | Identidade estrita confirmada | Alvo verificado | Seguir para 4.2 |

### 4.2. Estado do alvo verificado

| # | Registro pendente | Leitura / evidência | Interpretação | Ação |
|---|---|---|---|---|
| R1 | `Prepared` ancorado sem resultado | = P | Mutação não ocorreu, ou ocorreu e foi desfeita por terceiro (indistinguível) | `Skipped (not-applied)`; nada a restaurar |
| R2 | `Prepared` ancorado sem resultado | = I | **Ambíguo**: o KGC pode ter aplicado e perdido a confirmação, ou um terceiro definiu I | `Conflict`; **sem restauração automática**; preservar; bloquear o recurso; pedir resolução |
| R3 | `Prepared` ancorado sem resultado | = X | Terceiro alterou | `Conflict`; preservar X |
| R5 | `Applied` (read-back = I) | = I, sem evidência de mudança externa | Provável titularidade; ABA possível sem notificação | Conforme D-01 (até a decisão: restauração manual confirmada) |
| R6 | `Applied` | = P | Já restaurado por alguém | `AlreadyRestored` |
| R7 | `Applied` | = X | Mudança externa posterior | `Conflict`; preservar X |
| R8 | `Applied` | = I, **com** evidência de mudança externa (notificação) | ABA detectado | `Conflict`; preservar |
| R9 | Chamada falhou | read-back = P | Falha limpa | `Failed`; bloquear o lote e restaurar o já aplicado |
| R10 | Chamada falhou ou teve sucesso | read-back inesperado | Ver 4.3 | `Uncertain`; = P ⇒ R1; = I ⇒ R2; = X ⇒ R3 |
| R11 | `RestorePrepared` ancorado sem resultado | = P | Restauração concluída, confirmação perdida | `Restored` |
| R12 | `RestorePrepared` ancorado sem resultado | = I | Restauração não chegou a escrever | Repetir (idempotente) sob as regras de R5 |
| R13 | `RestorePrepared` ancorado sem resultado | = X | Terceiro alterou durante a restauração | `Conflict`; preservar |
| R17 | Plano de energia original inexistente | P fora da lista de esquemas | Não há para onde restaurar | Pendência; preservar a configuração atual; nunca escolher alternativa |

(R4, R14–R16 da Rev 02 foram substituídos, sem sobreposição, por T-DEAD/T-REUSED/T-INACCESSIBLE/T-UNDETERMINED e pela
tabela A0–A10.)

### 4.3. O que o read-back garante (correção, KGC-012)

O read-back (leitura logo após a escrita) **somente** confirma o valor presente no instante da leitura. Ele **não**:
- detecta uma escrita de terceiro ocorrida entre a leitura prévia e a escrita do KGC — essa escrita é sobrescrita e perdida
  sem rastro (a Rev 02 dizia, incorretamente, que o read-back a detectaria);
- prova quem escreveu o valor lido (um terceiro pode ter escrito o mesmo valor ou escrito logo depois);
- confirma permanência do valor após a leitura.

Mitigação possível: ler imediatamente antes de escrever, abortar se a leitura divergir de P, e reduzir a janela ao mínimo;
o risco residual (µs) é aceito e documentado por API (§5). Resultado com read-back diferente de I é tratado como R10.

## 5. Garantias, notificações e provas por API

| API | CAS | Notificação de mudança externa | ABA detectável | Restauração automática |
|---|---|---|---|---|
| `SetPriorityClass` / `GetPriorityClass` | Não | Não existe | Não | Pendente de D-01 |
| `SetProcessInformation` / `GetProcessInformation` (`ProcessPowerThrottling`) | Não | Não existe | Não | Pendente de D-01; só o bit de EcoQoS |
| `PowerSetActiveScheme` / `PowerGetActiveScheme` | Não | `PowerSettingRegisterNotification(GUID_ACTIVE_POWERSCHEME)` | Parcialmente (abaixo) | **Indisponível** (portão KGC-015, D-02) |

**Limites da notificação de plano de energia** (a confirmar em VM; nada aqui foi executado): exige destinatário registrado
(janela, handle de serviço ou callback, conforme suporte da versão do Windows); só entrega enquanto o Agent está registrado
— nada é observado com o Agent parado ou travado; a entrega é assíncrona e pode agrupar mudanças; informa o novo valor, mas
**não** quem escreveu (a própria escrita do KGC também gera notificação e precisa ser correlacionada); uma alteração e uma
reversão rápidas podem gerar eventos que só são vistos depois. Portanto a notificação é **evidência de mudança enquanto se
escuta**, não prova de titularidade.

**Provas exigidas antes de habilitar cada API** (Fase 3, VM autorizada, processo descartável próprio): leitura e escrita com
read-back; T-DEAD, T-REUSED e T-INACCESSIBLE reproduzidos; queda do motor em cada etapa da §2; para energia, adicionalmente,
entrega e limites da notificação e exclusão entre sessões (§6.1). Sem a prova, a ação permanece desativada.

## 6. Coordenação de escrita

### 6.1. Alcance de exclusão por recurso (KGC-005)

| Recurso | Alcance real | Escritor permitido | Exclusão | Transferência ao Recovery | Referências | Estado |
|---|---|---|---|---|---|---|
| Prioridade de uma instância de processo | Sessão do Windows do dono (política nega outras sessões e usuários) | Thread escritora do Agent da mesma sessão | Mutex `Local\KGC-Writer-<hash-do-SID>` | Recovery da mesma sessão, após abandono | Contagem por jogo ativo | Habilitável na Fase 3 após testes |
| EcoQoS de uma instância | Idem | Idem | Idem | Idem | Idem | Idem |
| Plano de energia | Máquina inteira | No máximo um escritor na máquina | Exclusão `Global\` com DACL entre usuários **provada em VM** | Só o Recovery da sessão dona | Todas as sessões da máquina | **Indisponível na política** (`GlobalResourceGate.Disabled`) |
| Journal e âncora | Usuário | Thread que detém o mutex de escritor | O próprio mutex | Herdado com o mutex | — | Fase 2 |
| Consentimentos | Usuário | UI/CLI via Agent | Escrita atômica | — | — | Fase 2 |

**Referências dos jogos ativos:** por recurso, um conjunto de reivindicações `(sessão, identidade do jogo, estado desejado)`;
a restauração só ocorre quando a última é liberada; "Restaurar agora" libera todas. **Perfis conflitantes:** proteção em
qualquer perfil vence; estados desejados diferentes ⇒ nenhuma mudança e conflito exibido; iguais ⇒ compartilhados.

### 6.2. Posse do mutex por thread (KGC-015)

Um mutex nomeado do Windows pertence à **thread** que o adquiriu: só ela pode liberá-lo, e, se essa thread terminar sem
liberar — mesmo com o processo vivo —, o mutex fica **abandonado** e o próximo a esperar recebe `WAIT_ABANDONED`.

Contrato:
1. **Thread escritora dedicada** por sessão (thread própria, não do pool). Ela adquire o mutex e é a **única** que executa
   escritas no journal e na âncora, atualiza o heartbeat e chama APIs mutantes. Outras threads só enfileiram pedidos
   (fila de consumidor único). Nada de `await` dentro da thread escritora (continuações mudariam de thread).
2. **Vínculo escrita ↔ posse:** toda escrita verifica um `WriterToken` = (id da thread dona, `epoch` corrente). Thread diferente
   ou epoch diferente ⇒ exceção, nenhuma escrita. Ao adquirir o mutex (normal ou abandonado), o escritor incrementa o
   `epoch` e o grava na âncora antes de qualquer registro; registros carregam o epoch (I5).
3. **Perda da thread** (exceção não tratada encerra a thread escritora com o processo vivo): o mutex é abandonado; o Agent
   marca a sessão `RecoveryRequired`, descarta a fila e não reutiliza nenhum pedido pendente; a reconciliação (por nova
   thread escritora do Agent ou pelo Recovery) trata `WAIT_ABANDONED` como queda e aplica §§3–4.
4. **Worker ativo:** o Recovery espera o mutex com prazo; se não o obtém, não escreve nada.
5. **Handoff limpo:** a thread escritora esvazia a fila, publica um registro `Handoff` (ou `Restored` final), libera o mutex
   na própria thread e termina; o Recovery obtém o mutex normalmente (`WAIT_OBJECT_0`), confirma que a última linha é
   `Handoff`/`Restored` e não há o que reconciliar.
6. **Escritor travado:** a thread viva, mas bloqueada, para de atualizar o heartbeat (que só ela escreve). Heartbeat
   expirado com o mutex detido ⇒ o Recovery **não** escreve e mostra o estado; o usuário pode encerrar o Agent, o que
   abandona o mutex e permite a transferência.

### 6.3. Falha da thread escritora no .NET (KGC-020)

- No .NET, exceção não tratada em qualquer thread **encerra o processo**; "thread morta com processo vivo" só ocorre se
  o código capturar a exceção no topo da thread. O contrato proíbe isso como forma de continuar: o topo da thread
  escritora captura, grava diagnóstico em log separado (melhor esforço, nunca no journal) e chama
  `Environment.FailFast`. O Agent inteiro termina, o sistema operacional marca o mutex como **abandonado** e o heartbeat
  para — o Recovery vê um sinal inequívoco de queda.
- **Nunca** liberar o mutex em `finally`, `using` ou `Dispose` nos caminhos de erro: isso faria uma queda parecer um
  handoff limpo (`WAIT_OBJECT_0`). `ReleaseMutex` só existe no caminho de handoff limpo (§6.2 item 5), depois do registro
  `Handoff`/`Restored`. `ReleaseMutex` chamado de outra thread lança exceção no .NET — usado como asserção de posse.
- A thread escritora é uma `Thread` dedicada (não do pool, `IsBackground = false`), consome uma fila síncrona e não usa
  `await` (continuações trocariam de thread e perderiam a posse).
- O Recovery trata `AbandonedMutexException` (o .NET a lança, mas concede o mutex) como "escritor morreu" e reconcilia
  pelas §§3–4 com um novo epoch.
- **Supervisão** dentro do Agent: a thread principal observa o heartbeat da escritora e `Thread.IsAlive`. Escritora
  travada além do prazo ⇒ sessão `Degraded`, nenhum pedido novo, aviso ao usuário. Não há abortar thread no .NET
  moderno; a única transferência forçada é encerrar o Agent (com confirmação do usuário), o que abandona o mutex.
- Testes exigidos (Fase 2, simulados com thread real e mutex nomeado): THR-FAILFAST (falha no topo ⇒ processo de teste
  filho termina e o mutex aparece abandonado ao pai), THR-NORELEASE (nenhum caminho de erro libera o mutex),
  JA-A7-P1/P2/P3 (queda após cada passo de §3.1).

## 7. Limites que o KGC não consegue garantir

Perda conjunta de journal e âncora; ABA em APIs sem notificação; escrita de terceiro dentro da janela leitura→escrita
(perdida sem rastro, §4.3); mudanças de plano de energia enquanto o Agent não escuta; estado interno de aplicativos
(fechamento não é ação, ADR 0012).

## 8. Decisões pendentes do proprietário

- **D-01:** restauração automática de prioridade/EcoQoS em R5 com o handle mantido desde o `Prepared`, aceitando ABA
  indetectável? Até a decisão: manual confirmada.
- **D-02:** manter o plano de energia indisponível no MVP (recomendado) ou investir na prova de exclusão global na Fase 3?

## 9. Testes exigidos antes do gate de ações reais

Listados em `docs/TEST_PLAN.md` (JA-*, TGT-*, REC-*, THR-*, CON-*), com a fase e o ambiente de cada um. Simulados com o
adaptador falso na Fase 2; reais em VM autorizada na Fase 3. Nenhum deles existe na Fase 0.

## Alternativas consideradas

SQLite (WAL): durável, mas dependência nativa; não resolve ABA nem perda conjunta. Um único arquivo com cabeçalho de
contagem regravado: mais simples, porém sem atomicidade da regravação no meio do arquivo. Mutex único `Global\` para tudo:
desnecessário para recursos de sessão e problemático entre usuários.
