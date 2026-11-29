# Inventário do ambiente (somente leitura)

Data: 2026-11-29. Coletado com comandos de leitura (`uname`, `/etc/os-release`, `nproc`, `free`, `df`, `which`,
`git status/log/branch`, `apt-cache policy`). Nenhuma configuração do sistema foi alterada, exceto a instalação do
.NET SDK autorizada pelo proprietário (ver abaixo).

## Onde a Fase 0 foi desenvolvida

| Item | Valor |
|---|---|
| Tipo | Contêiner Linux **efêmero em nuvem** (sessão Claude Code remota), não o computador do proprietário |
| SO | Ubuntu 24.04.5 LTS, kernel Linux 6.18, x86_64 |
| CPU / RAM visíveis | 4 processadores lógicos; ~15 GiB (10 GiB visíveis ao runtime .NET, provável limite de contêiner) |
| Disco | Cota por sessão; espaço suficiente para a fase |
| Ferramentas presentes | git, zip/unzip, sha256sum, python3 (usado só para consultas auxiliares, não faz parte do projeto) |
| Ausentes | .NET SDK (instalado com aprovação — `docs/DEPENDENCIES.md`), PowerShell, Windows, GPU, jogos |
| Rede | Saída via proxy da sessão; nuget.org e builds.dotnet.microsoft.com acessíveis |

## Repositório

| Item | Valor |
|---|---|
| Repositório | Git existente com um commit inicial (`1ef8f38`): `README.md` (título) e `LICENSE` (Apache-2.0) |
| Código pré-existente | Nenhum. Arquivos existentes foram **preservados sem alteração** |
| Local do projeto | Subdiretório `KaguyaGameCore/` (árvore do plano mestre, seção 3) |
| Branch de trabalho | Branch de desenvolvimento designada para a sessão |
| Instruções locais | Nenhum `CLAUDE.md` pré-existente |

## Ambiente de referência do produto (plano mestre §1.1) — NÃO inventariado

Windows 11 Pro 25H2 x64, i5-10400F (6C/12T), 16 GB, SSD+HDD, GT 1030 2 GB (temporária; RTX 2070 em garantia).
**Nada disso foi confirmado**: este ambiente não tem acesso à máquina do proprietário. O inventário real será feito por
`scripts/collect-diagnostics.ps1` (somente leitura via CIM, sem usuário/máquina/números de série) quando o proprietário
autorizar e executar, e pelo `kgc inventory` da Fase 1.

Sinais relacionados ao histórico de falha de driver/tela piscando: não coletados na Fase 0. Na Fase 1, apenas leitura
(versão/data do driver, adaptadores presentes), sem alterar driver e sem atribuir o problema à falta de otimização.
