#!/usr/bin/env bash
# Uso: scripts/test.sh [fase revisão]   (executar depois de scripts/build.sh)
# Executa testes unitários e de integração. Testes da categoria WindowsSmoke (mutantes, opt-in) são
# SEMPRE excluídos por este script; eles exigem autorização e execução separada (docs/TEST_PLAN.md).
# Nomes de relatório são fixos: o padrão do xUnit inclui usuário e máquina no nome do arquivo.
source "$(dirname "$0")/_common.sh"
EVID="$(kgc_evidence_dir "${1:-}" "${2:-}")"
mkdir -p "$EVID/test-results"
set +e
{
  echo "# KGC test — $(date -u +%Y-%m-%dT%H:%M:%SZ)"
  echo "\$ dotnet test --solution KaguyaGameCore.sln -c Release --no-build --filter-not-trait Category=WindowsSmoke --results-directory-layout per-module --report-xunit-ctrf(-filename tests.ctrf.json) --report-xunit-junit(-filename tests.junit.xml)"
  dotnet test --solution "$KGC_ROOT/KaguyaGameCore.sln" -c Release --no-build \
    --results-directory "$EVID/test-results" \
    --filter-not-trait "Category=WindowsSmoke" \
    --results-directory-layout per-module \
    --report-xunit-ctrf --report-xunit-ctrf-filename tests.ctrf.json \
    --report-xunit-junit --report-xunit-junit-filename tests.junit.xml
} 2>&1 | tee "$EVID/test.log"
status=${PIPESTATUS[0]}
echo "# exit=$status" >> "$EVID/test.log"
exit "$status"
