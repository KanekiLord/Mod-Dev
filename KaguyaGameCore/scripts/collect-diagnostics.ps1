# Uso: ./scripts/collect-diagnostics.ps1 [-Phase 00 -Revision 01]   (executar depois de build.ps1)
# SOMENTE LEITURA: consultas CIM e 'kgc doctor'. Não coleta nome de usuário, nome da máquina,
# números de série, lista de processos, contas ou caminhos pessoais. Nenhuma configuração é alterada.
param([string]$Phase = '', [string]$Revision = '')
. (Join-Path $PSScriptRoot '_common.ps1')
$evid = Get-KgcEvidenceDir $Phase $Revision
New-Item -ItemType Directory -Force -Path $evid | Out-Null

$kgc = Join-Path $script:KgcRoot 'src/KGC.Cli/bin/Release/net10.0/kgc.dll'
& dotnet $kgc doctor --json | Set-Content -Path (Join-Path $evid 'environment.json') -Encoding utf8
& dotnet --info 2>&1 | ForEach-Object { "$_" } | Set-Content -Path (Join-Path $evid 'dotnet-info.txt') -Encoding utf8

if ($IsWindows -or $env:OS -eq 'Windows_NT') {
    $os = Get-CimInstance -ClassName Win32_OperatingSystem | Select-Object Caption, Version, BuildNumber, OSArchitecture
    $cpu = Get-CimInstance -ClassName Win32_Processor | Select-Object Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed
    $mem = (Get-CimInstance -ClassName Win32_ComputerSystem).TotalPhysicalMemory
    $gpu = Get-CimInstance -ClassName Win32_VideoController | Select-Object Name, DriverVersion, DriverDate, VideoProcessor
    $disk = Get-PhysicalDisk -ErrorAction SilentlyContinue | Select-Object FriendlyName, MediaType, BusType, Size
    [ordered]@{
        schemaVersion = 1
        note = 'Inventário somente leitura via CIM; AdapterRAM do Win32_VideoController não é confiável acima de 4 GB e não é usado.'
        os = $os; cpu = $cpu; totalPhysicalMemoryBytes = $mem; gpu = $gpu; physicalDisks = $disk
    } | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $evid 'windows-inventory.json') -Encoding utf8
}
Write-Host "Diagnóstico gravado em $evid"
