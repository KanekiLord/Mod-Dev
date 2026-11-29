#!/usr/bin/env bash
# Uso: scripts/export-review.sh <fase> <revisão> [commit-base]   Ex.: scripts/export-review.sh 00 01 1ef8f38
# Gera artifacts/review/KGC_Fase_XX_Rev_YY.zip e .sha256 via tools/KGC.ReviewPackager.
# Pré-requisitos: build.sh, test.sh e collect-diagnostics.sh executados para a mesma fase/revisão,
# docs/reviews/Fase_XX_Rev_YY/REVIEW_SUMMARY.md escrito e árvore commitada.
source "$(dirname "$0")/_common.sh"
PHASE="${1:?informe a fase (2 dígitos)}"
REVISION="${2:?informe a revisão (2 dígitos)}"
BASE="${3:-}"
EVID="$(kgc_evidence_dir "$PHASE" "$REVISION")"
args=(--root "$KGC_ROOT" --phase "$PHASE" --revision "$REVISION"
      --output "$KGC_ROOT/artifacts/review" --evidence "$EVID"
      --summary "$KGC_ROOT/docs/reviews/Fase_${PHASE}_Rev_${REVISION}/REVIEW_SUMMARY.md")
[[ -n "$BASE" ]] && args+=(--base-commit "$BASE")
dotnet "$KGC_ROOT/tools/KGC.ReviewPackager/bin/Release/net10.0/KGC.ReviewPackager.dll" "${args[@]}"
