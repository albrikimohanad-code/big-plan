param(
    [string]$ProjectRoot = ''
)

$ErrorActionPreference = 'Stop'

function Resolve-WorkspaceRoot {
    param([string]$ExplicitRoot)
    if ($ExplicitRoot -and (Test-Path (Join-Path $ExplicitRoot 'Assets'))) {
        return (Resolve-Path $ExplicitRoot).Path
    }
    foreach ($seed in @($PSScriptRoot, (Get-Location).Path)) {
        if (-not $seed) { continue }
        $dir = if (Test-Path $seed -PathType Container) { $seed } else { Split-Path -Parent $seed }
        while ($dir) {
            if (Test-Path (Join-Path $dir 'Assets')) { return (Resolve-Path $dir).Path }
            $parent = Split-Path -Parent $dir
            if ($parent -eq $dir) { break }
            $dir = $parent
        }
    }
    throw "Could not locate Unity project root containing Assets/."
}

$root = Resolve-WorkspaceRoot -ExplicitRoot $ProjectRoot

# 1. Orphaned root .csproj files not in big plan.slnx
$slnxFiles = Get-ChildItem -Path $root -Filter '*.slnx' -File
$activeCsproj = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
foreach ($slnx in $slnxFiles) {
    $txt = [System.IO.File]::ReadAllText($slnx.FullName)
    foreach ($m in ([regex]::Matches($txt, 'Path="([^"]+\.csproj)"'))) {
        [void]$activeCsproj.Add([System.IO.Path]::GetFileName($m.Groups[1].Value))
    }
}
$staleCsproj = Get-ChildItem -Path $root -Filter '*.csproj' -File | Where-Object { -not $activeCsproj.Contains($_.Name) } | Sort-Object Name

# 2. .bak / .tmp / .orig files (skip Library, Temp, Logs, obj, .vs)
$skipDirs = [regex]::new('^(Library|Temp|Logs|obj|\.vs|\.git)[\\/]', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
$staleTempFiles = New-Object System.Collections.Generic.List[string]
foreach ($f in [System.IO.Directory]::EnumerateFiles($root, '*.*', [System.IO.SearchOption]::AllDirectories)) {
    $rel = $f.Substring($root.Length + 1)
    if ($skipDirs.IsMatch($rel)) { continue }
    $name = [System.IO.Path]::GetFileName($f)
    if ($name -match '\.(bak|tmp|orig)(\.meta)?$' -or $name -match '\.tmp\.prefab(\.meta)?$') {
        $sizeKB = [math]::Round((Get-Item $f).Length / 1KB, 1)
        $staleTempFiles.Add("$($rel.Replace('\','/')) (${sizeKB}KB)")
    }
}

# 3. Empty directories under Assets/
$emptyDirs = New-Object System.Collections.Generic.List[string]
foreach ($d in [System.IO.Directory]::EnumerateDirectories((Join-Path $root 'Assets'), '*', [System.IO.SearchOption]::AllDirectories)) {
    $entries = [System.IO.Directory]::GetFileSystemEntries($d)
    if ($entries.Count -eq 0) {
        $emptyDirs.Add($d.Substring($root.Length + 1).Replace('\', '/'))
    }
}

# 4. Known non-standard root temp folders or unused default template folders
$extraNotes = New-Object System.Collections.Generic.List[string]
foreach ($suspect in @('SchedulingTests', 'Assets\HDRPDefaultResources', 'Assets\TerrainSampleAssets')) {
    $p = Join-Path $root $suspect
    if (Test-Path $p) {
        $count = ([System.IO.Directory]::GetFiles($p, '*', [System.IO.SearchOption]::AllDirectories)).Count
        $extraNotes.Add("$($suspect.Replace('\','/')) ($count files)")
    }
}

Write-Output "=== Workspace Clutter Audit ==="
Write-Output "Stale root .csproj (not in .slnx): $($staleCsproj.Count)"
if ($staleCsproj.Count -gt 0) {
    $names = ($staleCsproj | Select-Object -First 15 | ForEach-Object { $_.Name }) -join ', '
    $more = if ($staleCsproj.Count -gt 15) { " (+$($staleCsproj.Count - 15) more)" } else { "" }
    Write-Output "  $names$more"
}
Write-Output "Stale .bak/.tmp/.orig files: $($staleTempFiles.Count)"
foreach ($t in ($staleTempFiles | Sort-Object | Select-Object -First 20)) { Write-Output "  $t" }
Write-Output "Empty directories under Assets/: $($emptyDirs.Count)"
foreach ($e in ($emptyDirs | Sort-Object)) { Write-Output "  $e" }
Write-Output "Suspect leftover/template folders: $($extraNotes.Count)"
foreach ($n in $extraNotes) { Write-Output "  $n" }
