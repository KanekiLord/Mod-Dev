# Kaguya Game Core (KGC)

Gerenciador de recursos e sessões de jogos para Windows, com diagnóstico contínuo, otimizações **reversíveis**
e perfis por jogo. O KGC reduz competição por CPU, RAM, GPU e disco quando ela existe; **não** reserva 100% do
hardware para um jogo e **não** garante aumento de FPS.

> **Estado atual: Fase 1 — Diagnóstico (Rev 01, aguardando auditoria).** Esta versão é somente leitura: lê processos e
> sensores do Windows com direitos mínimos de consulta e não contém nenhum adaptador que altere processos, energia,
> serviços ou configurações. A execução real no Windows ainda não foi validada (NOT_RUN). Ver `docs/ROADMAP.md`.

## O que existe nesta versão

| Componente | Situação |
|---|---|
| `KGC.Domain` | Contratos: identidade de processo, propostas/resultados de ação, telemetria com qualidade, estados de sessão, perfis, política de segurança (deny-by-default) |
| `KGC.Application` | Portas, detector manual de jogo, planejador **dry-run**, montagem e classificação do inventário, cálculos de CPU/RAM/disco, abreviação de caminhos |
| `KGC.Infrastructure` | Relógio do sistema, leitura estrita de perfis JSON e de fixtures sintéticas |
| `KGC.Platform.Windows` | Leitura nativa **somente leitura** (allowlist verificada por teste): processos, identidade, sensores e PDH |
| `KGC.Cli` (`kgc`) | `doctor`, `inventory`, `sensors` e `plan --dry-run` (fixture sintética ou `--live` no Windows) |
| `tools/KGC.ReviewPackager` | Ferramenta de desenvolvimento que gera o pacote de auditoria (não é distribuída) |
| Testes | Unitários (política, planejador, invariantes, arquitetura) e de integração (CLI e empacotador) |

Ainda **não** existem: journal persistente, recovery, adaptadores que alteram o Windows, GPU/VRAM, agente, UI WPF.
Cada um tem fase própria no roadmap.

## Requisitos

- .NET 10 SDK (qualquer 10.0.x ≥ 10.0.100; ver `global.json`). Versão usada nas Fases 0 e 1: 10.0.404.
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
# Somente no Windows (somente leitura; fora dele retornam código 3):
dotnet run --project src/KGC.Cli -- inventory --json
dotnet run --project src/KGC.Cli -- sensors --json
dotnet run --project src/KGC.Cli -- plan --dry-run --live --profile <perfil.json>
./scripts/test-windows-readonly.ps1        # testes reais somente leitura (opt-in)
```

`plan` sem `--dry-run` é recusado. A saída `--json` de cada comando é um contrato versionado (`schemaVersion`).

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
