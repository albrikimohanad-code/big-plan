param([string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path, [string[]]$Suites=@('FoundationTests','VillageTests','SurvivalTests','NavigationTests','SocialTests','SocialLivenessTests','SchedulingTests'))
$ErrorActionPreference='Stop'
$dotnetRoot=Join-Path $env:ProgramFiles 'dotnet'
$sdk=Get-ChildItem (Join-Path $dotnetRoot 'sdk') -Directory | Sort-Object { [version]($_.Name.Split('-')[0]) } | Select-Object -Last 1
$pack=Get-ChildItem (Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref') -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
$refs=Get-ChildItem (Join-Path $pack.FullName 'ref') -Directory | Select-Object -First 1
$target=Join-Path $ProjectRoot 'Temp\FoundationKernelTests'
New-Item -ItemType Directory -Force $target | Out-Null
$version=[version]$pack.Name
foreach($suite in $Suites) {
    $dll=Join-Path $target "$suite.dll"
    $rsp=Join-Path $target "$suite.rsp"
    $lines=@('/target:exe','/langversion:latest',('/out:"'+$dll+'"'))
    $lines+=Get-ChildItem $refs.FullName -Filter *.dll | ForEach-Object {'/r:"'+$_.FullName+'"'}
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\WorldClockClimate.cs')+'"'
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\WorldFoundationSystems.cs')+'"'
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\SurvivalModels.cs')+'"'
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\SurvivalSimulation.cs')+'"'
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\CrowdNavigation.cs')+'"'
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\SocialModels.cs')+'"'
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\SurvivalSocial.cs')+'"'
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\SurvivalSocialDecisions.cs')+'"'
    $lines+='"'+(Join-Path $ProjectRoot 'Assets\_Project\Foundation\Kernel\CharacterDNA.cs')+'"'
    $lines+='"'+(Join-Path $PSScriptRoot "$suite.cs")+'"'
    $lines | Set-Content $rsp
    & dotnet (Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll') "@$rsp"
    if($LASTEXITCODE -ne 0){throw "Compilation failed for $suite"}
    @{runtimeOptions=@{tfm=$refs.Name;framework=@{name='Microsoft.NETCore.App';version="$($version.Major).$($version.Minor).0"}}} | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $target "$suite.runtimeconfig.json")
    & dotnet $dll
    if($LASTEXITCODE -ne 0){throw "Tests failed for $suite"}
}



