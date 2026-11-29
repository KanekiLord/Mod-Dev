#!/usr/bin/env bash
# Funções comuns dos scripts Linux/macOS. Os scripts .ps1 são os equivalentes canônicos no Windows.
set -euo pipefail

KGC_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
# O runner de testes (Microsoft.Testing.Platform) traz telemetria transitiva; desativada explicitamente.
export TESTINGPLATFORM_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

if ! command -v dotnet >/dev/null 2>&1; then
  echo "ERRO: 'dotnet' não encontrado no PATH. Instale o .NET 10 SDK (ver docs/adr/0001-runtime-dotnet10.md). Nada foi instalado automaticamente." >&2
  exit 3
fi

# kgc_evidence_dir <fase> <revisao>: diretório de evidências da revisão (ignorado pelo git).
kgc_evidence_dir() {
  local phase="${1:-local}" revision="${2:-}"
  if [[ -n "$revision" ]]; then
    [[ "$phase" =~ ^[0-9]{2}$ && "$revision" =~ ^[0-9]{2}$ ]] || { echo "ERRO: fase/revisão devem ter dois dígitos." >&2; exit 2; }
    echo "$KGC_ROOT/artifacts/evidence/Fase_${phase}_Rev_${revision}"
  else
    echo "$KGC_ROOT/artifacts/evidence/local"
  fi
}
