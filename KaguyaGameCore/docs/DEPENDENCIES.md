# Dependências, licenças e procedência (SBOM simplificado)

Fonte única: `https://api.nuget.org/v3/index.json` com *package source mapping* (`NuGet.config`). Versões centrais em
`Directory.Packages.props`; resolução travada em `packages.lock.json` por projeto (versionados); scripts restauram com
`--locked-mode`. Critério de versão: estável, publicada há pelo menos duas semanas, licença verificada nos metadados
do nuget.org na data da escolha (2026-11-29). Nenhuma verificação de vulnerabilidade automatizada foi executada
(`dotnet list package --vulnerable --include-transitive` executado na Fase 1 por `scripts/collect-diagnostics.*`; resultado em
`evidence/vulnerable-packages.txt` — H-08). A Fase 1 não acrescentou dependências NuGet: `KGC.Platform.Windows` usa apenas
o runtime (`LibraryImport` é gerado pelo SDK).

## SDK e runtime (ambiente de desenvolvimento)

| Item | Versão | Origem | Verificação | Licença |
|---|---|---|---|---|
| .NET SDK | 10.0.404 (runtime 10.0.15, lançamento 2026-11-10) | `builds.dotnet.microsoft.com/dotnet/Sdk/10.0.404/dotnet-sdk-10.0.404-linux-x64.tar.gz`, conforme `release-metadata/10.0/releases.json` | SHA-512 do metadado oficial conferido (`sha512sum -c`: OK) | MIT (.NET) |

Instalado com aprovação do proprietário em `~/.dotnet` **do contêiner de nuvem efêmero**, sem script remoto, sem
`sudo`/apt. Não existe na máquina do proprietário. `global.json` aceita qualquer SDK 10.0.x ≥ 10.0.100 (`latestFeature`).

## Pacotes do produto (distribuídos)

| Pacote | Versão | Publicado | Licença | Usado por | Motivo |
|---|---|---|---|---|---|
| System.CommandLine | 2.0.15 | 2026-11-10 | MIT | `KGC.Cli` | Parser oficial de CLI (ADR 0010) |

`KGC.Domain`, `KGC.Application` e `KGC.Infrastructure` não têm dependências NuGet (apenas a BCL do .NET).

## Ferramenta de desenvolvimento (não distribuída)

| Pacote | Versão | Licença | Usado por |
|---|---|---|---|
| System.CommandLine | 2.0.15 | MIT | `tools/KGC.ReviewPackager` |

## Pacotes de teste (não distribuídos)

| Pacote | Versão | Publicado | Licença | Tipo |
|---|---|---|---|---|
| xunit.v3 | 4.0.3 | 2026-11-09 | Apache-2.0 | direto |
| xunit.v3.* (assert, common, core.mtp-v2, extensibility.core, mtp-v2, runner.common, runner.inproc.console) | 4.0.3 | — | Apache-2.0 | transitivos |
| xunit.analyzers | 2.3.0 | — | Apache-2.0 | transitivo |
| Microsoft.Testing.Platform, .MSBuild | 2.5.2 | — | MIT | transitivos |
| Microsoft.Testing.Extensions.TrxReport.Abstractions | 2.5.2 | — | MIT | transitivo |
| Microsoft.Testing.Extensions.Telemetry | 2.5.2 | — | MIT | transitivo — **telemetria do runner** |
| Microsoft.ApplicationInsights | 2.23.0 | — | MIT | transitivo (telemetria do runner) |
| Microsoft.Bcl.AsyncInterfaces | 6.0.0 | — | MIT | transitivo |
| Microsoft.Win32.Registry | 5.0.0 | — | MIT | transitivo (do runner; não usado pelo produto — teste de arquitetura proíbe) |
| System.Security.AccessControl | 6.0.1 | — | MIT | transitivo |

Licenças de transitivos: declaradas pelos respectivos projetos (xUnit: Apache-2.0; pacotes Microsoft.*: MIT) — conferir
os `.nuspec` no gate de release (Fase 9).

### Telemetria do runner de testes

O Microsoft.Testing.Platform inclui telemetria (Application Insights). Os binários do pacote contêm as variáveis de
desativação `TESTINGPLATFORM_TELEMETRY_OPTOUT` e `DOTNET_CLI_TELEMETRY_OPTOUT`. Os scripts definem **ambas** com `1`;
todas as execuções da Fase 0 ocorreram com `DOTNET_CLI_TELEMETRY_OPTOUT=1`. Ao executar testes por IDE, definir as
variáveis no ambiente do usuário. Isso afeta somente o ambiente de desenvolvimento; o produto não contém telemetria.

## Histórico de alterações de dependências

| Data | Alteração | Motivo |
|---|---|---|
| 2026-11-29 | Adicionados System.CommandLine 2.0.15, xunit.v3 4.0.3 | Fase 0 |
| 2026-11-29 | Removidos Microsoft.NET.Test.Sdk 18.12.0 e xunit.runner.visualstudio 4.0.1 antes do primeiro commit | O .NET 10 SDK recusa VSTest com Microsoft.Testing.Platform; o runner passou a ser MTP via `global.json` |
