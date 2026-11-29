# ADR 0009 — Empacotador de revisão em C# e scripts finos

**Status:** Proposto · **Data:** 2026-11-29

## Contexto
§13 exige ZIP com raiz única, fontes completos, manifesto SHA-256, árvore, evidências sanitizadas, diff, exclusão de
links/reparse points e dados sensíveis, verificação antes da entrega e SHA-256 externo.

## Decisão
- A lógica fica em `tools/KGC.ReviewPackager` (C#, testada em `ReviewPackagerTests`), **não** no produto: é ferramenta de
  desenvolvimento e não é distribuída. `scripts/export-review.{ps1,sh}` só a invocam.
- Allowlist: `src/ tests/ tools/ docs/ scripts/` + arquivos de raiz listados; obrigatórios ausentes ⇒ falha.
- Exclusões reportadas em `REVIEW_EXCLUSIONS.txt` e no manifesto; reparse points nunca seguidos.
- Bloqueios (sem ZIP): segredos de alta confiança, material criptográfico, dados pessoais em fontes, nomes de evidência
  com usuário/máquina, árvore git suja (salvo `--allow-dirty`, registrado), ZIP existente (revisões nunca sobrescritas).
- Evidências: extensões permitidas, sanitização (raiz, repositório, home, temp, usuário, máquina, e-mail).
- Manifesto sem hash de si mesmo; `testSummary` lido de relatórios CTRF reais (ou `NOT_RUN`).
- ZIP escrito como `.partial`, reaberto e verificado (caminhos, conjunto de entradas, tamanho e SHA-256), renomeado e
  acompanhado de `.zip.sha256`.

## Alternativas
`Compress-Archive` em PowerShell: sem verificação, sem controle de reparse points, não testável aqui.

## Consequências
Divisão em partes acima do limite (200 MB padrão) ainda não implementada: a geração falha em vez de omitir fontes.
