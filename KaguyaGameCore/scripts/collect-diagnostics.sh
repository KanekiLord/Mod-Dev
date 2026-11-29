#!/usr/bin/env bash
# Uso: scripts/collect-diagnostics.sh [fase revisão]   (executar depois de scripts/build.sh)
# SOMENTE LEITURA. Não coleta nome de usuário, nome da máquina, números de série nem lista de processos.
source "$(dirname "$0")/_common.sh"
EVID="$(kgc_evidence_dir "${1:-}" "${2:-}")"
mkdir -p "$EVID"
dotnet "$KGC_ROOT/src/KGC.Cli/bin/Release/net10.0/kgc.dll" doctor --json > "$EVID/environment.json"
{
  echo "# dotnet --info (sanitizado pelo empacotador antes de entrar no pacote)"
  dotnet --info
} > "$EVID/dotnet-info.txt" 2>&1
echo "Diagnóstico gravado em $EVID (environment.json, dotnet-info.txt)."
