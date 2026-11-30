# Fase 00 Rev 01 — registro de decisões

Registradas separadamente, conforme Plano Mestre v1.1 §0.4 e §13.2. O engenheiro apenas transcreve; não decide.

| Decisão | Responsável | Data | Conteúdo | Fonte |
|---|---|---|---|---|
| Classificação técnica da entrega Rev 01 | Kaguya (auditoria) | 2026-11-30 | **REPROVADA**. Plano Mestre v1.0: APROVADA COM RESSALVAS. Reprodução independente: BLOQUEADA POR FALTA DE EVIDÊNCIAS (sem SDK no ambiente da auditoria). Achados: P1 KGC-001, 003, 004, 005, 006; P2 KGC-002, 007, 008; nenhum P0 | `parecer-kaguya/AUDIT_REPORT.md`, `AUDIT_STATUS.json` |
| Autorização da Fase 1 | Proprietário | 2026-11-30 | Concedida, condicionada à liberação técnica da Fase 00 Rev 02 (`nextPhaseTechnicallyCleared: false`) | `AUDIT_STATUS.json`, Plano Mestre v1.1 "Registro de decisão" |
| Atualização do Plano Mestre para v1.1 | Proprietário | 2026-11-30 | v1.1 vigente (SHA-256 `09bd4779bb1af2e113a7a57c2db7a8f09e30bac037309f04c44ea0bf75c65b11`) | `docs/spec/Kaguya_Game_Core_Plano_Mestre_v1.1.md` |
| Liberação técnica da Rev 02 | Kaguya | — | **Pendente** | — |

Consequência para o engenheiro: a Fase 1 **não** foi iniciada. Trabalho limitado à Rev 02 da Fase 00.

Integridade do material recebido: ZIP Rev 01 `6ac2887d4abbef93330e854ff55b6cdbef085f3472672819fefcaa497b824a72` (igual ao
entregue); Plano Mestre v1.0 `3c01e66d5104ec7d14d26b52b9047c1cc983cc868208efcedbb5e3d8e9247dc3`.

## Decisões pedidas ao proprietário (abertas)

| ID | Pergunta | Recomendação do engenheiro | Origem |
|---|---|---|---|
| D-01 | Restauração automática de prioridade/EcoQoS quando a leitura é igual ao aplicado e o handle foi mantido, aceitando risco residual de ABA indetectável? | Aceitar somente com o handle mantido continuamente desde o `Prepared`; após crash do motor, sempre manual | ADR 0005 §8 |
| D-02 | Plano de energia: manter desativado no MVP ou provar exclusão global entre sessões em VM na Fase 3? | Manter desativado no MVP | ADR 0005 §8, ADR 0006 |
| D-03 | Alguma exceção futura ao "fechamento apenas como sugestão" (por exemplo, fechamento cooperativo com diálogo de salvamento)? | Nenhuma no escopo vigente | ADR 0012 |
