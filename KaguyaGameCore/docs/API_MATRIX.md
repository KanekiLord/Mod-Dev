# Matriz de APIs

**Fase 1: somente APIs de leitura do Windows**, declaradas em `src/KGC.Platform.Windows/NativeMethods.cs` e fixadas pela
allowlist de `PlatformWindowsArchitectureTests` (ADR 0013). Nenhuma foi executada neste ambiente (contêiner Linux): a coluna
"Probe" fica `NOT_RUN` até a execução real autorizada (`scripts/test-windows-readonly.ps1`, `kgc doctor` no Windows).

Legenda de modo: **L** leitura · **M** mutação (exige journal, consentimento, compare-and-restore e autorização de teste real).

## APIs Win32 em uso na Fase 1 (allowlist somente leitura)

| DLL!entrada | Uso no KGC | Direito exigido | Modo | Referência oficial | Probe |
|---|---|---|---|---|---|
| `kernel32!CreateToolhelp32Snapshot`, `Process32FirstW`, `Process32NextW` | Enumeração (PID, pai, threads, nome — não confiável) | — | L | learn.microsoft.com/windows/win32/api/tlhelp32/nf-tlhelp32-createtoolhelp32snapshot | NOT_RUN |
| `kernel32!OpenProcess` | Único ponto `OpenProcessForQuery`, handle não herdável | `PROCESS_QUERY_LIMITED_INFORMATION` (0x1000) | L | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-openprocess ; learn.microsoft.com/windows/win32/procthread/process-security-and-access-rights | NOT_RUN |
| `kernel32!CloseHandle` | Liberação do próprio handle (SafeHandle) | — | L | learn.microsoft.com/windows/win32/api/handleapi/nf-handleapi-closehandle | NOT_RUN |
| `kernel32!GetProcessTimes` | Instante de criação (identidade) e CPU kernel/usuário | QUERY_LIMITED | L | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocesstimes | NOT_RUN |
| `kernel32!QueryFullProcessImageNameW` | Caminho Win32 do executável (flags 0) | QUERY_LIMITED | L | learn.microsoft.com/windows/win32/api/winbase/nf-winbase-queryfullprocessimagenamew | NOT_RUN |
| `kernel32!ProcessIdToSessionId` | Sessão (chamado com o handle aberto) | — | L | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-processidtosessionid | NOT_RUN |
| `kernel32!GetPriorityClass` | Classe de prioridade | QUERY_LIMITED | L | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-getpriorityclass | NOT_RUN |
| `kernel32!GetProcessInformation` (`ProcessPowerThrottling`) | Máscaras de EcoQoS | **a confirmar** (H-28) | L | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocessinformation | NOT_RUN |
| `kernel32!K32GetProcessMemoryInfo` | Working set e bytes privados (`PROCESS_MEMORY_COUNTERS_EX`) | QUERY_LIMITED (Windows 8.1+) | L | learn.microsoft.com/windows/win32/api/psapi/nf-psapi-getprocessmemoryinfo | NOT_RUN |
| `kernel32!GetSystemTimes` | CPU total (deltas) | — | L | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-getsystemtimes | NOT_RUN |
| `kernel32!GetActiveProcessorCount(ALL_PROCESSOR_GROUPS)` | Normalização da CPU por processo | — | L | learn.microsoft.com/windows/win32/api/winbase/nf-winbase-getactiveprocessorcount | NOT_RUN |
| `kernel32!GlobalMemoryStatusEx` | RAM total/disponível, carga | — | L | learn.microsoft.com/windows/win32/api/sysinfoapi/nf-sysinfoapi-globalmemorystatusex | NOT_RUN |
| `kernel32!K32GetPerformanceInfo` | Commit usado/limite (páginas × tamanho da página) | — | L | learn.microsoft.com/windows/win32/api/psapi/nf-psapi-getperformanceinfo | NOT_RUN |
| `advapi32!OpenProcessToken` | Único ponto `OpenTokenForQuery` | `TOKEN_QUERY` (0x0008) | L | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-openprocesstoken | NOT_RUN |
| `advapi32!GetTokenInformation` (`TokenUser`, `TokenElevation`) | Dono (SID descartado) e elevação | TOKEN_QUERY | L | learn.microsoft.com/windows/win32/api/securitybaseapi/nf-securitybaseapi-gettokeninformation | NOT_RUN |
| `advapi32!EqualSid`, `IsWellKnownSid`, `GetLengthSid` | Classe do dono sem armazenar SID | — | L | learn.microsoft.com/windows/win32/api/securitybaseapi/nf-securitybaseapi-iswellknownsid | NOT_RUN |
| `user32!GetForegroundWindow`, `GetWindowThreadProcessId` | PID em primeiro plano (indicativo; não encerra sessão) | — | L | learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getforegroundwindow | NOT_RUN |
| `pdh!PdhOpenQueryW`, `PdhAddEnglishCounterW`, `PdhCollectQueryData`, `PdhGetFormattedCounterArrayW`, `PdhGetFormattedCounterValue`, `PdhCloseQuery` | Contadores por núcleo, disco físico, paginação, frequência | — | L | learn.microsoft.com/windows/win32/perfctrs/using-the-pdh-functions-to-consume-counter-data ; learn.microsoft.com/windows/win32/api/pdh/nf-pdh-pdhaddenglishcounterw | NOT_RUN |

Contadores PDH (nomes em inglês): `\Processor(*)\% Processor Time`, `\PhysicalDisk(*)\Disk Read Bytes/sec`,
`\PhysicalDisk(*)\Disk Write Bytes/sec`, `\PhysicalDisk(*)\Avg. Disk sec/Transfer`, `\PhysicalDisk(*)\Current Disk Queue Length`,
`\PhysicalDisk(*)\% Idle Time`, `\Memory\Pages Input/sec`, `\Processor Information(_Total)\% Processor Performance`,
`\Processor Information(_Total)\Processor Frequency`.

Códigos esperados (a confirmar por probe): `ERROR_INVALID_PARAMETER` (87) ao abrir PID encerrado ⇒ "encerrado durante a
leitura"; `ERROR_ACCESS_DENIED` (5) em processos protegidos/de outros usuários ⇒ "sem identidade" ou atributo nulo;
`ERROR_PARTIAL_COPY` (299) possível em leituras de caminho. Nenhum desses casos lança exceção não controlada.

## APIs .NET usadas pelo produto

| API | Uso | Modo | Observação |
|---|---|---|---|
| `System.Runtime.InteropServices.RuntimeInformation` | `kgc doctor`: SO, arquitetura, runtime | L | Sem dados pessoais |
| `System.Environment.ProcessorCount`, `Is64BitOperatingSystem` | `kgc doctor` | L | Pode refletir limite de contêiner/VM |
| `System.GC.GetGCMemoryInfo().TotalAvailableMemoryBytes` | `kgc doctor` | L | Memória visível ao runtime, não necessariamente a RAM física |
| `System.Diagnostics.Stopwatch` | Relógio monotônico (`SystemClock`) | L | |
| `System.Environment.GetFolderPath`, `AppContext.BaseDirectory`, `Environment.ProcessId` | Fase 1: raízes para abreviar caminhos, diretório do KGC e PID próprio (classificação) | L | Raízes nunca são exibidas; só os marcadores (`%USERPROFILE%`...) |
| `System.Text.Json` | Perfis, fixtures, saída JSON | L | Modo estrito (ADR 0003) |
| `System.Diagnostics.Process` | **Somente** na ferramenta de dev `KGC.ReviewPackager` para executar `git` (somente leitura) | — | Proibido nos assemblies do produto (teste de arquitetura) |

## APIs Win32 planejadas para fases seguintes

| API | Fase | Modo | Finalidade | Referência oficial | Probe |
|---|---|---|---|---|---|
| `SetPriorityClass` | 3 | M | AboveNormal (jogo) / BelowNormal (autorizado) | learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-setpriorityclass | NOT_RUN |
| `SetProcessInformation` (`ProcessPowerThrottling`) | 3 | M | EcoQoS com leitura-modificação-escrita preservando bits | learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-setprocessinformation ; learn.microsoft.com/en-us/windows/win32/procthread/quality-of-service | NOT_RUN |
| `PowerEnumerate`, `PowerGetActiveScheme`, `PowerReadFriendlyName` | 3 | L | Listar/ler planos (liberar memória com `LocalFree`) | learn.microsoft.com/en-us/windows/win32/power/managing-power-schemes | NOT_RUN |
| `PowerSetActiveScheme` | 3 | M | Aplicar plano existente, com autorização separada | idem | NOT_RUN |
| DXGI (`CreateDXGIFactory1`, `IDXGIAdapter3::QueryVideoMemoryInfo`) | 4 | L | Adaptadores, VRAM por LUID | learn.microsoft.com/windows/win32/api/dxgi1_4/nf-dxgi1_4-idxgiadapter3-queryvideomemoryinfo | NOT_RUN |
| PDH `GPU Engine`, `GPU Process Memory` | 4 | L | Uso por engine/PID/LUID sem somar percentuais indevidamente | documentação de contadores de GPU do Windows (localizar na Fase 4) | NOT_RUN |
| ETW / PresentMon (versão fixada) | 4 | L | Frametime externo, sem injeção | github.com/GameTechDev/PresentMon (licença e suporte OpenGL/Vulkan a verificar) | NOT_RUN |
| NVML/NVAPI (opcional) | 4 | L | Temperatura/potência/frequência com capability probe | documentação NVIDIA (licença a verificar; GT 1030 sem suporte presumido) | NOT_RUN |

## Garantias de reconciliação por API (KGC-004, KGC-012)

Resumo do ADR 0005 §§4–5 — a confirmar por prova em VM antes de qualquer mutação real:

| API | Compare-and-swap | Notificação de mudança | ABA detectável | Read-back garante | Restauração automática |
|---|---|---|---|---|---|
| `SetPriorityClass` | Não | Não | Não | Só o valor no instante da leitura | Pendente de D-01 (até lá, manual confirmada) |
| `SetProcessInformation(ProcessPowerThrottling)` | Não | Não | Não | Idem | Pendente de D-01; só o bit EcoQoS |
| `PowerSetActiveScheme` | Não | `PowerSettingRegisterNotification(GUID_ACTIVE_POWERSCHEME)` só enquanto o Agent escuta; assíncrona, pode agrupar, não identifica o autor | Parcial | Idem | **Indisponível** (portão de recurso global, D-02) |

Classificação do alvo na reconciliação (ADR 0005 §4.1): `OpenProcess` com `ERROR_INVALID_PARAMETER` e PID ausente da
enumeração ⇒ morto; PID presente com criação diferente ⇒ reutilizado (morto); `ERROR_ACCESS_DENIED` ou atributos parciais ⇒
inacessível/indeterminado (pendência, nunca `TargetGone`). Códigos a confirmar por capability probe na Fase 1.

## APIs usadas pela ferramenta de empacotamento (não distribuída)

| API | Uso | Plataforma | Estado |
|---|---|---|---|
| `System.Diagnostics.Process` | `git` somente leitura, com limite de bytes e prazo (`BoundedProcess`) | todas | Executado (Linux) |
| `System.Threading.Mutex` nomeado | Uma geração por destino | todas | Executado (Linux) |
| `FindFirstFileW` (`dwReserved0` = marca do reparse point) | Classificar junction nativa × link simbólico | Windows | **NOT_RUN** |

## APIs explicitamente fora de escopo

`TerminateProcess`/`WM_CLOSE` para fechar aplicativos (fechamento é sugestão, ADR 0012), `SetProcessAffinityMask`/CPU sets (experimento futuro), Job Objects em processos de terceiros, `SetProcessWorkingSetSize`/
`EmptyWorkingSet`, `NtSetSystemInformation` (standby purge), prioridade de I/O por APIs NT não documentadas,
`bcdedit`, APIs de driver, `SuspendThread`/`NtSuspendProcess`, `TerminateProcess` em árvore, `CreateRemoteThread`/injeção.
