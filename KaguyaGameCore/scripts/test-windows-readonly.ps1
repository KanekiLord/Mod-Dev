# Uso: ./scripts/test-windows-readonly.ps1 [-Phase 01 -Revision 01]   (executar depois de build.ps1, no Windows)
# Executa SOMENTE os testes reais da categoria WindowsReadOnly (Fase 1). Eles não alteram nada no sistema: apenas
# enumeram processos, abrem handles com PROCESS_QUERY_LIMITED_INFORMATION / TOKEN_QUERY e leem sensores.
# Sem este script (ou sem KGC_RUN_WINDOWS_READONLY=1) esses testes são IGNORADOS e relatados como NOT_RUN.
# Testes WindowsSmoke (mutantes) continuam excluídos. Executar sem privilégios de administrador.
param([string]$Phase = '', [string]$Revision = '')
. (Join-Path $PSScriptRoot '_common.ps1')
if (-not $IsWindows -and $PSVersionTable.PSEdition -eq 'Core') {
    Write-Error 'Este script exige Windows.'
    exit 3
}
$evid = Get-KgcEvidenceDir $Phase $Revision
$results = Join-Path $evid 'test-results-windows-readonly'
New-Item -ItemType Directory -Force -Path $results | Out-Null
$log = Join-Path $evid 'test-windows-readonly.log'
Set-Content -Path $log -Value "# KGC test WindowsReadOnly — $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))" -Encoding utf8
$env:KGC_RUN_WINDOWS_READONLY = '1'
try {
    $code = Invoke-KgcLogged $log 'dotnet' @(
        'test', '--solution', (Join-Path $script:KgcRoot 'KaguyaGameCore.sln'), '-c', 'Release', '--no-build',
        '--results-directory', $results, '--filter-trait', 'Category=WindowsReadOnly', '--results-directory-layout', 'per-module',
        '--report-xunit-ctrf', '--report-xunit-ctrf-filename', 'tests-windows-readonly.ctrf.json',
        '--report-xunit-junit', '--report-xunit-junit-filename', 'tests-windows-readonly.junit.xml')
}
finally {
    Remove-Item Env:\KGC_RUN_WINDOWS_READONLY -ErrorAction SilentlyContinue
}
Add-Content -Path $log -Value "# exit=$code" -Encoding utf8
exit $code
