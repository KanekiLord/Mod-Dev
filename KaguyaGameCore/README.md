# Kaguya Game Core (KGC)

Gerenciador de recursos e sessões de jogos para Windows, com diagnóstico contínuo, otimizações **reversíveis**
e perfis por jogo. O KGC reduz competição por CPU, RAM, GPU e disco quando ela existe; **não** reserva 100% do
hardware para um jogo e **não** garante aumento de FPS.

> **Estado atual: Fase 0 — Fundação.** Esta versão é somente leitura. Não existe nenhum adaptador que altere
> processos, energia, serviços ou configurações do Windows. Ver `docs/ROADMAP.md`.

## O que existe nesta versão

| Componente | Situação |
|---|---|
| `KGC.Domain` | Contratos: identidade de processo, propostas/resultados de ação, telemetria com qualidade, estados de sessão, perfis, política de segurança (deny-by-default) |
| `KGC.Application` | Portas (inventário, telemetria, executor, journal, energia, consentimento, relógio), detector manual de jogo, planejador **dry-run** |
| `KGC.Infrastructure` | Relógio do sistema, leitura estrita de perfis JSON e de fixtures sintéticas |
| `KGC.Cli` (`kgc`) | `doctor` (diagnóstico inofensivo) e `plan --dry-run` sobre fixture sintética |
| `tools/KGC.ReviewPackager` | Ferramenta de desenvolvimento que gera o pacote de auditoria (não é distribuída) |
| Testes | Unitários (política, planejador, invariantes, arquitetura) e de integração (CLI e empacotador) |

Ainda **não** existem: inventário real de processos, sensores, journal persistente, recovery, adaptadores
Windows, agente, UI WPF. Cada um tem fase própria no roadmap.

## Requisitos

- .NET 10 SDK (qualquer 10.0.x ≥ 10.0.100; ver `global.json`). Versão usada na Fase 0: 10.0.404.
- Sem dependências de sistema adicionais. Pacotes NuGet fixados em `Directory.Packages.props`.

## Uso rápido

```bash
# Linux/macOS (bash)                       # Windows (PowerShell)
scripts/build.sh                           ./scripts/build.ps1
scripts/test.sh                            ./scripts/test.ps1
dotnet run --project src/KGC.Cli -- doctor
dotnet run --project src/KGC.Cli -- plan --dry-run \
  --snapshot tests/fixtures/snapshot-sessao-minecraft.json \
  --profile tests/fixtures/profile-minecraft-gamer.json
```

`plan` sem `--dry-run` é recusado. A saída `--json` dos comandos é um contrato versionado (`schemaVersion: 1`).

## Documentação

- `CLAUDE.md` — regras permanentes do projeto
- `docs/ROADMAP.md` — fases, dependências, critérios de aceite e gates
- `docs/ARCHITECTURE.md`, `docs/SAFETY.md`, `docs/THREAT_MODEL.md`, `docs/API_MATRIX.md`
- `docs/TEST_PLAN.md`, `docs/BENCHMARK_PLAN.md`, `docs/DEPENDENCIES.md`, `docs/ENVIRONMENT_INVENTORY.md`
- `docs/HYPOTHESES.md` — dúvidas não bloqueantes registradas como hipóteses
- `docs/adr/` — decisões de arquitetura; `docs/reviews/` — pacotes e pareceres de auditoria
- `docs/CHANGELOG.md` — histórico de alterações

## Licença

A licença do KGC ainda não foi definida pelo proprietário (ver `docs/HYPOTHESES.md`, H-09).
