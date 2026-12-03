# Uso: ./scripts/collect-diagnostics.ps1 [-Phase 00 -Revision 01]   (executar depois de build.ps1)
# SOMENTE LEITURA: consultas CIM, 'kgc doctor', 'kgc sensors' e verificação de vulnerabilidades. Não coleta nome de usuário, nome da máquina,
# números de série, lista de processos, contas ou caminhos pessoais. Nenhuma configuração é alterada.
param([string]$Phase = '', [string]$Revision = '')
. (Join-Path $PSScriptRoot '_common.ps1')
$evid = Get-KgcEvidenceDir $Phase $Revision
New-Item -ItemType Directory -Force -Path $evid | Out-Null

$kgc = Join-Path $script:KgcRoot 'src/KGC.Cli/bin/Release/net10.0/kgc.dll'
& dotnet $kgc doctor --json | Set-Content -Path (Join-Path $evid 'environment.json') -Encoding utf8
& dotnet --info 2>&1 | ForEach-Object { "$_" } | Set-Content -Path (Join-Path $evid 'dotnet-info.txt') -Encoding utf8

# H-08: verificação de vulnerabilidades (consulta somente leitura à fonte de NuGet.config).
$vuln = Join-Path $evid 'vulnerable-packages.txt'
Set-Content -Path $vuln -Value '$ dotnet list KaguyaGameCore.sln package --vulnerable --include-transitive' -Encoding utf8
& dotnet list (Join-Path $script:KgcRoot 'KaguyaGameCore.sln') package --vulnerable --include-transitive 2>&1 | ForEach-Object { "$_" } | Add-Content -Path $vuln -Encoding utf8
Add-Content -Path $vuln -Value "# exit=$LASTEXITCODE" -Encoding utf8

# Fase 1: sensores reais (somente leitura). O inventário completo NÃO entra em evidência (nomes de processos podem ser
# pessoais, H-35); o 'doctor' já registra só contagens. Fora do Windows o comando retorna 3 sem simular resultado.
$sensors = Join-Path $evid 'cli-sensors.txt'
Set-Content -Path $sensors -Value '$ kgc sensors --json' -Encoding utf8
& dotnet $kgc sensors --json 2>&1 | ForEach-Object { "$_" } | Add-Content -Path $sensors -Encoding utf8
Add-Content -Path $sensors -Value "# exit=$LASTEXITCODE" -Encoding utf8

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
