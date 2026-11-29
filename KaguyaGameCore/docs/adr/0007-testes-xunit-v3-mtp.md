# ADR 0007 — Testes: xUnit v3 sobre Microsoft.Testing.Platform

**Status:** Proposto · **Data:** 2026-11-29

## Contexto
§0.5: TDD, sem testes que repitam produção. §10: smoke tests mutantes fora do `dotnet test` padrão, com categoria e opt-in.

## Decisão
- xUnit v3 **4.0.3** (Apache-2.0). Projetos de teste são executáveis (`OutputType Exe`).
- O .NET 10 SDK recusa o alvo VSTest com Microsoft.Testing.Platform; por isso `global.json` declara
  `"test": { "runner": "Microsoft.Testing.Platform" }` e os pacotes VSTest (`Microsoft.NET.Test.Sdk`,
  `xunit.runner.visualstudio`) foram removidos.
- Categorias por trait (`Unit`, `Safety`, `Integration`, `WindowsSmoke`); scripts excluem `WindowsSmoke` sempre.
- Relatórios CTRF + JUnit com nomes fixos (o padrão inclui usuário e máquina) e layout por módulo.
- Telemetria do runner desativada por variáveis de ambiente nos scripts (ver `docs/DEPENDENCIES.md`).

## Alternativas
MSTest/NUnit: equivalentes; xUnit v3 tem isolamento por classe e integração nativa com MTP.
xUnit v3 3.x com VSTest: possível, mas contra a direção do .NET 10 SDK.

## Consequências
TRX não é gerado sem pacote adicional (H-07). Execução via IDE requer suporte a MTP (Visual Studio 2026 / Rider recentes).
