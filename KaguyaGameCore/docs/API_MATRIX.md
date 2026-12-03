# Matriz de APIs

**Fase 0: nenhuma API do Windows é chamada.** Esta matriz é o plano de uso; cada linha será preenchida com versão
mínima do Windows, limitações observadas, licença (quando externa) e **resultado real de capability probe** na fase
correspondente. "Probe" = `NOT_RUN` até execução real autorizada.

Legenda de modo: **L** leitura · **M** mutação (exige journal, consentimento, compare-and-restore e autorização de teste real).

## APIs .NET usadas na Fase 0

| API | Uso | Modo | Observação |
|---|---|---|---|
| `System.Runtime.InteropServices.RuntimeInformation` | `kgc doctor`: SO, arquitetura, runtime | L | Sem dados pessoais |
| `System.Environment.ProcessorCount`, `Is64BitOperatingSystem` | `kgc doctor` | L | Pode refletir limite de contêiner/VM |
| `System.GC.GetGCMemoryInfo().TotalAvailableMemoryBytes` | `kgc doctor` | L | Memória visível ao runtime, não necessariamente a RAM física |
| `System.Diagnostics.Stopwatch` | Relógio monotônico (`SystemClock`) | L | |
| `System.Text.Json` | Perfis, fixtures, saída JSON | L | Modo estrito (ADR 0003) |
| `System.Diagnostics.Process` | **Somente** na ferramenta de dev `KGC.ReviewPackager` para executar `git` (somente leitura) | — | Proibido nos assemblies do produto (teste de arquitetura) |

## APIs Win32 planejadas

| API | Fase | Modo | Finalidade | Referência oficial | Probe |
|---|---|---|---|---|---|
| `OpenProcess` (`PROCESS_QUERY_LIMITED_INFORMATION`) | 1 | L | Handle mínimo para leitura | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-openprocess | NOT_RUN |
| `GetProcessTimes` | 1 | L | Instante de criação (identidade) e tempo de CPU | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocesstimes | NOT_RUN |
| `QueryFullProcessImageNameW` | 1 | L | Caminho do executável | learn.microsoft.com/windows/win32/api/winbase/nf-winbase-queryfullprocessimagenamew | NOT_RUN |
| `ProcessIdToSessionId` | 1 | L | Sessão do processo | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-processidtosessionid | NOT_RUN |
| `OpenProcessToken` + `GetTokenInformation` (`TokenUser`, `TokenElevation`) | 1 | L | Classe de proprietário e elevação (SID não armazenado) | learn.microsoft.com/windows/win32/api/securitybaseapi/nf-securitybaseapi-gettokeninformation | NOT_RUN |
| `GetSystemTimes` | 1 | L | CPU total | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-getsystemtimes | NOT_RUN |
| `GlobalMemoryStatusEx`, `GetPerformanceInfo` | 1 | L | RAM disponível, commit | learn.microsoft.com/windows/win32/api/sysinfoapi/nf-sysinfoapi-globalmemorystatusex | NOT_RUN |
| PDH (`PdhOpenQuery`, contadores de processador/disco) | 1 | L | CPU por núcleo, disco | learn.microsoft.com/windows/win32/perfctrs/using-the-pdh-functions-to-consume-counter-data | NOT_RUN |
| `GetPriorityClass` | 1 | L | Estado anterior de prioridade | learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-getpriorityclass | NOT_RUN |
| `GetProcessInformation` (`ProcessPowerThrottling`) | 1 | L | Estado anterior de EcoQoS (máscaras) | learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocessinformation | NOT_RUN |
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
