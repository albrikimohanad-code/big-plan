param(
    [Parameter(Mandatory = $true)][string]$Path,
    [ValidateSet('summary', 'scripts', 'prefabs', 'objects', 'search')][string]$Mode = 'summary',
    [string]$Pattern = '',
    [int]$Top = 5,
    [int]$MaxResults = 25,
    [string]$ProjectRoot = ''
)

$ErrorActionPreference = 'Stop'

function Resolve-WorkspaceRoot {
    param([string]$StartPath, [string]$ExplicitRoot)
    if ($ExplicitRoot -and (Test-Path (Join-Path $ExplicitRoot 'Assets'))) {
        return (Resolve-Path $ExplicitRoot).Path
    }
    foreach ($seed in @($PSScriptRoot, $StartPath, (Get-Location).Path)) {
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

function Build-MetaIndex {
    param([string]$Root, [System.Collections.Generic.HashSet[string]]$NeededGuids)
    $map = @{}
    if ($NeededGuids -and $NeededGuids.Count -eq 0) { return $map }
    $enumOpts = [System.IO.SearchOption]::AllDirectories
    foreach ($scanRoot in @((Join-Path $Root 'Assets'), (Join-Path $Root 'Packages'))) {
        if (-not (Test-Path $scanRoot)) { continue }
        foreach ($metaPath in [System.IO.Directory]::EnumerateFiles($scanRoot, '*.meta', $enumOpts)) {
            $sr = [System.IO.StreamReader]::new($metaPath)
            try {
                for ($i = 0; $i -lt 4; $i++) {
                    $line = $sr.ReadLine()
                    if ($null -eq $line) { break }
                    if ($line.StartsWith('guid: ')) {
                        $g = $line.Substring(6).Trim()
                        if (-not $NeededGuids -or $NeededGuids.Contains($g)) {
                            $assetRel = $metaPath.Substring($Root.Length + 1, $metaPath.Length - $Root.Length - 6).Replace('\', '/')
                            $map[$g] = $assetRel
                        }
                        break
                    }
                }
            } finally {
                $sr.Dispose()
            }
        }
    }
    return $map
}

function Resolve-GuidLabel {
    param([string]$Guid, [hashtable]$MetaMap, [string]$FallbackClassId)
    if ($MetaMap.ContainsKey($Guid)) {
        return [System.IO.Path]::GetFileName($MetaMap[$Guid])
    }
    if ($Guid -match '^0{16}[ef]0{15}$') { return "[UnityBuiltin]" }
    if ($FallbackClassId) { return $FallbackClassId }
    return "pkg/external:$($Guid.Substring(0,8))"
}

$root = Resolve-WorkspaceRoot -StartPath $Path -ExplicitRoot $ProjectRoot
$resolvedInput = if ([System.IO.Path]::IsPathRooted($Path)) { $Path } else { Join-Path $root $Path }
if (-not (Test-Path $resolvedInput)) { throw "File not found: $Path" }
$resolvedInput = (Resolve-Path $resolvedInput).Path

$relPath = if ($resolvedInput.StartsWith($root, [System.StringComparison]::OrdinalIgnoreCase)) {
    $resolvedInput.Substring($root.Length + 1).Replace('\', '/')
} else { $resolvedInput }

if ($Mode -eq 'search') {
    if (-not $Pattern) { throw "-Pattern is required when -Mode search is used." }
    $rxSearch = [regex]::new($Pattern, [System.Text.RegularExpressions.RegexOptions]::Compiled)
    $hits = New-Object System.Collections.Generic.List[string]
    $curTag = ''
    $curName = ''
    $lineNum = 0
    foreach ($line in [System.IO.File]::ReadLines($resolvedInput)) {
        $lineNum++
        if ($line.StartsWith('--- !u!')) {
            $curTag = $line.Substring(4)
            $curName = ''
        } elseif ($line.StartsWith('  m_Name:')) {
            $curName = $line.Substring(9).Trim()
        }
        if ($rxSearch.IsMatch($line)) {
            $label = if ($curName) { "$curTag '$curName'" } else { $curTag }
            $trimmed = $line.Trim()
            if ($trimmed.Length -gt 120) { $trimmed = $trimmed.Substring(0, 117) + '...' }
            $hits.Add("L$lineNum [$label]: $trimmed")
            if ($hits.Count -ge $MaxResults) { break }
        }
    }
    Write-Output "Search '$Pattern' in $relPath (showing $($hits.Count), max $MaxResults):"
    foreach ($h in $hits) { Write-Output $h }
    if ($hits.Count -eq 0) { Write-Output "(no matches)" }
    return
}

$fileInfo = Get-Item $resolvedInput
$sizeStr = if ($fileInfo.Length -ge 1MB) { "{0:N2} MB" -f ($fileInfo.Length / 1MB) } elseif ($fileInfo.Length -ge 1KB) { "{0:N1} KB" -f ($fileInfo.Length / 1KB) } else { "$($fileInfo.Length) B" }
$isAssetOnly = $resolvedInput.EndsWith('.asset', [System.StringComparison]::OrdinalIgnoreCase)

$counts = @{
    GameObject = 0; Transform = 0; RectTransform = 0
    PrefabInstance = 0; MonoBehaviour = 0; MissingScript = 0
}
$scriptCounts = @{}
$scriptFirstLine = @{}
$scriptEditorClass = @{}
$prefabCounts = @{}
$objectGroups = @{}
$missingScriptLines = New-Object System.Collections.Generic.List[int]
$neededGuids = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
$assetFields = New-Object System.Collections.Generic.List[string]
$assetFieldCounts = @{}

$rxHeader = [regex]::new('^--- !u!(\d+) &(-?\d+)', [System.Text.RegularExpressions.RegexOptions]::Compiled)
$rxScriptGuid = [regex]::new('m_Script:\s*\{fileID:\s*(-?\d+)(?:,\s*guid:\s*([0-9a-fA-F]{32}))?', [System.Text.RegularExpressions.RegexOptions]::Compiled)
$rxSourcePrefab = [regex]::new('m_SourcePrefab:\s*\{fileID:\s*-?\d+,\s*guid:\s*([0-9a-fA-F]{32})', [System.Text.RegularExpressions.RegexOptions]::Compiled)

$patternYaml = if ($isAssetOnly) {
    '^(--- !u!|  m_Name:|  m_Script:|  m_EditorClassIdentifier:|  [A-Za-z_][A-Za-z0-9_]*:|  - |    - )'
} else {
    '^(--- !u!|  m_Name:|  m_Script:|  m_SourcePrefab:|  m_EditorClassIdentifier:)'
}

$curClassId = ''
$curScriptGuid = ''
$curName = ''
$currentAssetField = ''

foreach ($m in (Select-String -Path $resolvedInput -Pattern $patternYaml)) {
    $line = $m.Line
    $lineNum = $m.LineNumber

    if ($line.StartsWith('--- !u!')) {
        $hm = $rxHeader.Match($line)
        if ($hm.Success) {
            $curClassId = $hm.Groups[1].Value
            $curScriptGuid = ''
            $curName = ''
            $currentAssetField = ''
            switch ($curClassId) {
                '1'    { $counts.GameObject++ }
                '4'    { $counts.Transform++ }
                '224'  { $counts.RectTransform++ }
                '1001' { $counts.PrefabInstance++ }
                '114'  { $counts.MonoBehaviour++ }
            }
        }
        continue
    }

    if ($line.StartsWith('  m_Name:')) {
        $curName = $line.Substring(9).Trim()
        if ($curClassId -eq '1' -and $curName) {
            if ($objectGroups.ContainsKey($curName)) { $objectGroups[$curName]++ } else { $objectGroups[$curName] = 1 }
        }
    } elseif ($curClassId -eq '114' -and $line.StartsWith('  m_EditorClassIdentifier:')) {
        $ec = $line.Substring(26).Trim()
        if ($curScriptGuid -and $ec -and -not $scriptEditorClass.ContainsKey($curScriptGuid)) {
            $scriptEditorClass[$curScriptGuid] = $ec
        }
    } elseif ($curClassId -eq '114' -and $line.StartsWith('  m_Script:')) {
        $sm = $rxScriptGuid.Match($line)
        if ($sm.Success) {
            $fid = $sm.Groups[1].Value
            $g = $sm.Groups[2].Value
            if ($fid -eq '0' -or -not $g) {
                $counts.MissingScript++
                if ($missingScriptLines.Count -lt 10) { $missingScriptLines.Add($lineNum) }
            } else {
                $curScriptGuid = $g
                [void]$neededGuids.Add($g)
                if ($scriptCounts.ContainsKey($g)) { $scriptCounts[$g]++ } else {
                    $scriptCounts[$g] = 1
                    $scriptFirstLine[$g] = $lineNum
                }
            }
        }
    } elseif ($curClassId -eq '1001' -and $line.StartsWith('  m_SourcePrefab:')) {
        $pm = $rxSourcePrefab.Match($line)
        if ($pm.Success) {
            $pg = $pm.Groups[1].Value
            [void]$neededGuids.Add($pg)
            if ($prefabCounts.ContainsKey($pg)) { $prefabCounts[$pg]++ } else { $prefabCounts[$pg] = 1 }
        }
    } elseif ($isAssetOnly -and $curClassId -eq '114') {
        if ($line.StartsWith('  - ') -or $line.StartsWith('    - ')) {
            if ($currentAssetField) { $assetFieldCounts[$currentAssetField]++ }
        } elseif ($line.Length -gt 2 -and $line[2] -ne ' ') {
            $cIdx = $line.IndexOf(':')
            if ($cIdx -gt 2) {
                $key = $line.Substring(2, $cIdx - 2)
                if (-not $key.StartsWith('m_')) {
                    $currentAssetField = $key
                    if (-not $assetFieldCounts.ContainsKey($key)) {
                        $assetFields.Add($key)
                        $assetFieldCounts[$key] = 0
                    }
                } else {
                    $currentAssetField = ''
                }
            }
        }
    }
}

$metaMap = if ($Mode -ne 'objects') { Build-MetaIndex -Root $root -NeededGuids $neededGuids } else { @{} }

$externalScripts = 0
foreach ($g in $scriptCounts.Keys) {
    if (-not $metaMap.ContainsKey($g) -and -not ($g -match '^0{16}[ef]0{15}$')) {
        $externalScripts += $scriptCounts[$g]
    }
}

$totalLines = if ($fileInfo.Length -lt 5MB) {
    $lc = 0; foreach ($_ in [System.IO.File]::ReadLines($resolvedInput)) { $lc++ }; $lc
} else {
    "~$([math]::Round($fileInfo.Length / 36))"
}

switch ($Mode) {
    'summary' {
        Write-Output "File: $relPath | Size: $sizeStr | Lines: $totalLines"
        Write-Output "Blocks: GameObject=$($counts.GameObject) Transform=$($counts.Transform) RectTransform=$($counts.RectTransform) PrefabInstance=$($counts.PrefabInstance) MonoBehaviour=$($counts.MonoBehaviour) MissingScript=$($counts.MissingScript) PackageScript=$externalScripts"
        if ($scriptCounts.Count -gt 0) {
            $topScripts = $scriptCounts.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First $Top | ForEach-Object {
                $lbl = Resolve-GuidLabel -Guid $_.Key -MetaMap $metaMap -FallbackClassId $scriptEditorClass[$_.Key]
                "$lbl($($_.Value))"
            }
            Write-Output "TopScripts ($($scriptCounts.Count) unique): $($topScripts -join ', ')"
        }
        if ($prefabCounts.Count -gt 0) {
            $topPrefabs = $prefabCounts.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First $Top | ForEach-Object {
                $lbl = Resolve-GuidLabel -Guid $_.Key -MetaMap $metaMap -FallbackClassId ''
                "$lbl($($_.Value))"
            }
            Write-Output "TopPrefabs ($($prefabCounts.Count) unique): $($topPrefabs -join ', ')"
        }
        if ($isAssetOnly -and $assetFields.Count -gt 0) {
            $fSummary = $assetFields | Select-Object -First 8 | ForEach-Object {
                $cnt = $assetFieldCounts[$_]
                if ($cnt -gt 0) { "$_[$cnt]" } else { $_ }
            }
            Write-Output "AssetName: '$curName' | Fields: $($fSummary -join ', ')"
        } elseif ($objectGroups.Count -gt 0) {
            $topObjs = $objectGroups.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First $Top | ForEach-Object {
                if ($_.Value -gt 1) { "$($_.Key)(x$($_.Value))" } else { $_.Key }
            }
            Write-Output "TopObjects ($($objectGroups.Count) unique): $($topObjs -join ', ')"
        }
        if ($missingScriptLines.Count -gt 0) {
            Write-Output "MissingScriptLines: $($missingScriptLines -join ', ')"
        }
    }
    'scripts' {
        Write-Output "Scripts in $relPath ($($scriptCounts.Count) unique, $($counts.MissingScript) missing):"
        $scriptCounts.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First $MaxResults | ForEach-Object {
            $resolved = if ($metaMap.ContainsKey($_.Key)) { $metaMap[$_.Key] } else { "UNRESOLVED ($($scriptEditorClass[$_.Key]))" }
            Write-Output ("{0,4}x | L{1,-7} | {2} | {3}" -f $_.Value, $scriptFirstLine[$_.Key], $_.Key, $resolved)
        }
    }
    'prefabs' {
        Write-Output "PrefabInstances in $relPath ($($prefabCounts.Count) unique, total $($counts.PrefabInstance)):"
        $prefabCounts.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First $MaxResults | ForEach-Object {
            $resolved = if ($metaMap.ContainsKey($_.Key)) { $metaMap[$_.Key] } else { "UNRESOLVED" }
            Write-Output ("{0,4}x | {1} | {2}" -f $_.Value, $_.Key, $resolved)
        }
    }
    'objects' {
        Write-Output "GameObjects in $relPath ($($objectGroups.Count) unique names, total $($counts.GameObject)):"
        $objectGroups.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First $MaxResults | ForEach-Object {
            Write-Output ("{0,4}x | {1}" -f $_.Value, $_.Key)
        }
    }
}
