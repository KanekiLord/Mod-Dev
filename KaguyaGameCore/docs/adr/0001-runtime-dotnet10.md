# ADR 0001 — Runtime .NET 10 LTS e política de SDK

**Status:** Proposto · **Data:** 2026-11-29

## Contexto
O plano mestre (§3) pede C#/.NET LTS suportado, preferencialmente .NET 10 se disponível e compatível com dependências
verificadas, registrando versão exata e justificativa.

## Decisão
- Alvo `net10.0` para Domain/Application/Infrastructure/CLI/testes; `net10.0-windows` para Platform.Windows, Agent,
  Recovery e Desktop quando existirem.
- `global.json`: `version 10.0.100`, `rollForward latestFeature`, `allowPrerelease false` — aceita qualquer SDK 10.0.x
  estável ≥ 10.0.100, para que a máquina do proprietário não precise da mesma *feature band* do ambiente de nuvem.
- SDK usado na Fase 0: **10.0.404** (runtime 10.0.15, lançado em 2026-11-10), tarball oficial com SHA-512 conferido.
- C# `latest`, `Nullable`, `TreatWarningsAsErrors`, `AnalysisLevel latest-recommended`, `EnforceCodeStyleInBuild`,
  builds determinísticos, lock files NuGet.

## Justificativa
.NET 10 é LTS (suporte de 3 anos a partir de novembro de 2025), tem `LibraryImport` maduro para P/Invoke sem
marshalling em tempo de execução, `System.Text.Json` com `RespectNullableAnnotations`/`UnmappedMemberHandling`, e é
suportado por WPF. Todas as dependências escolhidas declaram compatibilidade.

## Alternativas
.NET 8 LTS (suporte termina antes; sem vantagem). .NET 9 STS (fim de suporte próximo).

## Consequências
Exige .NET 10 SDK no Windows de referência. O SDK do ambiente de nuvem não é instalado na máquina do proprietário.
