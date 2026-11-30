# REVIEW_SUMMARY — Fase 00, Revisão 02

```
FASE: 00 | REVISÃO: 02
STATUS: READY_FOR_REVIEW (revalidação técnica dos achados KGC-001 a KGC-008)
BUILD: PASS — scripts/build.sh 00 02 (dotnet restore --locked-mode; dotnet build -c Release): 0 avisos, 0 erros
TESTES: 247 executados, 247 passaram, 0 falharam, 0 ignorados (KGC.UnitTests 198, KGC.IntegrationTests 49)
        Não executados: tudo que depende de Windows; testes REC-*/CON-* pertencem às Fases 2–3 (seção 8)
MUTAÇÕES REAIS NO WINDOWS: nenhuma
RISCOS E PENDÊNCIAS: seções 7 e 8; decisões D-01, D-02, D-03 abertas
PRÓXIMO PASSO: aguardar a revalidação técnica da Kaguya. A Fase 1 NÃO foi iniciada.
```

## 1. Identificação

| Campo | Valor |
|---|---|
| Fase / revisão | 00 — Fundação / Rev 02 (correção da Rev 01 REPROVADA) |
| Versão do projeto | 0.0.2 (`0.0.2-fase00`) |
| Especificação | Plano Mestre **v1.1**, SHA-256 `09bd4779bb1af2e113a7a57c2db7a8f09e30bac037309f04c44ea0bf75c65b11` (`docs/spec/`) |
| Parecer atendido | `docs/reviews/Fase_00_Rev_01/parecer-kaguya/` (cópia literal); decisões em `docs/reviews/Fase_00_Rev_01/DECISOES.md` |
| Commit base (diff) | `587be4e` — commit declarado no manifesto da Rev 01 |
| Commit das correções | `768bf3b`; commit do pacote em `REVIEW_MANIFEST.json` (acrescenta só este resumo e a rastreabilidade) |
| Ambiente | Contêiner Linux efêmero na nuvem (Ubuntu 24.04.5, x64), não o Windows do proprietário (ADR 0008) |
| SDK efetivo | .NET SDK 10.0.404 / runtime 10.0.15 (o mesmo da Rev 01; `evidence/dotnet-info.txt`) |

## 2. Objetivo

Corrigir os oito achados do parecer, mantendo o escopo da fundação: código para KGC-001, 002, 003, 006, 007 e 008;
decisões documentadas para KGC-004 e 005 (implementação e testes exigidos na fase autorizada), com fixtures sintéticas.

## 3. Rastreabilidade por achado

Tabela completa ID → arquivos → testes → resultado em `docs/reviews/Fase_00_Rev_02/RASTREABILIDADE.md`. Resumo:

| ID | O que mudou | Resultado |
|---|---|---|
| KGC-001 | Privacidade em todos os canais do pacote: nomes, resumo (bloqueado, não redigido; só em `docs/reviews/`), diff e lista de alterações (restritos à allowlist; excluídos com justificativa se houver segredo/dado pessoal, inclusive em linha removida), evidências, exclusões, mensagens (segredo nunca ecoado); imagens excluídas; raiz/evidências/resumo vinculados recusados | PASS (10 testes de aceite) |
| KGC-002 | Redação estrutural XML/JSON com parser e serializador (DTD proibida), validação pós-redação, JUnit × CTRF, BOM removido | PASS; JUnit reais validados por parser Python |
| KGC-003 | Identidade estrita × correlação; classificação positiva; estado tipado; transições exatas; EcoQoS só o bit de execução | PASS |
| KGC-004 | ADR 0005: titularidade, tabela R1–R17, ABA, janela leitura→escrita, âncora contra perda de sufixo, limites e capacidade, garantias por API | Design; testes REC-* antes do gate real |
| KGC-005 | ADR 0005 §6 e ADR 0006: matriz recurso/alcance/escritor/Recovery, mutex de escritor, transferência por abandono, referências, perfis conflitantes; plano de energia desativado | Design; testes CON-* antes do gate real |
| KGC-006 | `CloseApplication`, `NotReversible` e `allowAppClose` removidos; fechamento só como sugestão (ADR 0012) | PASS; nenhuma ação real adicionada |
| KGC-007 | Limites agregados na leitura, hash por stream, parciais verificados e removidos, ZIP reproduzível; orçamento de medição por recurso | PASS |
| KGC-008 | Sem jogo confirmado: zero elegíveis, `InformationalOnly`, `sessionConfirmed: false` | PASS |

## 4. APIs utilizadas

Nenhuma API do Windows. APIs .NET novas nesta revisão: `System.Xml` (`XmlReader`/`XmlWriter` com `DtdProcessing.Prohibit`,
`XmlResolver = null`), `System.Text.Json` (`JsonDocument`, `Utf8JsonWriter`) e `SHA256.HashData(Stream)` — todas no
empacotador (ferramenta de desenvolvimento). Planejamento de APIs Win32 e garantias por API: `docs/API_MATRIX.md`.

## 5. Dependências novas

Nenhuma. Versões inalteradas (System.CommandLine 2.0.15, xunit.v3 4.0.3); restauração em modo travado.

## 6. Decisões e ADRs

Revisados: 0003, 0004, 0005 (reescrito), 0006, 0009. Novo: 0012. Hipóteses novas H-19…H-22. Decisões pedidas ao
proprietário: **D-01** (restauração automática sob ABA indetectável), **D-02** (plano de energia no MVP), **D-03**
(exceções ao fechamento como sugestão) — `docs/reviews/Fase_00_Rev_01/DECISOES.md`.

## 7. Riscos

- Nada foi executado em Windows (scripts `.ps1`, NTFS/junctions, console).
- KGC-004/005 estão em design: as garantias só valem após os testes REC-*/CON-* nas Fases 2–3.
- ABA em prioridade/EcoQoS é indetectável pelas APIs; mitigação depende de D-01.
- Classificação positiva de processos só existe em fixtures; a classificação real é da Fase 1.
- Sanitização baseada em valores conhecidos e varredura de segredos de alta confiança: revisar `evidence/` antes de repassar.
- Empacotador: janela entre checagem de link e leitura (ferramenta local, risco aceito).
- Contratos alterados sem nova `schemaVersion` de perfil (pré-lançamento, H-21); saída de `plan` foi para `schemaVersion` 2.

## 8. Não executado (NOT_RUN) e implementado mas não validado

| Item | Motivo |
|---|---|
| Build, testes e scripts `.ps1` no Windows 11 de referência | Sem acesso à máquina; ambiente Linux |
| `collect-diagnostics.ps1` (inventário CIM) | Idem; hardware real não confirmado |
| Junctions NTFS no empacotador | Só links simbólicos Linux testados |
| Testes REC-R1…R17, REC-CAP, CON-1…6 | Exigem journal/executor (Fases 2–3); especificados em `docs/TEST_PLAN.md` |
| Smoke tests Windows | Fase 3, opt-in |
| TRX, cobertura, verificação de vulnerabilidades | H-07, H-08 |
| Divisão do ZIP acima do limite | Não implementada; geração falha em vez de omitir fontes |
| Seleção explícita de imagens com prévia e metadados | Não implementada; imagens são excluídas |

## 9. Implementado × incompleto

**Implementado e testado aqui:** contratos; política (Rev 02); planejador com sessão confirmada; detector manual; leitores
JSON estritos; `doctor`; `plan --dry-run`; adaptador falso; provas de arquitetura (inclui somente ações reversíveis);
empacotador Rev 02; scripts `.sh`.
**Somente design:** journal, reconciliação, coordenação e Recovery (ADR 0005/0006); UI (ADR 0002); benchmark.
**Não iniciado:** Fase 1 em diante.

## 10. Comandos reais executados (a partir do commit do pacote)

```bash
scripts/build.sh 00 02               # dotnet restore KaguyaGameCore.sln --locked-mode; dotnet build -c Release --no-restore → evidence/build.log
scripts/test.sh 00 02                # dotnet test --solution ... -c Release --no-build --filter-not-trait Category=WindowsSmoke
                                     #   --results-directory-layout per-module --report-xunit-ctrf --report-xunit-junit → evidence/test.log, evidence/test-results/
scripts/collect-diagnostics.sh 00 02 # kgc doctor --json → evidence/environment.json; dotnet --info → evidence/dotnet-info.txt
dotnet src/KGC.Cli/bin/Release/net10.0/kgc.dll plan --dry-run [...]  # → evidence/cli-plan-dry-run.{txt,json}
scripts/export-review.sh 00 02 587be4e
```

Verificação externa feita após gerar o pacote: `sha256sum -c`, `unzip -t`, conferência de cada hash do manifesto, análise
dos dois `tests.junit.xml` e de todos os `.json` de `evidence/` com parsers Python (`xml.etree.ElementTree`, `json`) e
comparação JUnit × CTRF, e restore/build/test a partir do conteúdo extraído do ZIP.

Resultado do `plan --dry-run` (fixtures sintéticas): perfil Gamer com jogo confirmado — 3 elegíveis após consentimento,
1 bloqueada (Discord, `PreservedApp`), 1 descartada, 1 sem mudança, 0 informativas, 0 executadas; perfil com jogo ausente —
`sessionConfirmed: false`, 0 elegíveis, 3 informativas; perfil Diagnóstico — tudo bloqueado; perfil perigoso — rejeitado (código 1).

## 11. Reprodução

```text
scripts/build.(ps1|sh) 00 02 → scripts/test.(ps1|sh) 00 02 → scripts/collect-diagnostics.(ps1|sh) 00 02
→ scripts/export-review.(ps1|sh) 00 <nova-revisão> 587be4e
```

O empacotador recusa sobrescrever revisão existente e árvore git suja. Com mesmas entradas e mesmo `createdUtc`, o ZIP é
idêntico byte a byte (testado); `createdUtc` real muda a cada geração.

## 12. Recuperação

Não há estado do sistema a recuperar (`docs/SAFETY.md` §8).

## 13. Questões para Kaguya

1. A tabela R1–R17 (ADR 0005 §4) cobre os pontos de interrupção esperados? Em especial R2 (`Prepared` com leitura igual ao
   pretendido ⇒ conflito sem restauração automática) e R14 (cauda incompleta descartada pelo protocolo de publicação).
2. A âncora com write-through é evidência suficiente para detectar perda de sufixo, dado o limite declarado (perda conjunta)?
3. A matriz do ADR 0005 §6 e a transferência por abandono do mutex atendem KGC-005? Plano de energia desativado até prova
   (D-02) é aceitável como "permanece desativado"?
4. Excluir imagens por padrão atende o critério "seleção e prévia explícitas … ou excluídas"?
5. A conferência JUnit × CTRF por (total, falhas+erros, ignorados) é o critério de contagem esperado?

## 14. Próximos passos (aguardando liberação técnica)

Com a liberação técnica da Rev 02, aplica-se a autorização já registrada do proprietário para a **Fase 1 — Diagnóstico**
(inventário somente leitura, identidade verificada, classificação positiva real, sensores CPU/RAM/disco, `kgc inventory`,
primeira execução no Windows). Nada disso foi iniciado.
