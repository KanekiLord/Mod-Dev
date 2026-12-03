# Revisões e pareceres

Cada entrega tem um diretório `Fase_XX_Rev_YY/` com:

- `REVIEW_SUMMARY.md` — escrito pelo engenheiro antes do empacotamento (copiado para a raiz do ZIP);
- `parecer-kaguya/` — parecer recebido, copiado **literalmente** (arquivos originais) quando o proprietário o transportar;
- `DECISOES.md` — liberação técnica e autorização do proprietário, registradas separadamente;
- `RASTREABILIDADE.md` — por achado: ID, severidade, decisão, commit, teste, evidência (a partir da Rev 02).

Estados de fase do parecer: `APPROVED`, `APPROVED_WITH_CONDITIONS`, `CHANGES_REQUIRED`. Somente o proprietário autoriza
o avanço. O engenheiro nunca registra aprovação em nome da Kaguya ou do proprietário.

| Pacote | Data | Estado |
|---|---|---|
| `KGC_Fase_00_Rev_01.zip` | 2026-11-29 | **REPROVADA** (Kaguya, 2026-11-30); parecer em `Fase_00_Rev_01/parecer-kaguya/`, decisões em `Fase_00_Rev_01/DECISOES.md` |
| `KGC_Fase_00_Rev_02.zip` | 2026-11-30 | Novos achados KGC-009…015 (só o plano de correção recebido); registro em `Fase_00_Rev_02/DECISOES.md` |
| `KGC_Fase_00_Rev_03.zip` | 2026-12-03 | Entregue para revalidação técnica; rastreabilidade em `Fase_00_Rev_03/RASTREABILIDADE.md` |
