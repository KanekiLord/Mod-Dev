# ADR 0009 — Empacotador de revisão em C# e scripts finos

**Status:** Proposto (revisado nas Revs 02 e 03 e na Fase 1 — KGC-001, 002, 007, 009, 010, 011, 013, 016, 017, 018, 021) · **Data:** 2026-11-29, revisado 2026-11-30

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

## Revisão 03 (achados da auditoria da Rev 02)
- **KGC-009 — snapshot e raízes:** as fontes vêm do **commit** (`git ls-tree` + `git cat-file blob`), imutável e
  verificável pelo hash registrado no manifesto (`sourceSnapshot: git-commit`); links versionados (modo 120000) e
  submódulos são excluídos. A CLI exige o snapshot por padrão (`--allow-filesystem-snapshot` para o modo sem git,
  registrado como `filesystem-nao-verificavel`). Arquivo obrigatório ausente **ou excluído** (por exemplo, link) impede a
  geração. A versão do projeto é lida da entrada validada do snapshot, nunca do disco. Raiz do projeto, destino e
  evidências são recusados se o próprio caminho ou **qualquer ancestral** for vinculado (política: informar o caminho
  canônico). Evidências são percorridas manualmente, verificando cada diretório **antes** de descer; cada arquivo é lido
  com verificação antes e depois (tipo, tamanho, data) — proteção equivalente a snapshot para o que não está no git.
  Junctions nativas são classificadas separadamente (`ReparseKind.Junction`, marca do reparse point via `FindFirstFileW`;
  caminho só do Windows, NOT_RUN no ambiente Linux).
- **KGC-010 — publicação:** uma geração por destino (mutex nomeado derivado do caminho canônico; concorrente recusada);
  parciais com identificador da execução; limpeza só do que a execução criou; marcador `.zip.publishing` entre a
  verificação e as renomeações; a renomeação do ZIP é o ponto sem retorno; estados `Absent`/`Complete`/`Incomplete`/`Corrupt`
  consultáveis (`--inspect`); qualquer estado diferente de `Absent` impede nova geração (revisão imutável).
- **KGC-011 — relatórios:** `TestReportValidator` valida cada documento por inteiro antes de agregar (campos obrigatórios,
  inteiros não negativos, soma por status, lista de casos por status, suítes identificadas) e o par CTRF/JUnit (mesmas
  suítes e contagens). Relatório presente inválido, duplicado, sem par ou de formato declarado ausente bloqueia a
  publicação; o resumo nunca é `PASS` nesses casos. Ausência planejada de formato (TRX) é declarada no manifesto
  (`testReports.plannedAbsentFormats`).
- **KGC-013 — limites:** `BoundedProcess` lê stdout com limite de bytes e prazo, drena stderr sem materializar e encerra o
  git filho (e a sua árvore) ao estourar; cada leitura usa o menor limite restante (por arquivo, por saída git, orçamento
  agregado); enumeração de fontes, árvore do commit e evidências limitada (`MaxEnumeratedEntries`). Diff acima do limite ⇒
  `changes/DIFF_EXCLUDED.md` com diagnóstico, demais arquivos do protocolo preservados; árvore do commit acima do limite ⇒
  erro explícito e nenhum artefato.

## Ressalvas do parecer da Rev 03 (tratadas na Fase 1)
- **KGC-016 — evidências mutáveis:** evidências não estão no git e, portanto, não têm a garantia de snapshot imutável das
  fontes. Garantia atual, declarada com precisão: cada evidência é lida **uma única vez**; no Windows a leitura usa
  `FileShare.Read`, que **nega escritores** durante a leitura (e falha se houver escritor aberto); no Linux o compartilhamento
  é apenas consultivo. Tipo, tamanho e data são conferidos antes e depois. Todo o conteúdo publicado deriva dessa leitura,
  e o manifesto registra `evidenceSources[]` com tamanho e SHA-256 dos **bytes brutos lidos**, para o proprietário conferir
  contra o arquivo local. Limite residual: uma troca entre execuções de teste e o empacotamento que preserve tamanho e data
  não é detectável — por isso o empacotamento roda logo após a geração das evidências, pelo mesmo script.
- **KGC-017 — enumeração:** `BoundedEnumeration.Take` lê o diretório item a item e para no primeiro item além do limite,
  antes de qualquer ordenação ou lista completa; só o que coube é ordenado.
- **KGC-018 — relatórios:** par com todos os casos ignorados (ou vazio) torna o resumo `INCONCLUSIVE`, nunca `PASS`.
  Toda navegação no CTRF verifica o tipo antes (raiz, `results`, `tool`, `summary`, `extra`, suítes); forma inesperada vira
  erro explícito (`INVALID`), nunca exceção; suítes duplicadas são inválidas em CTRF e JUnit.
- **KGC-021 — alcance da exclusão:** o mutex nomeado é local à sessão do Windows (namespace `Local\`) e derivado da grafia
  lexical do caminho. Para cobrir outras sessões e outras grafias (junction, `subst`, nomes curtos, UNC), a geração também
  mantém uma trava exclusiva (`FileShare.None`) no arquivo `.kgc-review.lock` do destino, que vale para o objeto de arquivo.
  Escopo declarado: exclusão entre gerações que acessam o mesmo diretório por qualquer caminho local; não cobre réplicas
  sincronizadas (por exemplo, pastas de nuvem em dois computadores). No Linux, a trava de arquivo do .NET é consultiva
  (`flock`) e vale entre processos que a respeitam. O arquivo de trava nunca é apagado e não é artefato de revisão.

## Alternativas
`Compress-Archive` em PowerShell: sem verificação, sem controle de reparse points, não testável aqui.

## Consequências
Divisão em partes acima do limite (200 MB padrão) ainda não implementada: a geração falha em vez de omitir fontes.
