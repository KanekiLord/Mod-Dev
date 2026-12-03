# REVIEW_SUMMARY — Fase 01, Revisão 01

```
FASE: 01 | REVISÃO: 01
STATUS: READY_FOR_REVIEW (implementação somente leitura; validação real no Windows pendente)
BUILD: PASS — scripts/build.sh 01 01 (dotnet restore --locked-mode; dotnet build -c Release): 0 avisos, 0 erros
TESTES: 424 executados, 419 passaram, 0 falharam, 5 ignorados (NOT_RUN: 4 WindowsReadOnly + 1 junction — exigem Windows)
        KGC.UnitTests 294 (294 aprovados); KGC.IntegrationTests 130 (125 aprovados, 5 ignorados)
MUTAÇÕES REAIS NO WINDOWS: nenhuma (e nenhuma execução no Windows nesta revisão)
RISCOS E PENDÊNCIAS: seções 7 e 8; decisões D-01, D-02, D-03 abertas
PRÓXIMO PASSO: aguardar auditoria da Kaguya. Nada além da Fase 1 foi iniciado.
```

## 1. Identificação

| Campo | Valor |
|---|---|
| Fase / revisão | 01 — Diagnóstico / Rev 01 |
| Versão do projeto | 0.1.0 (`0.1.0-fase01`) |
| Especificação | Plano Mestre v1.2 (`docs/spec/`, SHA-256 `142c33953b88c5f57d8a7558f14bf40eb57c639278f55de402c7cf87ff29b7ac`) |
| Gate de entrada | Fase 00 Rev 03 **APROVADA COM RESSALVAS** (Kaguya, 2026-12-03) + autorização do proprietário (2026-11-30) — `docs/reviews/Fase_00_Rev_03/DECISOES.md` |
| Commit base (diff) | `6673af6` — commit do pacote da Fase 00 Rev 03 |
| Commits desta revisão | `bd2184d` (ressalvas KGC-016…021), `13697e7`, `1d7fb2f`, `7594a27`, `778abad`, `d29d2d4` (Fase 1); commit do pacote em `REVIEW_MANIFEST.json` |
| Snapshot | `sourceSnapshot: git-commit` — fontes lidas dos objetos do commit do pacote |
| Ambiente | Contêiner Linux efêmero na nuvem (Ubuntu 24.04.5, x64); **não** é o Windows do proprietário (ADR 0008) |
| SDK efetivo | .NET SDK 10.0.404 / runtime 10.0.15 (`evidence/dotnet-info.txt`) |

## 2. Objetivo

Implementar o diagnóstico **somente leitura** do §12/§15: inventário de processos, identidade verificada, detecção manual de
jogo com inventário real, sensores de CPU/RAM/disco e CLI `doctor`/`inventory`; tratar as ressalvas KGC-016…021; documentar
o que foi medido, o que depende do Windows e o que permanece simulado.

## 3. O que foi medido, o que depende do Windows e o que é simulado

| Categoria | Itens | Como foi verificado |
|---|---|---|
| **Medido neste ambiente** (execução real, contêiner Linux) | Build (0 avisos/erros); 419 testes aprovados; allowlist P/Invoke, direitos `0x1000`/`0x0008` no IL (validado por mutação: `0x1400` reprova), tamanho das estruturas x64; CLI fora do Windows retorna código 3 sem simular; `doctor` schemaVersion 2; verificação de vulnerabilidades (nenhuma) | `evidence/build.log`, `test.log`, `test-results/`, `cli-*.txt`, `environment.json`, `vulnerable-packages.txt` |
| **Simulado** (leitor nativo falso, dados sintéticos) | Montagem do inventário (identidade pelo mesmo handle, encerrado durante a leitura, acesso negado, atributos ilegíveis, enumeração defasada); classificação (ADR 0014); detecção manual → planejador com inventário "real"; CPU por processo; conversão de contadores; privacidade da saída | `FakeNativeReader`, testes listados no `TEST_PLAN.md` (Fase 1). **Não comprovam comportamento real do Windows** |
| **Depende do Windows — NOT_RUN** | Chamadas nativas reais (Toolhelp32, `OpenProcess`, token, `GetProcessInformation`, `K32GetProcessMemoryInfo`, PDH...); códigos de erro reais; contadores PDH disponíveis; elevação real; `kgc inventory`/`sensors`/`plan --live`/sondagens do `doctor`; `WindowsReadOnlyTests`; scripts `.ps1` | Pendente de execução autorizada: `scripts/test-windows-readonly.ps1` e comandos da seção 10 |

## 4. Matriz da entrega

Rastreabilidade (arquivo → teste → resultado → commit) em `RASTREABILIDADE.md`.

| Item | Resumo | Resultado |
|---|---|---|
| Plataforma somente leitura (ADR 0013) | `KGC.Platform.Windows` (`net10.0` + `SupportedOSPlatform`), `LibraryImport`, `SafeHandle`; allowlist; `OpenProcess`/`OpenProcessToken` privados com ponto único e direito fixo | PASS (arquitetura); execução NOT_RUN |
| Inventário e identidade | Toolhelp32 (não confiável) + leituras pelo **mesmo** handle `QUERY_LIMITED`: criação, caminho, sessão, dono (SID descartado), elevação, prioridade, EcoQoS, CPU, memória; `Access = QueryLimited` | PASS (simulado); real NOT_RUN |
| Classificação (ADR 0014) | 11 regras em ordem; só a última dá `UserApplication`; nomes só restringem; sem Authenticode | PASS (simulado) |
| Detecção manual | `plan --dry-run --live`: caminho exato do perfil sobre o inventário real; confirmado ⇒ ainda nada elegível (`InsufficientAccess`) | PASS (simulado); real NOT_RUN |
| Sensores CPU | Total (`GetSystemTimes`), núcleo (PDH), frequência nominal/razão/efetiva estimada, por processo (pareado por identidade, normalizado por `GetActiveProcessorCount`) | PASS (cálculos); real NOT_RUN |
| Sensores RAM | Total/disponível/carga, commit usado/limite, working set e bytes privados por processo, páginas de entrada/s | PASS (conversão); real NOT_RUN |
| Sensores disco | PDH `PhysicalDisk`: leitura/escrita B/s, latência ms, fila, ocupado % | PASS (conversão); real NOT_RUN |
| CLI | `inventory` (caminhos abreviados, `--cpu-interval-ms`), `sensors`, `doctor` v2, `plan --live`; códigos 3/4 | PASS (contrato e fora do Windows) |
| Ressalvas KGC-016…021 | Ver `RASTREABILIDADE.md` | PASS; KGC-020 design |

## 5. APIs utilizadas (todas de leitura) e referências oficiais

Tabela completa com direito exigido e link em `docs/API_MATRIX.md` (seção "APIs Win32 em uso na Fase 1"):
kernel32 `CreateToolhelp32Snapshot`/`Process32FirstW`/`Process32NextW`, `OpenProcess` (QUERY_LIMITED), `CloseHandle`,
`GetProcessTimes`, `QueryFullProcessImageNameW`, `ProcessIdToSessionId`, `GetPriorityClass`, `GetProcessInformation`
(`ProcessPowerThrottling`), `K32GetProcessMemoryInfo`, `GetSystemTimes`, `GetActiveProcessorCount`, `GlobalMemoryStatusEx`,
`K32GetPerformanceInfo`; advapi32 `OpenProcessToken` (TOKEN_QUERY), `GetTokenInformation`, `EqualSid`, `IsWellKnownSid`,
`GetLengthSid`; user32 `GetForegroundWindow`, `GetWindowThreadProcessId`; pdh `PdhOpenQueryW`, `PdhAddEnglishCounterW`,
`PdhCollectQueryData`, `PdhGetFormattedCounterArrayW`, `PdhGetFormattedCounterValue`, `PdhCloseQuery`.
Referências: learn.microsoft.com/windows/win32/procthread/process-security-and-access-rights e as páginas de cada função
listadas na matriz.

## 6. Dependências novas, decisões e ADRs

- Dependências NuGet novas: **nenhuma** (`LibraryImport` é gerado pelo SDK). Vulnerabilidades: nenhuma
  (`evidence/vulnerable-packages.txt`, H-08 confirmada).
- ADRs novos: 0013 (plataforma somente leitura), 0014 (classificação verificada). Atualizados: ARCHITECTURE, API_MATRIX,
  SAFETY, THREAT_MODEL (T37–T42), TEST_PLAN, ROADMAP, CHANGELOG, README.
- Hipóteses novas: H-27…H-36 (destaques: H-28 direito exigido por `GetProcessInformation(ProcessPowerThrottling)`;
  H-29 alvo `net10.0`; H-33 opt-in dos testes reais; H-35 nomes de imagem na saída; H-36 sem Authenticode).
- Contratos: `doctor --json` passou a `schemaVersion` 2; novos `inventory --json` e `sensors --json` (`schemaVersion` 1);
  `MetricUnit.Ratio` e `CountPerSecond`; códigos de saída 3 e 4.

## 7. Riscos

- **Nada foi executado no Windows.** Layout, assinaturas P/Invoke e códigos de erro estão verificados apenas
  estaticamente/por teste de layout; a primeira execução real pode revelar falhas (por exemplo, H-28 → EcoQoS nulo).
- Classificação positiva sem Authenticode (ADR 0014, H-36): não autoriza nada sozinha, mas precisa de avaliação antes de
  ações reais.
- A saída local de `kgc inventory` contém nomes de imagem de processos (H-35); por isso não entra em evidências.
- KGC-020 (ordem do `NotApplied` e falha da thread escritora) continua em design até os testes JA/THR das Fases 2–3.

## 8. Não executado (NOT_RUN) e implementado mas não validado

| Item | Fase / ambiente exigido | Motivo |
|---|---|---|
| `WindowsReadOnlyTests` (4) | Fase 1 / Windows real, opt-in, sem administrador | Ambiente Linux; ignorados com `NOT_RUN: exige Windows real.` |
| `kgc inventory`, `sensors`, `plan --live`, sondagens do `doctor` | Fase 1 / Windows | Fora do Windows retornam 3 (`evidence/cli-*.txt`) |
| `scripts/*.ps1` (inclui `test-windows-readonly.ps1`, `collect-diagnostics.ps1`) | Fase 1 / Windows | Sem Windows/PowerShell |
| Junction nativa no empacotador | Fase 0 / Windows | Idem |
| JA-*, TGT-*, REC-*, THR-*, CON-* (inclui KGC-020) | Fases 2–3 | Dependem de journal/executor |
| TRX, cobertura | — | H-07; cobertura é auxiliar |

**Implementado mas não validado em execução real:** todo `KGC.Platform.Windows` (leitor, handle de consulta, leitor de
token, sensores/PDH) e os caminhos Windows da CLI (`WindowsDiagnostics`, `WindowsProbes`).

## 9. Mudanças de estado no SO que esta versão pode fazer · consentimentos · recuperação

Nenhuma mutação: só abre/fecha handles de consulta e uma consulta PDH em memória. Não há consentimento a pedir nem estado
a recuperar (`docs/SAFETY.md` §1).

## 10. Comandos reais executados

```bash
scripts/build.sh 01 01               # → evidence/build.log (exit=0)
scripts/test.sh 01 01                # → evidence/test.log, evidence/test-results/*/net10.0_x64/tests.{ctrf.json,junit.xml} (exit=0)
scripts/collect-diagnostics.sh 01 01 # → evidence/environment.json, dotnet-info.txt, vulnerable-packages.txt, cli-inventory.txt, cli-sensors.txt
dotnet src/KGC.Cli/bin/Release/net10.0/kgc.dll plan --dry-run [--json] --snapshot ... --profile ...  # → evidence/cli-plan-dry-run.{txt,json}
dotnet src/KGC.Cli/bin/Release/net10.0/kgc.dll plan --dry-run --live --profile ...                   # → evidence/cli-plan-live.txt (exit=3)
dotnet src/KGC.Cli/bin/Release/net10.0/kgc.dll doctor                                                # → evidence/cli-doctor.txt
scripts/export-review.sh 01 01 6673af6
```

Nota: o build e os testes rodaram no commit `d29d2d4`; o commit do pacote acrescenta somente documentação de revisão e a
correção de captura do código de saída em `scripts/collect-diagnostics.sh` (que gerou `cli-*.txt`). Nenhum fonte de produto
ou teste mudou depois da execução.

Verificação externa após gerar: `sha256sum -c`, `unzip -t`, hash de cada arquivo do manifesto, parsers Python em todo
XML/JSON de `evidence/`, contagens JUnit × CTRF e restore/build/test a partir do conteúdo extraído do ZIP.

## 11. Reprodução e validação no Windows (para o proprietário, quando autorizar)

```powershell
./scripts/build.ps1 -Phase 01 -Revision 01
./scripts/test.ps1 -Phase 01 -Revision 01
./scripts/test-windows-readonly.ps1 -Phase 01 -Revision 01   # somente leitura, sem administrador
./scripts/collect-diagnostics.ps1 -Phase 01 -Revision 01
dotnet src/KGC.Cli/bin/Release/net10.0/kgc.dll inventory      # saída local; não anexar se houver nomes pessoais (H-35)
dotnet src/KGC.Cli/bin/Release/net10.0/kgc.dll plan --dry-run --live --profile <perfil.json>
```

## 12. Questões para Kaguya

1. O alvo `net10.0` com `[SupportedOSPlatform("windows")]` (em vez de `net10.0-windows`) é aceitável (H-29)?
2. Se `GetProcessInformation(ProcessPowerThrottling)` exigir `PROCESS_QUERY_INFORMATION`, manter EcoQoS como desconhecido
   na Fase 1 (sem ampliar direitos) é o comportamento desejado (H-28)?
3. A classificação positiva sem Authenticode (ADR 0014) é suficiente para a Fase 1, com `WinVerifyTrust` avaliado antes das
   ações reais?
4. A prova estrutural por IL (ponto único + constante) atende ao critério "nenhum handle com direitos de escrita", ou é
   exigido também um teste real que tente operação mutante com o handle e observe `ERROR_ACCESS_DENIED`?
5. Os testes reais somente leitura devem continuar com opt-in explícito (H-33)?

## 13. Próximos passos (não autorizados)

Validação real da Fase 1 no Windows de referência mediante autorização; depois, liberação técnica e autorização para a
Fase 2 (journal, consentimento, recovery simulado). Nada da Fase 2 foi iniciado.
