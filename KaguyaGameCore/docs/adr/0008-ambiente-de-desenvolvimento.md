# ADR 0008 — Desenvolvimento em Linux na nuvem e validação no Windows

**Status:** Proposto · **Data:** 2026-11-29

## Contexto
§13 prevê que o ZIP seja produzido na máquina do proprietário. A sessão desta Fase 0 roda em contêiner Linux efêmero
na nuvem, sem Windows, PowerShell, GPU ou jogos, e sem acesso à máquina do proprietário.

## Decisão
- Código das Fases 0–2 é multiplataforma (`net10.0`) e pode ser compilado e testado aqui com evidência real.
- O ZIP da Fase 0 Rev 01 é produzido **neste contêiner** e entregue pelo branch git e pelo diretório `artifacts/review/`
  do contêiner; o proprietário pode reproduzi-lo no Windows com `scripts/export-review.ps1`.
- Scripts têm duas versões finas equivalentes: `.ps1` (canônica no Windows, **NOT_RUN** nesta revisão) e `.sh`
  (executada aqui). A lógica relevante (empacotamento, verificação) está em C#, testada.
- Tudo que depende de Windows é `NOT_RUN` com motivo; a primeira execução no Windows é critério de aceite pendente.
- .NET SDK instalado aqui com aprovação explícita do proprietário (tarball oficial, SHA-512 verificado).

## Consequências
Diferenças de plataforma (NTFS, junctions, PowerShell 5.1 vs 7, code page do console) só serão detectadas na primeira
execução no Windows. A Fase 1 (P/Invoke) exige execução em Windows real ou VM para o gate.
