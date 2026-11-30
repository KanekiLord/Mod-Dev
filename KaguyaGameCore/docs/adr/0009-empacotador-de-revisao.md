# ADR 0009 — Empacotador de revisão em C# e scripts finos

**Status:** Proposto (revisado na Rev 02 — KGC-001, KGC-002, KGC-007) · **Data:** 2026-11-29, revisado 2026-11-30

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

## Revisão 02 (achados da auditoria)
- **KGC-001 — todos os canais:** os critérios de privacidade e segredo valem para fontes, **nomes de arquivo**, resumo,
  evidências, **diff e lista de alterações**, e para as próprias mensagens de erro e listas de exclusão (nomes com segredo
  aparecem como `<nome omitido…>`, nomes com dado pessoal aparecem sanitizados, e nenhum trecho de segredo é ecoado).
  O diff é gerado só sobre a allowlist; os nomes que ele toca são validados contra as mesmas regras do seletor; se o diff
  (inclusive linhas **removidas**) contiver segredo ou dado pessoal, ou tocar caminho não permitido, `diff.patch` e
  `changed-files.txt` são **excluídos** e substituídos por `changes/DIFF_EXCLUDED.md` com os motivos (sem conteúdo); o
  manifesto por hash passa a ser a referência. O resumo precisa estar em `docs/reviews/` do projeto e é bloqueado (não
  redigido) se tiver segredo ou dado pessoal. **Imagens** são excluídas por padrão (seleção explícita com prévia e controle
  de metadados não implementada). Raiz do projeto, diretório de evidências, resumo e diretórios no caminho são recusados
  se forem links/reparse points.
- **KGC-002 — formatos válidos:** XML (JUnit/TRX) e JSON (CTRF, environment) são redigidos estruturalmente
  (`StructuredRedactor`): parser com DTD proibida e sem resolvedor, sanitização de valores de atributos, texto e strings,
  reescrita por serializador e nova validação por parser. Entrada inválida ou saída inválida **impedem a publicação**.
  JUnit e CTRF da mesma pasta precisam relatar as mesmas contagens (total, falhas, ignorados). BOM UTF-8 é removido.
- **KGC-007 — orçamento e saída parcial:** limites agregados de arquivos (`MaxTotalFiles`, 2000) e bytes não compactados
  (`MaxTotalBytes`, 64 MiB) aplicados **antes de ler** cada arquivo e ao adicionar entradas geradas; SHA-256 por stream na
  verificação e no hash externo; ZIP e `.sha256` escritos como `.partial`, verificados e só então renomeados; qualquer
  falha remove os parciais. Mesmas entradas + mesmo `createdUtc` ⇒ ZIP byte a byte idêntico (testado).

## Alternativas
`Compress-Archive` em PowerShell: sem verificação, sem controle de reparse points, não testável aqui.

## Consequências
Divisão em partes acima do limite (200 MB padrão) ainda não implementada: a geração falha em vez de omitir fontes.
