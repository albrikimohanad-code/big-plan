param(
    [string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path,
    [string]$Filter = ''
)
$ErrorActionPreference = 'Stop'

$coreDir = Join-Path $ProjectRoot 'Assets\_Project\Core\Simulation'
$testDir = Join-Path $ProjectRoot 'Tests\CoreSimulation'
$asmdefPath = Join-Path $coreDir 'Core.Simulation.asmdef'

# 1. Hard-rule guards
if (-not (Test-Path $asmdefPath)) {
    Write-Error "Missing Core.Simulation.asmdef at $asmdefPath"
    exit 1
}
$asmdef = Get-Content $asmdefPath -Raw | ConvertFrom-Json
if ($asmdef.noEngineReferences -ne $true) {
    Write-Error "Core.Simulation.asmdef must have noEngineReferences: true"
    exit 1
}
if ($asmdef.allowUnsafeCode -ne $false) {
    Write-Error "Core.Simulation.asmdef must have allowUnsafeCode: false"
    exit 1
}

$coreFiles = Get-ChildItem -Path $coreDir -Recurse -Filter '*.cs'
if ($coreFiles.Count -eq 0) {
    Write-Error "No .cs files found in $coreDir"
    exit 1
}

$forbidden = 'UnityEngine|UnityEditor|System\.Reflection|Newtonsoft'
$hits = $coreFiles | Select-String -Pattern $forbidden
if ($hits) {
    Write-Host "FORBIDDEN REFERENCE DETECTED IN Core.Simulation:"
    $hits | ForEach-Object { Write-Host "  $($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
    exit 1
}

# 2. Locate Roslyn csc.dll & .NET ref pack (same pattern as RunKernelTests.ps1)
$dotnetRoot = Join-Path $env:ProgramFiles 'dotnet'
$sdk = Get-ChildItem (Join-Path $dotnetRoot 'sdk') -Directory | Sort-Object { [version]($_.Name.Split('-')[0]) } | Select-Object -Last 1
$pack = Get-ChildItem (Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref') -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$refs = Get-ChildItem (Join-Path $pack.FullName 'ref') -Directory | Select-Object -First 1
$version = [version]$pack.Name

$target = Join-Path $ProjectRoot 'Temp\CoreSimTests'
New-Item -ItemType Directory -Force $target | Out-Null
$dll = Join-Path $target 'CoreSimTests.dll'
$rsp = Join-Path $target 'CoreSimTests.rsp'

$lines = @(
    '/target:exe',
    '/langversion:9',
    '/optimize+',
    '/unsafe-',
    '/nullable:disable',
    ('/out:"' + $dll + '"')
)
$lines += Get-ChildItem $refs.FullName -Filter '*.dll' | ForEach-Object { '/r:"' + $_.FullName + '"' }
$lines += $coreFiles | ForEach-Object { '"' + $_.FullName + '"' }
$lines += Get-ChildItem -Path $testDir -Filter '*.cs' | ForEach-Object { '"' + $_.FullName + '"' }
$lines | Set-Content $rsp

& dotnet (Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll') "@$rsp"
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed for CoreSimTests (exit $LASTEXITCODE)"
}

@{
    runtimeOptions = @{
        tfm = $refs.Name
        framework = @{
            name = 'Microsoft.NETCore.App'
            version = "$($version.Major).$($version.Minor).0"
        }
    }
} | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $target 'CoreSimTests.runtimeconfig.json')

# 3. Execute tests
if ($Filter -ne '') {
    & dotnet $dll -Filter $Filter
} else {
    & dotnet $dll
}
exit $LASTEXITCODE
