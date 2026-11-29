#!/usr/bin/env bash
# Uso: scripts/build.sh [fase revisão]   Ex.: scripts/build.sh 00 01
# Restaura em modo travado (packages.lock.json) e compila em Release. Saída real em <evidências>/build.log.
source "$(dirname "$0")/_common.sh"
EVID="$(kgc_evidence_dir "${1:-}" "${2:-}")"
mkdir -p "$EVID"
set +e
{
  echo "# KGC build — $(date -u +%Y-%m-%dT%H:%M:%SZ)"
  echo "# dotnet $(dotnet --version)"
  echo "\$ dotnet restore KaguyaGameCore.sln --locked-mode"
  dotnet restore "$KGC_ROOT/KaguyaGameCore.sln" --locked-mode || exit $?
  echo "\$ dotnet build KaguyaGameCore.sln -c Release --no-restore"
  dotnet build "$KGC_ROOT/KaguyaGameCore.sln" -c Release --no-restore || exit $?
} 2>&1 | tee "$EVID/build.log"
status=${PIPESTATUS[0]}
echo "# exit=$status" >> "$EVID/build.log"
exit "$status"
