# REVIEW_SUMMARY — Fase 00, Revisão 01

```
FASE: 00 | REVISÃO: 01
STATUS: READY_FOR_REVIEW
BUILD: PASS — scripts/build.sh 00 01 (dotnet restore --locked-mode; dotnet build -c Release): 0 avisos, 0 erros
TESTES: 198 executados, 198 passaram, 0 falharam, 0 ignorados (KGC.UnitTests 173, KGC.IntegrationTests 25)
        Não executados: tudo que depende de Windows (ver seção 8)
MUTAÇÕES REAIS NO WINDOWS: nenhuma (nenhuma execução em Windows; o código não contém caminho de mutação)
RISCOS E PENDÊNCIAS: seção 7 e 8
PRÓXIMO PASSO: aguardar auditoria de Kaguya antes de avançar.
```

## 1. Identificação

| Campo | Valor |
|---|---|
| Fase / revisão | 00 — Fundação / Rev 01 (primeira entrega) |
| Versão do projeto | 0.0.1 (`0.0.1-fase00`) |
| Commit base | `1ef8f38` — commit inicial do repositório (antes do KGC) |
| Commit atual | campo `commit` de `REVIEW_MANIFEST.json` (o pacote só é gerado com árvore limpa) |
| Diff | `changes/diff.patch` e `changes/changed-files.txt` contra o commit base (todos os arquivos são novos) |
| Ambiente | Contêiner Linux efêmero na nuvem (Ubuntu 24.04.5, x64) — **não** é o Windows do proprietário (ADR 0008) |
| SDK | .NET SDK 10.0.404 / runtime 10.0.15, instalado com aprovação do proprietário (tarball oficial, SHA-512 conferido) |

## 2. Objetivo da fase

Fundação verificável sem nenhuma mutação no sistema: inventário do ambiente, decisões (ADRs), modelo de ameaças,
esqueleto compilável, contratos essenciais, máquina de estados conceitual, política de segurança e planejamento dry-run
testados, adaptador falso, comando de diagnóstico inofensivo, scripts reproduzíveis e pacote de revisão.

## 3. Arquivos relevantes e por quê

| Caminho | Por quê |
|---|---|
| `CLAUDE.md` | Regras permanentes do projeto (papéis, fluxo de fase, honestidade, segurança, privacidade) |
| `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `NuGet.config`, `**/packages.lock.json` | SDK, avisos como erros, versões centrais, fonte única, restauração travada |
| `src/KGC.Domain/Processes/*` | `ProcessIdentity` (PID + criação + caminho), `WindowsPath` (normalização defensiva), `ProcessSnapshot` |
| `src/KGC.Domain/Actions/*` | `ActionProposal`, `ActionResult`/`ActionOutcome`, `ActionState` (EcoQoS preserva bits desconhecidos), `JournalRecordStatus` |
| `src/KGC.Domain/Safety/*` | `DefaultSafetyPolicy`, `ProtectedProcessCatalog`, `SafetyContext`, `DenialReason` |
| `src/KGC.Domain/Sessions/*` | Estados e tabela formal de transições |
| `src/KGC.Domain/Telemetry/*` | `TelemetrySample` (indisponível ≠ zero), `MonotonicTimestamp` |
| `src/KGC.Application/Ports/*` | Os 10 contratos da seção 3.1 |
| `src/KGC.Application/Planning/*`, `Detection/*` | Planejador dry-run e detector por caminho cadastrado |
| `src/KGC.Infrastructure/*` | Relógio, leitura JSON estrita de perfis e fixtures sintéticas |
| `src/KGC.Cli/*` | `kgc doctor`, `kgc plan --dry-run` |
| `tools/KGC.ReviewPackager/*` | Gera e verifica este pacote |
| `tests/KGC.UnitTests/Support/FakeProcessSystem.cs` | Adaptador falso de estados e falhas |
| `tests/KGC.UnitTests/Architecture/ArchitectureTests.cs` | Provas estruturais de zero mutação |
| `tests/fixtures/*` | Dados sintéticos (sem dados pessoais) |
| `docs/*` | Roadmap, arquitetura, segurança, ameaças, APIs, testes, benchmark, dependências, inventário, hipóteses, ADRs |

## 4. APIs utilizadas

Nenhuma API do Windows. APIs .NET: `RuntimeInformation`, `Environment.ProcessorCount`/`Is64BitOperatingSystem`,
`GC.GetGCMemoryInfo`, `Stopwatch`, `System.Text.Json`, `System.IO.Compression` e `SHA256` (empacotador),
`System.Diagnostics.Process` **apenas no empacotador** para `git` somente leitura. APIs Win32 planejadas, com links
oficiais, em `docs/API_MATRIX.md` (todas `NOT_RUN`).

## 5. Dependências novas

System.CommandLine 2.0.15 (MIT) — produto e empacotador; xunit.v3 4.0.3 (Apache-2.0) — testes. Transitivos e licenças em
`docs/DEPENDENCIES.md`. Atenção: o runner de testes traz telemetria transitiva (Application Insights); os scripts definem
`TESTINGPLATFORM_TELEMETRY_OPTOUT=1` e `DOTNET_CLI_TELEMETRY_OPTOUT=1` (todas as execuções desta fase tinham a segunda).

## 6. Decisões

ADRs 0001–0011 (todas **Propostas**): .NET 10; WPF/MVVM adiada; camadas e portas (`ISafetyPolicy` no Domain);
deny-by-default; journal (design); privilégios/IPC; xUnit v3 + Microsoft.Testing.Platform; ambiente Linux + validação
Windows; empacotador em C#; System.CommandLine; máquina de estados. Hipóteses H-01…H-18 em `docs/HYPOTHESES.md`.

## 7. Riscos

- Nada foi executado em Windows: diferenças de build, PowerShell, NTFS/junctions e console só aparecerão na primeira
  execução no Windows de referência.
- Catálogo de nomes protegidos é parcial; a defesa principal (categoria verificada pela plataforma) só existe na Fase 1.
- Sanitização de evidências cobre valores conhecidos (raiz, repositório, home, temp, usuário, máquina, e-mail) e a
  varredura de segredos cobre formatos de alta confiança: revisar `evidence/` antes de repassar.
- Telemetria do runner de testes depende de variáveis de ambiente quando os testes rodam fora dos scripts (IDE).
- Campo `antiCheat` com padrão `Unknown` torna o perfil de exemplo do plano mestre somente diagnóstico para o jogo (H-03).

## 8. Testes não realizados (NOT_RUN) e implementado mas não validado

| Item | Motivo |
|---|---|
| Build e testes no Windows 11 de referência | Sem acesso à máquina; ambiente é Linux em nuvem |
| `scripts/*.ps1` (build, test, collect-diagnostics, export-review) | PowerShell/Windows indisponíveis; não instalados sem autorização. **Implementados, não validados** |
| `collect-diagnostics.ps1` (inventário CIM somente leitura) | Idem; inventário real do hardware não confirmado |
| Junctions/reparse points NTFS no empacotador | Só links simbólicos Linux testados |
| Smoke tests Windows | Não existem na Fase 0 (Fase 3, opt-in) |
| TRX | Não gerado (H-07); relatórios em CTRF JSON e JUnit XML |
| Cobertura de código, verificação de vulnerabilidades | Ferramentas não instaladas; H-08 |
| Divisão do ZIP acima do limite | Não implementada; geração falha em vez de omitir fontes |

## 9. Funcionalidades: implementado × incompleto

**Implementado e testado aqui:** contratos; política de segurança; planejador dry-run; detector manual; leitores JSON
estritos; `doctor`; `plan --dry-run`; adaptador falso; provas de arquitetura; empacotador; scripts `.sh`.
**Somente design:** journal/recovery (ADR 0005), privilégios/IPC (ADR 0006), UI (ADR 0002), benchmark (`BENCHMARK_PLAN.md`).
**Não iniciado (fases futuras):** inventário real, sensores, journal persistente, consentimento persistente, Recovery,
Agent, adaptadores Windows, UI, Minecraft.

## 10. Comandos reais executados (nesta ordem, a partir do commit atual)

```bash
scripts/build.sh 00 01               # → evidence/build.log (exit=0)
scripts/test.sh 00 01                # → evidence/test.log, evidence/test-results/*/*/tests.{ctrf.json,junit.xml} (exit=0)
scripts/collect-diagnostics.sh 00 01 # → evidence/environment.json, evidence/dotnet-info.txt
dotnet src/KGC.Cli/bin/Release/net10.0/kgc.dll plan --dry-run [...]   # → evidence/cli-plan-dry-run.{txt,json}
scripts/export-review.sh 00 01 1ef8f38
```

Resultado do `plan --dry-run` na fixture principal (perfil Gamer): 6 propostas — 3 elegíveis após consentimento (jogo
AboveNormal; navegador BelowNormal; sincronizador EcoQoS preservando o bit desconhecido 0x4), 1 bloqueada (Discord,
`PreservedApp`), 1 descartada (estado de throttling ilegível), 1 sem mudança; **0 executadas**; 12 processos ignorados
por negação padrão (incluindo System, csrss, lsass, svchost, dwm, explorer, o outro `javaw.exe`, OBS, processo elevado,
anti-cheat, o próprio KGC e processo com caminho inacessível).

Correções feitas antes desta entrega, descobertas pelos próprios testes/ensaio: fronteira de palavra do sanitizador
(nomes seguidos de `_`), nomes de relatório do xUnit com usuário/máquina, falso positivo de caminho (`/root` vs.
`</RootNamespace>`), telemetria do runner. Detalhes em `docs/CHANGELOG.md`.

## 11. Reprodução

Windows (PowerShell, NOT_RUN nesta revisão) ou Linux/macOS (bash), com .NET 10 SDK:

```text
scripts/build.(ps1|sh) 00 01 → scripts/test.(ps1|sh) 00 01 → scripts/collect-diagnostics.(ps1|sh) 00 01
→ scripts/export-review.(ps1|sh) 00 <nova-revisão> 1ef8f38
```

O empacotador recusa sobrescrever uma revisão existente e recusa árvore git com alterações não commitadas.

## 12. Recuperação

Não há estado do sistema a recuperar: a Fase 0 não altera nada fora de `artifacts/`, `bin/`, `obj/` e diretórios
temporários dos próprios testes. Ver `docs/SAFETY.md` §6.

## 13. Questões para Kaguya

1. `ISafetyPolicy` no Domain (e não na Application, como sugerido no §3.1) é aceitável? (ADR 0003)
2. Padrão `antiCheat: Unknown` bloqueando ações no jogo é o comportamento desejado, ou o campo deve ser obrigatório? (H-03)
3. A tabela de transições (ADR 0011) — especialmente `Planning → Active` para plano vazio e `Failed → RecoveryRequired` —
   atende ao §4.2?
4. TRX é exigido, ou CTRF + JUnit são suficientes? (H-07)
5. O formato de journal proposto (JSON Lines com SHA-256 encadeado, `WriteThrough` + flush) é aceito para a Fase 2? (ADR 0005)
6. O catálogo `ProtectedProcessCatalog` deve incluir mais categorias por nome antes da verificação real da Fase 1?
7. Proibir também a prioridade `Idle` (H-05) e proteger `explorer.exe` por nome (H-06) está alinhado?

## 14. Próximos passos (NÃO autorizados)

Fase 1 — Diagnóstico: `KGC.Platform.Windows` somente leitura, inventário real com identidade verificada, sensores
CPU/RAM/disco com qualidade, `kgc inventory`, primeira execução no Windows de referência (build, testes, scripts `.ps1`,
`collect-diagnostics.ps1`). Só após parecer da Kaguya e autorização do proprietário.
