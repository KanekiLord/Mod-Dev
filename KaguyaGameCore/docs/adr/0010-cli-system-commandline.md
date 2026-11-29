# ADR 0010 — CLI com System.CommandLine

**Status:** Proposto · **Data:** 2026-11-29

## Contexto
§9: CLI com contratos estáveis (`doctor`, `inventory`, `plan --dry-run`, `status`, `restore`, `export-review`); comandos de
alteração real exigem flags/consentimento; dry-run não chama adaptadores mutantes.

## Decisão
- System.CommandLine **2.0.15** (MIT, Microsoft, estável). A 3.0.0 era recente demais (publicada em 2026-11-10) e tem API em evolução.
- Fase 0 registra somente `doctor` e `plan`; comandos de fases futuras **não** são registrados (sem placeholders).
- `plan` exige `--dry-run`; sem ele, código 2. Códigos: 0 sucesso, 1 entrada inválida, 2 uso incorreto.
- Saída `--json` com `schemaVersion: 1` e DTOs próprios (não serializa tipos do domínio diretamente).
- A CLI não altera a code page do console (H-11).

## Consequências
Contratos JSON passam a ser compatibilidade pública: mudanças incompatíveis exigem nova `schemaVersion`.
