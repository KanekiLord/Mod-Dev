# ADR 0013 — Plataforma Windows somente leitura (Fase 1)

**Status:** Proposto (Fase 1 Rev 01) · **Data:** 2026-12-03
**Referência:** Plano Mestre v1.2 §§3, 5.1, 5.2, 5.4, 12, 15; CLAUDE.md (QUERY_LIMITED/TOKEN_QUERY); ADR 0003, 0008

## Contexto
A Fase 1 exige inventário real de processos, identidade verificada e sensores de CPU/RAM/disco **sem nenhuma mutação**.
Até a Fase 0 nenhum assembly do produto tinha P/Invoke. É preciso introduzir interop nativo de forma que a ausência de
mutação seja **provável por teste**, não apenas por revisão, e que o desenvolvimento continue possível no contêiner Linux
(ADR 0008), onde as chamadas não podem ser executadas.

## Decisão

### Projeto e alvo
- Novo projeto `src/KGC.Platform.Windows`, alvo **`net10.0`** (não `net10.0-windows`), com todas as classes nativas
  marcadas `[SupportedOSPlatform("windows")]`. O analisador CA1416 obriga guarda `OperatingSystem.IsWindows()` em cada
  chamada; os testes de arquitetura e de layout rodam em qualquer SO. `net10.0-windows` seria exigido só para APIs do
  Windows Desktop (WPF/WinForms), que não são usadas.
- Interop por `LibraryImport` (gerado em tempo de compilação, sem marshalling em tempo de execução), `SafeHandle` para todo
  handle do kernel e da PDH, `SetLastError` e `Marshal.GetLastPInvokeError()`. `Marshal` só é permitido neste assembly.
- Referências: `KGC.Platform.Windows → KGC.Application → KGC.Domain`. Domain, Application e Infrastructure não referenciam
  a plataforma. A CLI é a raiz de composição e referencia a plataforma (substitui a regra da Fase 0 "CLI não referencia
  Platform").

### Allowlist somente leitura
As únicas entradas P/Invoke declaradas estão em `docs/API_MATRIX.md` (seção Fase 1) e na allowlist de
`PlatformWindowsArchitectureTests`. Acrescentar uma entrada exige ADR e revisão. Um segundo teste lista APIs mutantes
conhecidas (SetPriorityClass, SetProcessInformation, TerminateProcess, EmptyWorkingSet, PowerSetActiveScheme, RegSetValueExW,
CreateRemoteThread, AdjustTokenPrivileges...) e falha se qualquer uma aparecer.

### Direitos de acesso fixos
- Processo: somente `PROCESS_QUERY_LIMITED_INFORMATION` (0x1000). Token: somente `TOKEN_QUERY` (0x0008). Os enums
  `ProcessAccessRights`/`TokenAccessRights` contêm apenas esses valores.
- `OpenProcess` e `OpenProcessToken` são **privados** em `NativeMethods`; o único acesso é por `OpenProcessForQuery` e
  `OpenTokenForQuery`, que fixam o direito. Um teste decodifica o IL do assembly e exige que cada função seja chamada por
  um único ponto, com a constante exata empilhada (verificado por mutação: trocar para `0x1400` reprova o teste).
- Handles nunca são herdáveis. `CloseHandle` (dono do próprio handle) e `PdhCloseQuery` são as únicas liberações.

### Identidade verificada pelo mesmo handle
Todas as leituras de um processo (instante de criação, caminho, sessão, dono, elevação, prioridade, EcoQoS, CPU e memória)
usam o **mesmo** handle aberto. Enquanto o handle existe, o objeto de processo permanece referenciado e o PID não pode ser
reutilizado; `ProcessIdToSessionId` recebe o PID, mas é chamado com o handle aberto pelo mesmo motivo. A enumeração
(Toolhelp32) é tratada como não confiável: o nome exibido vem do caminho lido pelo handle.

### SIDs e privacidade
O SID do dono é lido (`TokenUser`), comparado com o do próprio processo (`EqualSid`) e com SIDs bem conhecidos
(`IsWellKnownSid`: LocalSystem, LocalService, NetworkService) e descartado: só a classe `ProcessOwnerKind` sai da plataforma.
Linha de comando, ambiente, módulos e memória de outros processos **não** são lidos (nenhum `PROCESS_VM_READ`).
Caminhos são abreviados na saída (`PathPrivacy`: raízes conhecidas viram `%WINDIR%`, `%USERPROFILE%`...; qualquer
`X:\Users\<nome>` vira `<usuário>`).

### Sensores
- CPU total: `GetSystemTimes` (deltas; kernel inclui ocioso). Por núcleo: PDH `\Processor(*)\% Processor Time`.
  Frequência: PDH `\Processor Information(_Total)\Processor Frequency` (nominal, MHz) e `% Processor Performance` (razão;
  efetiva estimada = nominal × razão).
- CPU por processo: Δ(kernel+usuário) ÷ (Δtempo real × processadores lógicos) entre duas capturas pareadas por identidade;
  processadores lógicos por `GetActiveProcessorCount(ALL_PROCESSOR_GROUPS)` (não afetado pela afinidade do KGC).
- Memória: `GlobalMemoryStatusEx`, `K32GetPerformanceInfo` (commit); por processo `K32GetProcessMemoryInfo` (working set e
  bytes privados). Paginação: PDH `\Memory\Pages Input/sec` (falhas graves com leitura de disco, não qualquer page fault).
- Disco: PDH `\PhysicalDisk(*)` (leitura/escrita B/s, latência `Avg. Disk sec/Transfer` em ms, fila, ocupado = 100 − %Idle).
- Contadores PDH adicionados por `PdhAddEnglishCounterW` (independente do idioma do Windows). Taxas exigem duas coletas:
  a primeira coleta é base; ausência vira `SampleQuality.Unavailable` com motivo, nunca zero.

### CLI
`kgc inventory`, `kgc sensors`, `kgc plan --dry-run --live` e o `doctor` (schemaVersion 2, sondagens) constroem apenas
leitores. Fora do Windows os comandos reais terminam com código 3 (plataforma sem suporte), sem simular resultado.

### Testes reais
Categoria `WindowsReadOnly` (somente leitura) com opt-in explícito `KGC_RUN_WINDOWS_READONLY=1`, definido por
`scripts/test-windows-readonly.ps1`. Sem o opt-in os testes são ignorados e relatados como **NOT_RUN**.

## Alternativas consideradas
- `System.Diagnostics.Process`: proibido no produto (teste de arquitetura); abre handles com direitos maiores que o
  necessário em algumas propriedades e não expõe sessão/dono/EcoQoS de forma verificável.
- `EnumProcesses` (psapi) em vez de Toolhelp32: só PIDs; Toolhelp também traz PID do pai e contagem de threads. Ambos são
  instantâneos não confiáveis; a identidade vem do handle.
- WMI/CIM: dependência de serviço, custo alto, sem garantia de identidade por handle.
- `NtQuerySystemInformation`: API não documentada para esse uso; fora de escopo.
- `net10.0-windows`: impediria compilar e testar a arquitetura no contêiner Linux sem ganho de segurança.

## Consequências
- A ausência de mutação deixa de depender de revisão: allowlist, direitos fixos no IL e layout estão sob teste.
- Comportamento real (códigos de erro, acesso a processos protegidos, contadores PDH disponíveis, direito exigido por
  `GetProcessInformation(ProcessPowerThrottling)`) só é confirmado no Windows: **NOT_RUN** até a execução autorizada
  (HYPOTHESES H-28 a H-32).
- Processos protegidos (PPL) e de outros usuários aparecem como "sem identidade" ou com atributos desconhecidos — nunca
  elegíveis a ações.
