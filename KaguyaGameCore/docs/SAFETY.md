# Segurança e reversibilidade

Requisitos desta página são **bloqueadores de release** (Plano Mestre v1.1, §4). Estado de implementação em cada item.
Revisado nas Revs 02 (KGC-003…006, 008) e 03 (KGC-012, 014, 015) da Fase 00 e na Fase 01 Rev 01 (leitura real).

## 1. Mutações que a versão atual pode fazer no sistema operacional

**Nenhuma.** A Fase 1 introduz P/Invoke **somente leitura** em `KGC.Platform.Windows` (ADR 0013): enumeração, consulta
de processos com `PROCESS_QUERY_LIMITED_INFORMATION`, tokens com `TOKEN_QUERY`, sensores de sistema e PDH. Nenhuma API de
alteração é declarada; nenhum assembly implementa porta mutante; os demais assemblies continuam sem P/Invoke — verificado
por `ArchitectureTests` e `PlatformWindowsArchitectureTests` (allowlist, direitos fixos no IL, lista de APIs mutantes).

Efeitos colaterais conhecidos e não mutantes: handles de consulta abertos e fechados durante a captura (impedem a
reutilização do PID enquanto abertos); uma consulta PDH em memória durante `kgc sensors`/`doctor`. Nada é gravado no
sistema; arquivos do projeto: `artifacts/` (ignorado pelo git), diretório temporário apenas durante testes, `bin/`, `obj/`.

`kgc plan --dry-run --live` usa o inventário real, mas a Fase 1 nunca obtém direito de alteração (`Access = QueryLimited`):
a política nega toda proposta com `InsufficientAccess` mesmo com sessão confirmada (`LiveInventoryPlanningTests`).

## 2. Ações reversíveis e sugestões (KGC-006, ADR 0012)

O executor fica limitado a ações reversíveis. Fechar aplicativos **não é ação**: não existe tipo de ação, campo de perfil
nem botão para isso; o KGC apenas sugere que o usuário feche um aplicativo por conta própria.

| Ação | Classificação | Estado |
|---|---|---|
| Prioridade AboveNormal do jogo confirmado | Reversível (garantias do ADR 0005 §5) | Planejável em dry-run; execução real na Fase 3 após gate |
| Prioridade BelowNormal em aplicativo autorizado | Reversível | Idem |
| EcoQoS (somente o bit de execução) | Reversível | Idem |
| Plano de energia existente | Reversível, recurso global | **Indisponível na política** (`GlobalResourceGate.Disabled`) até coordenação provada e autorização (D-02) |
| Fechar aplicativo | Irreversível | **Sugestão informativa** apenas |
| Pausar sincronização/download | Depende de integração | Sugestão até integração documentada com retorno verificável |

## 3. Política de proteção (`DefaultSafetyPolicy`) — implementada

Negação por padrão. Ordem de avaliação = precedência do plano mestre; o primeiro motivo de negação é reportado.

1. **Proteção do sistema** (não pode ser sobrescrita):
   alvo ausente · **identidade estrita** (PID, criação, caminho presente e igual, mesma sessão, dono conhecido e igual;
   `RequiredAttributeMissing`, `IdentityMismatch`, `IdentityContextMismatch`) · componente do KGC · categoria verificada
   protegida · nome protegido (imagem e arquivo do caminho) · **categoria sem verificação positiva** (`CategoryNotVerified`:
   só `UserApplication` é elegível) · sessão 0 ou outra sessão · dono diferente do usuário atual · elevado ou elevação
   indeterminada · acesso sem `PROCESS_SET_INFORMATION` · **estado anterior desconhecido ou diferente do snapshot tipado**
   (`PreviousStateUnknown`, `ObservedStateMismatch`) · estado proibido (High, RealTime, Idle, tipo incompatível) ·
   **transição não autorizada** (EcoQoS que altere qualquer bit além do de execução, ou transição nula).
2. **Veto do usuário** (nome normalizado ou caminho) e **preservação** (Discord e OBS por padrão + `protectedApps`).
3. **Perfil e sessão:** Diagnóstico nega tudo; Leve permite somente Normal → AboveNormal no jogo confirmado;
   Gamer+ permite Normal → BelowNormal e EcoQoS em caminhos exatos autorizados **somente com jogo confirmado**
   (`NoConfirmedSession`); anti-cheat `Unknown`/`Present` bloqueia ações no jogo.
4. Regras globais e heurísticas: ainda não existem (Fases 5–6).

Princípios: nomes só negam; autorização = identidade estrita + caminho exato + classificação positiva + estado tipado;
permissão da política nunca dispensa consentimento; a política é reavaliada imediatamente antes de cada execução real, com
o snapshot obtido **do mesmo handle** que fará a chamada (contrato para o adaptador da Fase 3).

## 4. Sessão confirmada (KGC-008, KGC-014)

Sem cadastro, com o jogo parado, com várias instâncias do mesmo executável (ambíguo) ou com um candidato por caminho cuja
identidade não é autorizável na sessão (`CandidateNotAuthorizable`: outra sessão, sessão 0, dono diferente ou
desconhecido, sem classificação positiva), não há sessão confirmada: o planejador não produz nenhuma proposta elegível, as
regras de segundo plano aparecem como `InformationalOnly` e o plano declara `sessionConfirmed: false`. A confirmação é
um objeto único (`SessionConfirmation`) usado pela política e pela CLI; se estiver incoerente com o perfil, o caminho, a
sessão ou o dono avaliados, a política nega tudo (`InconsistentSessionConfirmation`).

Plano de energia (KGC-015): antes de qualquer outra regra, a política exige `PowerPlanGate` com coordenação provada
(`ResourceCoordinationNotProven`) e autorização (`OwnerAuthorizationMissing`). O portão é desativado por padrão e não há
configuração que o abra no escopo atual.

## 5. Proibições da primeira versão (§4.1)

Prioridade RealTime/High automática; desativar Defender/VBS/HVCI/Firewall/UAC/Windows Update; desabilitar serviços em
massa; pagefile; `EmptyWorkingSet`; purge de standby list; bcdedit/HPET/timers; mitigação de segurança; injeção de DLL;
hooks; suspensão forçada; encerrar árvore de processos; overclock/undervolt; tweaks de registro não documentados; drivers;
ajustes globais permanentes; interferir em anti-cheat; comandos destrutivos como teste na máquina do proprietário.

## 6. Journal, reconciliação e coordenação — projetado (ADR 0005), implementação na Fase 2

- Intenção publicada de forma durável (linha do journal com flush **e** âncora com write-through) antes de mutar; se não
  puder gravar, não aplicar. Invariantes I1–I5 e tabela A0–A10 sem sobreposição para âncora à frente, coincidente ou atrás,
  hash incompatível, âncora ausente, resultado após intenção durável e entrada parcial (ADR 0005 §§2–3).
- Alvo morto (`TargetGone`) é distinto de alvo inacessível ou de identidade indeterminada, que mantém **pendência** e
  bloqueia o recurso (ADR 0005 §4.1).
- O read-back só confirma o valor no instante da leitura; não detecta escrita de terceiro dentro da janela leitura→escrita
  nem prova autoria (ADR 0005 §4.3).
- Toda escrita ocorre na thread dona do mutex de escritor, verificada por `WriterToken`; perda da thread, worker ativo,
  handoff limpo e escritor travado têm contrato explícito (ADR 0005 §6.2).
- **Comparar valores não prova titularidade.** A tabela de reconciliação (ADR 0005 §4.2) cobre `Prepared` com leitura
  igual ao anterior, ao pretendido ou a terceiro valor; perda de confirmação; read-back inesperado; `Applied` seguido de
  mudança externa (inclusive ABA); restauração interrompida; plano inexistente.
- Quando a titularidade é ambígua: registrar conflito, preservar o estado atual e bloquear novas mutações no recurso até
  resolução. Restauração automática em prioridade/EcoQoS sob possível ABA aguarda a decisão **D-01**; até lá, manual
  confirmada.
- Exclusão por recurso: recursos de processo com mutex de escritor por sessão; plano de energia (global) desativado até
  prova de exclusão no alcance real (D-02). Transferência Agent → Recovery pelo abandono do mutex; heartbeat expirado com
  mutex detido não autoriza escrita. Restauração só quando a última referência de jogo ativo é liberada.

O adaptador falso (`FakeProcessSystem`) fixa o contrato mínimo do executor: PID reutilizado → `TargetGone`; acesso negado →
`Denied`; alteração posterior → `Conflict`; rollback repetido → `AlreadyRestored`. Os testes de reconciliação e de concorrência são
pré-requisito do gate de ações reais (`docs/TEST_PLAN.md`: JA-*, TGT-*, REC-*, THR-*, CON-*).

## 7. Recuperação após falha — projetado, implementação na Fase 3

Recovery independente com heartbeat e timeout conservador; reconciliador ao próximo login/abertura; procedimento manual de
recuperação e prova de recuperação após kill do motor. Recuperação automática após reinício só depois de instalar (com
autorização) e testar um mecanismo de inicialização. Journal inválido ou perda de sufixo detectada → bloquear mutações,
preservar evidência, mostrar instruções; nunca adivinhar estado.

## 8. Procedimento de recuperação da Fase 0

Não há o que recuperar: nenhuma alteração de estado do sistema é feita. Para remover tudo o que a Fase 0 gera: apagar
`artifacts/`, `bin/` e `obj/` do projeto. O .NET SDK usado no ambiente de desenvolvimento em nuvem foi extraído em
`~/.dotnet` do contêiner efêmero (ADR 0008) e não existe na máquina do proprietário.
