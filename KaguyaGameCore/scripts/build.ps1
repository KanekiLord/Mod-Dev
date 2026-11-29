# Uso: ./scripts/build.ps1 [-Phase 00 -Revision 01]
# Restaura em modo travado e compila em Release. Saída real em <evidências>/build.log.
param([string]$Phase = '', [string]$Revision = '')
. (Join-Path $PSScriptRoot '_common.ps1')
$evid = Get-KgcEvidenceDir $Phase $Revision
New-Item -ItemType Directory -Force -Path $evid | Out-Null
$log = Join-Path $evid 'build.log'
Set-Content -Path $log -Value "# KGC build — $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))`n# dotnet $(dotnet --version)" -Encoding utf8
$sln = Join-Path $script:KgcRoot 'KaguyaGameCore.sln'
$code = Invoke-KgcLogged $log 'dotnet' @('restore', $sln, '--locked-mode')
if ($code -eq 0) { $code = Invoke-KgcLogged $log 'dotnet' @('build', $sln, '-c', 'Release', '--no-restore') }
Add-Content -Path $log -Value "# exit=$code" -Encoding utf8
exit $code
