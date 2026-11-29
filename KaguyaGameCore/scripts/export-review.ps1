# Uso: ./scripts/export-review.ps1 -Phase 00 -Revision 01 [-BaseCommit 1ef8f38]
# Gera artifacts/review/KGC_Fase_XX_Rev_YY.zip e .sha256 via tools/KGC.ReviewPackager.
param(
    [Parameter(Mandatory)][string]$Phase,
    [Parameter(Mandatory)][string]$Revision,
    [string]$BaseCommit = ''
)
. (Join-Path $PSScriptRoot '_common.ps1')
$evid = Get-KgcEvidenceDir $Phase $Revision
$arguments = @(
    (Join-Path $script:KgcRoot 'tools/KGC.ReviewPackager/bin/Release/net10.0/KGC.ReviewPackager.dll'),
    '--root', $script:KgcRoot, '--phase', $Phase, '--revision', $Revision,
    '--output', (Join-Path $script:KgcRoot 'artifacts/review'), '--evidence', $evid,
    '--summary', (Join-Path $script:KgcRoot "docs/reviews/Fase_${Phase}_Rev_${Revision}/REVIEW_SUMMARY.md"))
if ($BaseCommit) { $arguments += @('--base-commit', $BaseCommit) }
& dotnet @arguments
exit $LASTEXITCODE
