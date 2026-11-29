# Funções comuns dos scripts Windows (PowerShell 7+ ou Windows PowerShell 5.1).
# ESTADO: NOT_RUN na Fase 00 Rev 01 (escritos sem acesso a Windows/PowerShell). Ver REVIEW_SUMMARY.md.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:KgcRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
# O runner de testes (Microsoft.Testing.Platform) traz telemetria transitiva; desativada explicitamente.
$env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error "'dotnet' não encontrado no PATH. Instale o .NET 10 SDK (ver docs/adr/0001-runtime-dotnet10.md). Nada foi instalado automaticamente."
    exit 3
}

function Get-KgcEvidenceDir([string]$Phase, [string]$Revision) {
    if ([string]::IsNullOrEmpty($Revision)) { return (Join-Path $script:KgcRoot 'artifacts/evidence/local') }
    if ($Phase -notmatch '^[0-9]{2}$' -or $Revision -notmatch '^[0-9]{2}$') { throw 'Fase/revisão devem ter dois dígitos.' }
    return (Join-Path $script:KgcRoot "artifacts/evidence/Fase_${Phase}_Rev_${Revision}")
}

# Executa um comando nativo, espelha a saída no log e devolve o código de saída real.
function Invoke-KgcLogged([string]$LogPath, [string]$Exe, [string[]]$Arguments) {
    Add-Content -Path $LogPath -Value ("`$ $Exe " + ($Arguments -join ' ')) -Encoding utf8
    & $Exe @Arguments 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath $LogPath -Append
    return $LASTEXITCODE
}
