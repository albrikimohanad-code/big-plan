param(
    [string]$ScopeFolder = 'Assets\_Project',
    [string[]]$Extensions = @('.prefab', '.unity', '.asset', '.mat', '.shader', '.controller', '.overrideController', '.inputactions', '.terrainlayer'),
    [switch]$IncludeScripts,
    [int]$MaxResults = 60,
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
$scopeFull = if ([System.IO.Path]::IsPathRooted($ScopeFolder)) { $ScopeFolder } else { Join-Path $root $ScopeFolder }
if (-not (Test-Path $scopeFull)) { throw "ScopeFolder not found: $ScopeFolder" }

$extSet = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
foreach ($e in $Extensions) {
    $norm = if ($e.StartsWith('.')) { $e } else { ".$e" }
    [void]$extSet.Add($norm)
}

# 1. Collect all referenced GUIDs across Assets/, ProjectSettings/EditorBuildSettings.asset, Assets/Settings/
$referencedGuids = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
$refExts = @('*.unity', '*.prefab', '*.asset', '*.mat', '*.controller', '*.overrideController', '*.anim', '*.asmdef', '*.inputactions', '*.terrainlayer')
$rxGuid = [regex]::new('guid:\s*([0-9a-fA-F]{32})', [System.Text.RegularExpressions.RegexOptions]::Compiled)
$rxQuotedGuid = [regex]::new('"GUID:([0-9a-fA-F]{32})"', [System.Text.RegularExpressions.RegexOptions]::Compiled)

$scanFiles = New-Object System.Collections.Generic.List[string]
foreach ($pat in $refExts) {
    foreach ($f in [System.IO.Directory]::EnumerateFiles((Join-Path $root 'Assets'), $pat, [System.IO.SearchOption]::AllDirectories)) {
        $scanFiles.Add($f)
    }
}
$ebs = Join-Path $root 'ProjectSettings\EditorBuildSettings.asset'
if (Test-Path $ebs) { $scanFiles.Add($ebs) }
$gfx = Join-Path $root 'ProjectSettings\GraphicsSettings.asset'
if (Test-Path $gfx) { $scanFiles.Add($gfx) }

foreach ($sf in $scanFiles) {
    foreach ($m in (Select-String -Path $sf -Pattern 'guid:\s*[0-9a-fA-F]{32}|"GUID:[0-9a-fA-F]{32}"')) {
        foreach ($gm in $rxGuid.Matches($m.Line)) { [void]$referencedGuids.Add($gm.Groups[1].Value) }
        foreach ($qm in $rxQuotedGuid.Matches($m.Line)) { [void]$referencedGuids.Add($qm.Groups[1].Value) }
    }
}

# 2. Check target assets under ScopeFolder
$orphans = New-Object System.Collections.Generic.List[string]
$inResources = 0
$checkedCount = 0

foreach ($metaPath in ([System.IO.Directory]::EnumerateFiles($scopeFull, '*.meta', [System.IO.SearchOption]::AllDirectories) | Sort-Object)) {
    $assetPath = $metaPath.Substring(0, $metaPath.Length - 5)
    if (-not (Test-Path $assetPath -PathType Leaf)) { continue }
    $ext = [System.IO.Path]::GetExtension($assetPath)
    if (-not $extSet.Contains($ext)) { continue }

    $rel = $assetPath.Substring($root.Length + 1).Replace('\', '/')
    if ($rel -match '(^|/)Resources/') { $inResources++; continue }

    $checkedCount++
    $guid = ''
    $sr = [System.IO.StreamReader]::new($metaPath)
    try {
        for ($i = 0; $i -lt 4; $i++) {
            $line = $sr.ReadLine()
            if ($null -eq $line) { break }
            if ($line.StartsWith('guid: ')) { $guid = $line.Substring(6).Trim(); break }
        }
    } finally { $sr.Dispose() }

    if ($guid -and -not $referencedGuids.Contains($guid)) {
        $sizeKB = [math]::Round((Get-Item $assetPath).Length / 1KB, 1)
        $orphans.Add("$ext | ${sizeKB}KB | $rel ($guid)")
    }
}

# 3. Optional .cs orphan check (not in YAML + 0 type refs in other .cs files)
$orphanScripts = New-Object System.Collections.Generic.List[string]
if ($IncludeScripts) {
    $allCs = [System.IO.Directory]::EnumerateFiles((Join-Path $root 'Assets'), '*.cs', [System.IO.SearchOption]::AllDirectories)
    $testCs = if (Test-Path (Join-Path $root 'Tests')) { [System.IO.Directory]::EnumerateFiles((Join-Path $root 'Tests'), '*.cs', [System.IO.SearchOption]::AllDirectories) } else { @() }
    $wordFreq = @{}
    $rxWord = [regex]::new('\b[A-Za-z_][A-Za-z0-9_]*\b', [System.Text.RegularExpressions.RegexOptions]::Compiled)
    foreach ($cs in ($allCs + $testCs)) {
        $txt = [System.IO.File]::ReadAllText($cs)
        foreach ($wm in $rxWord.Matches($txt)) {
            $w = $wm.Value
            if ($wordFreq.ContainsKey($w)) { $wordFreq[$w]++ } else { $wordFreq[$w] = 1 }
        }
    }
    $rxDecl = [regex]::new('^\s*(?:public|internal|private|protected)?\s*(?:static\s+|sealed\s+|abstract\s+|partial\s+)*(?:class|struct|enum|interface)\s+([A-Za-z_][A-Za-z0-9_]*)', [System.Text.RegularExpressions.RegexOptions]::Compiled)
    foreach ($cs in ($allCs | Sort-Object)) {
        if (-not $cs.StartsWith($scopeFull, [System.StringComparison]::OrdinalIgnoreCase)) { continue }
        $meta = "$cs.meta"
        $guid = ''
        if (Test-Path $meta) {
            foreach ($l in [System.IO.File]::ReadLines($meta)) {
                if ($l.StartsWith('guid: ')) { $guid = $l.Substring(6).Trim(); break }
            }
        }
        if ($guid -and $referencedGuids.Contains($guid)) { continue }
        $content = [System.IO.File]::ReadAllText($cs)
        if ($content -match '\[(InitializeOnLoad|MenuItem|CustomEditor|CustomPropertyDrawer|RuntimeInitializeOnLoadMethod)') { continue }
        $hasRef = $false
        $typeNames = New-Object System.Collections.Generic.List[string]
        foreach ($line in ($content -split "`n")) {
            $dm = $rxDecl.Match($line)
            if ($dm.Success) {
                $t = $dm.Groups[1].Value
                $typeNames.Add($t)
                if ($wordFreq[$t] -gt 1) { $hasRef = $true; break }
            }
        }
        if (-not $hasRef -and $typeNames.Count -gt 0) {
            $rel = $cs.Substring($root.Length + 1).Replace('\', '/')
            $orphanScripts.Add(".cs | $rel (types: $($typeNames -join ', '))")
        }
    }
}

# 4. Scene routing parity: EditorBuildSettings.asset vs WorldDefinition.asset / VillageSceneDefinition
$worldDefIds = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::Ordinal)
$worldDefPath = Join-Path $root 'Assets\_Project\Foundation\WorldDefinition.asset'
if (Test-Path $worldDefPath) {
    foreach ($m in (Select-String -Path $worldDefPath -Pattern '^\s*-\s*Id:\s*(\S+)')) {
        [void]$worldDefIds.Add($m.Matches[0].Groups[1].Value.Trim())
    }
}
$routedScenePaths = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
foreach ($af in [System.IO.Directory]::EnumerateFiles((Join-Path $root 'Assets\_Project'), '*.asset', [System.IO.SearchOption]::AllDirectories)) {
    $txt = [System.IO.File]::ReadAllText($af)
    if ($txt -match 'VillageSceneDefinition') {
        $vid = if ($txt -match 'VillageId:\s*(\S+)') { $Matches[1].Trim() } else { '' }
        $sp = if ($txt -match 'ScenePath:\s*(.+\.unity)') { $Matches[1].Trim().Replace('\', '/') } else { '' }
        if ($sp -and ($worldDefIds.Count -eq 0 -or $worldDefIds.Contains($vid))) {
            [void]$routedScenePaths.Add($sp)
        }
    }
}
$buildScenes = New-Object System.Collections.Generic.List[string]
if (Test-Path $ebs) {
    foreach ($m in (Select-String -Path $ebs -Pattern '^\s*path:\s*(.+\.unity)')) {
        $buildScenes.Add($m.Matches[0].Groups[1].Value.Trim().Replace('\', '/'))
    }
}
$unroutedBuildScenes = @($buildScenes | Where-Object { $_ -ne 'Assets/_Project/Foundation/WorldFoundation.unity' -and -not $routedScenePaths.Contains($_) })

Write-Output "Scanned $checkedCount asset(s) in $ScopeFolder (skipped $inResources in Resources/) | Unreferenced: $($orphans.Count)"
$shown = 0
foreach ($o in ($orphans | Sort-Object)) {
    if ($shown -ge $MaxResults) { Write-Output "... truncated ($($orphans.Count - $shown) more)"; break }
    Write-Output "  $o"
    $shown++
}
if ($unroutedBuildScenes.Count -gt 0) {
    Write-Output "Scenes in EditorBuildSettings but NOT linked in WorldDefinition/VillageSceneDefinition: $($unroutedBuildScenes.Count)"
    foreach ($us in $unroutedBuildScenes) { Write-Output "  $us" }
}
if ($IncludeScripts) {
    Write-Output "Unreferenced .cs scripts (no YAML GUID ref & <=1 type mention): $($orphanScripts.Count)"
    foreach ($s in ($orphanScripts | Select-Object -First $MaxResults)) {
        Write-Output "  $s"
    }
}
