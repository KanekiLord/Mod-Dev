# REVIEW_SUMMARY — Fase 00, Revisão 03

```
FASE: 00 | REVISÃO: 03
STATUS: READY_FOR_REVIEW (revalidação técnica dos achados KGC-009 a KGC-015)
BUILD: PASS — scripts/build.sh 00 03 (dotnet restore --locked-mode; dotnet build -c Release): 0 avisos, 0 erros
TESTES: 309 executados, 308 passaram, 0 falharam, 1 ignorado (junction nativa: só Windows, NOT_RUN)
        KGC.UnitTests 212 (212 aprovados); KGC.IntegrationTests 97 (96 aprovados, 1 ignorado)
MUTAÇÕES REAIS NO WINDOWS: nenhuma
RISCOS E PENDÊNCIAS: seções 7 e 8; decisões D-01, D-02, D-03 abertas
PRÓXIMO PASSO: aguardar a revalidação técnica da Kaguya. A Fase 1 NÃO foi iniciada.
```

## 1. Identificação

| Campo | Valor |
|---|---|
| Fase / revisão | 00 — Fundação / Rev 03 |
| Versão do projeto | 0.0.3 (`0.0.3-fase00`) |
| Especificação | Plano Mestre v1.1 (`docs/spec/`, SHA-256 `09bd4779bb1af2e113a7a57c2db7a8f09e30bac037309f04c44ea0bf75c65b11`) |
| Parecer atendido | Plano de correção da Rev 02 (`docs/reviews/Fase_00_Rev_02/parecer-kaguya/`, SHA-256 `cc80ed9515b26a453bfd1eee3b59a4148852b16ea33fa345a4b9d0fd90f6e43e`). `AUDIT_REPORT`/`AUDIT_STATUS` da Rev 02 **não recebidos** (H-23) |
| Commit base (diff) | `87a21ac` — commit da Rev 02 |
| Commit das correções | `d3c4dfb`; commit do pacote em `REVIEW_MANIFEST.json` |
| Snapshot | `sourceSnapshot: git-commit` — fontes lidas dos objetos do commit do pacote, não da árvore de trabalho |
| Ambiente | Contêiner Linux efêmero na nuvem (Ubuntu 24.04.5, x64); não é o Windows do proprietário (ADR 0008) |
| SDK efetivo | .NET SDK 10.0.404 / runtime 10.0.15 (`evidence/dotnet-info.txt`) |

## 2. Objetivo

Corrigir exportação e validação (KGC-009, 010, 011, 013), fortalecer contratos sintéticos (KGC-014, 015) e completar o
desenho de recuperação e exclusão (KGC-012, 015), mantendo o escopo da fundação e usando só dados sintéticos e destinos
descartáveis.

## 3. Matriz de achados

Tabela completa (arquivo → teste → comando → resultado → commit, com fase e ambiente) em
`docs/reviews/Fase_00_Rev_03/RASTREABILIDADE.md`.

| ID | Resumo da correção | Resultado |
|---|---|---|
| KGC-009 | Fontes a partir do commit; obrigatório ausente ou excluído bloqueia; versão da entrada validada; raízes e ancestrais vinculados recusados; evidências verificadas antes de descer e lidas com verificação antes/depois; junction nativa classificada à parte | PASS; junction NOT_RUN |
| KGC-010 | Mutex por destino (concorrente recusada); parciais por execução; limpeza só do próprio; marcador `.publishing`; estados `Absent/Complete/Incomplete/Corrupt`; `--inspect`; revisão imutável | PASS |
| KGC-011 | Validação completa por documento e por par antes da agregação; inválido/duplicado/sem par/formato declarado ausente bloqueia; TRX declarado como ausência planejada; amostra real do xUnit com caso ignorado | PASS |
| KGC-012 | Invariantes I1–I5; tabela A0–A10 sem sobreposição; alvo morto × reutilizado × inacessível × indeterminado; read-back corrigido; limites de notificação e provas por API | Design; testes JA/TGT/REC antes do gate |
| KGC-013 | Saída do git limitada em bytes e tempo; stderr drenado sem materializar; encerramento do filho; menor limite restante por leitura; enumeração limitada | PASS |
| KGC-014 | `SessionConfirmation` única e autorizável; `CandidateNotAuthorizable`; mesma confirmação na política e na CLI; incoerência nega tudo | PASS |
| KGC-015 | Portão `GlobalResourceGate` (energia indisponível sem coordenação provada e autorização); contrato de posse por thread (perda, worker ativo, handoff, travado, `WriterToken`) | PASS (política); posse por thread: design, testes THR antes do gate |

## 4. APIs utilizadas

Nenhuma API do Windows executada. Novas na ferramenta de empacotamento (não distribuída): `Mutex` nomeado, leitura de
processo filho limitada (`BoundedProcess`), `git ls-tree`/`cat-file`; `FindFirstFileW` só no Windows (NOT_RUN). Garantias
por API: `docs/API_MATRIX.md`.

## 5. Dependências novas

Nenhuma. O projeto de amostra do xUnit (fora da solução) usa as mesmas versões fixadas.

## 6. Decisões e ADRs

Revisados: 0004, 0005 (reescrito), 0006, 0009. Hipóteses novas H-23…H-26. Decisões abertas do proprietário: D-01, D-02, D-03.

## 7. Riscos

- Nada foi executado em Windows (junction, `.ps1`, NTFS, console).
- KGC-012 e a posse por thread do KGC-015 estão em design: valem após os testes JA/TGT/REC/THR/CON das Fases 2–3.
- Evidências fora do git mantêm janela entre checagem e leitura (mitigada por verificação antes/depois).
- A política de raízes recusa ancestrais vinculados; ambientes com ancestrais vinculados legítimos precisam do caminho
  canônico (H-25).
- O pacote contém o commit; alterações não commitadas nunca entram (o empacotador recusa árvore suja sem `--allow-dirty`).

## 8. Não executado (NOT_RUN) e implementado mas não validado

| Item | Fase / ambiente exigido | Motivo |
|---|---|---|
| Classificação de junction nativa (`FindFirstFileW`) | Fase 0 / Windows | Sem Windows; teste presente e ignorado fora dele |
| Scripts `.ps1` e `collect-diagnostics.ps1` | Fase 0 / Windows | Sem Windows/PowerShell |
| JA-*, TGT-*, REC-*, THR-*, CON-* | Fase 2 (simulado) / Fase 3 (VM Windows) | Dependem de journal e executor |
| Notificação de plano de energia | Fase 3 / VM Windows | Desativado (D-02) |
| TRX, cobertura, verificação de vulnerabilidades | — | H-07, H-08 |

## 9. Implementado × incompleto

**Implementado e testado aqui:** política com confirmação única e portão de energia; planejador; detector com distinção
candidato × sessão; CLI; empacotador Rev 03 (snapshot, publicação, validação de relatórios, limites).
**Somente design:** journal/âncora, reconciliação, posse por thread, coordenação e Recovery (ADR 0005/0006).
**Não iniciado:** Fase 1 em diante.

## 10. Comandos reais executados (a partir do commit do pacote)

```bash
scripts/build.sh 00 03               # restore --locked-mode; build -c Release → evidence/build.log
scripts/test.sh 00 03                # → evidence/test.log, evidence/test-results/*/net10.0_x64/tests.{ctrf.json,junit.xml}
scripts/collect-diagnostics.sh 00 03 # → evidence/environment.json, evidence/dotnet-info.txt
dotnet src/KGC.Cli/bin/Release/net10.0/kgc.dll plan --dry-run [...]  # → evidence/cli-plan-dry-run.{txt,json}
scripts/export-review.sh 00 03 87a21ac
dotnet tools/KGC.ReviewPackager/bin/Release/net10.0/KGC.ReviewPackager.dll --phase 00 --revision 03 --output artifacts/review --inspect
```

Verificação externa após gerar: `sha256sum -c`, `unzip -t`, hash de cada arquivo do manifesto, parsers Python
(`xml.etree.ElementTree`, `json`) em todo XML/JSON de `evidence/`, contagens JUnit × CTRF, e restore/build/test a partir do
conteúdo extraído do ZIP.

## 11. Reprodução

```text
scripts/build.(ps1|sh) 00 03 → scripts/test.(ps1|sh) 00 03 → scripts/collect-diagnostics.(ps1|sh) 00 03
→ commit → scripts/export-review.(ps1|sh) 00 <nova-revisão> 87a21ac
```

## 12. Recuperação

Não há estado do sistema a recuperar (`docs/SAFETY.md` §8).

## 13. Questões para Kaguya

1. A precedência A0–A10 e o tratamento de A7 (`Prepared` não ancorado ⇒ `NotApplied` por I3) atendem ao KGC-012?
2. Recusar qualquer ancestral vinculado das raízes (H-25) é a política desejada, ou devem existir ancestrais autorizados
   configuráveis?
3. A verificação antes/depois para evidências fora do git é proteção equivalente suficiente, ou as evidências também devem
   ser versionadas para entrar no snapshot?
4. O contrato da thread escritora com `WriterToken` (thread + epoch) cobre o vínculo esperado entre escrita e posse?
5. O critério de par CTRF/JUnit (mesmas suítes por caminho da DLL; contagens total/falhas/ignorados/aprovados; `other` = 0)
   está adequado?

## 14. Próximos passos (aguardando liberação técnica)

Com a liberação técnica, aplica-se a autorização já registrada para a **Fase 1 — Diagnóstico**. Nada foi iniciado.
