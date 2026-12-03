#!/usr/bin/env bash
# Uso: scripts/collect-diagnostics.sh [fase revisão]   (executar depois de scripts/build.sh)
# SOMENTE LEITURA. Não coleta nome de usuário, nome da máquina, números de série nem lista de processos
# (fora do Windows 'kgc inventory' retorna 3 sem listar nada; no Windows use o .ps1, que não registra o inventário).
source "$(dirname "$0")/_common.sh"
EVID="$(kgc_evidence_dir "${1:-}" "${2:-}")"
mkdir -p "$EVID"
dotnet "$KGC_ROOT/src/KGC.Cli/bin/Release/net10.0/kgc.dll" doctor --json > "$EVID/environment.json"
{
  echo "# dotnet --info (sanitizado pelo empacotador antes de entrar no pacote)"
  dotnet --info
} > "$EVID/dotnet-info.txt" 2>&1
# H-08: verificação de vulnerabilidades (consulta somente leitura à fonte nuget.org configurada em NuGet.config).
{
  echo "\$ dotnet list KaguyaGameCore.sln package --vulnerable --include-transitive"
  rc=0
  dotnet list "$KGC_ROOT/KaguyaGameCore.sln" package --vulnerable --include-transitive || rc=$?
  echo "# exit=$rc"
} > "$EVID/vulnerable-packages.txt" 2>&1
# Comandos reais da Fase 1: fora do Windows retornam código 3 sem simular resultado; a saída é registrada como evidência.
for cmd in "inventory --json" "sensors --json"; do
  name="cli-${cmd%% *}.txt"
  {
    echo "\$ kgc $cmd"
    rc=0
    dotnet "$KGC_ROOT/src/KGC.Cli/bin/Release/net10.0/kgc.dll" $cmd || rc=$?
    echo "# exit=$rc"
  } > "$EVID/$name" 2>&1
done
echo "Diagnóstico gravado em $EVID (environment.json, dotnet-info.txt, vulnerable-packages.txt, cli-*.txt)."
