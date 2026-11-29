# Uso: ./scripts/test.ps1 [-Phase 00 -Revision 01]   (executar depois de build.ps1)
# Testes WindowsSmoke (mutantes, opt-in) são SEMPRE excluídos por este script (docs/TEST_PLAN.md).
# Nomes de relatório são fixos: o padrão do xUnit inclui usuário e máquina no nome do arquivo.
param([string]$Phase = '', [string]$Revision = '')
. (Join-Path $PSScriptRoot '_common.ps1')
$evid = Get-KgcEvidenceDir $Phase $Revision
$results = Join-Path $evid 'test-results'
New-Item -ItemType Directory -Force -Path $results | Out-Null
$log = Join-Path $evid 'test.log'
Set-Content -Path $log -Value "# KGC test — $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))" -Encoding utf8
$code = Invoke-KgcLogged $log 'dotnet' @(
    'test', '--solution', (Join-Path $script:KgcRoot 'KaguyaGameCore.sln'), '-c', 'Release', '--no-build',
    '--results-directory', $results, '--filter-not-trait', 'Category=WindowsSmoke', '--results-directory-layout', 'per-module',
    '--report-xunit-ctrf', '--report-xunit-ctrf-filename', 'tests.ctrf.json',
    '--report-xunit-junit', '--report-xunit-junit-filename', 'tests.junit.xml')
Add-Content -Path $log -Value "# exit=$code" -Encoding utf8
exit $code
