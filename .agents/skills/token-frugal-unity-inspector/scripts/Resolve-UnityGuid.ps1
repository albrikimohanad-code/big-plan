param(
    [string[]]$Guid = @(),
    [string]$AssetPath = '',
    [string]$FromYaml = '',
    [int]$MaxResults = 40,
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

if ($AssetPath) {
    $fullAsset = if ([System.IO.Path]::IsPathRooted($AssetPath)) { $AssetPath } else { Join-Path $root $AssetPath }
    $metaFile = "$fullAsset.meta"
    if (-not (Test-Path $metaFile)) { throw "Meta file not found: $metaFile" }
    $sr = [System.IO.StreamReader]::new($metaFile)
    try {
        while ($null -ne ($line = $sr.ReadLine())) {
            if ($line.StartsWith('guid: ')) {
                $rel = $fullAsset.Substring($root.Length + 1).Replace('\', '/')
                Write-Output "$($line.Substring(6).Trim()) <- $rel"
                return
            }
        }
    } finally { $sr.Dispose() }
    throw "No guid found in $metaFile"
}

$targets = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
foreach ($g in $Guid) {
    if ($g) { [void]$targets.Add($g.Trim()) }
}

if ($FromYaml) {
    $yamlFull = if ([System.IO.Path]::IsPathRooted($FromYaml)) { $FromYaml } else { Join-Path $root $FromYaml }
    if (-not (Test-Path $yamlFull)) { throw "YAML file not found: $yamlFull" }
    $rx = [regex]::new('guid:\s*([0-9a-fA-F]{32})', [System.Text.RegularExpressions.RegexOptions]::Compiled)
    foreach ($m in (Select-String -Path $yamlFull -Pattern 'guid:\s*[0-9a-fA-F]{32}')) {
        foreach ($gm in $rx.Matches($m.Line)) {
            [void]$targets.Add($gm.Groups[1].Value)
        }
    }
}

if ($targets.Count -eq 0) {
    throw "Provide -Guid <hex>, -AssetPath <path>, or -FromYaml <file>."
}

$map = @{}
foreach ($scanDir in @((Join-Path $root 'Assets'), (Join-Path $root 'Packages'))) {
    if (-not (Test-Path $scanDir)) { continue }
    foreach ($metaPath in [System.IO.Directory]::EnumerateFiles($scanDir, '*.meta', [System.IO.SearchOption]::AllDirectories)) {
        $sr = [System.IO.StreamReader]::new($metaPath)
        try {
            for ($i = 0; $i -lt 4; $i++) {
                $line = $sr.ReadLine()
                if ($null -eq $line) { break }
                if ($line.StartsWith('guid: ')) {
                    $g = $line.Substring(6).Trim()
                    if ($targets.Contains($g)) {
                        $rel = $metaPath.Substring($root.Length + 1, $metaPath.Length - $root.Length - 6).Replace('\', '/')
                        $map[$g] = $rel
                    }
                    break
                }
            }
        } finally { $sr.Dispose() }
    }
}

$shown = 0
foreach ($g in ($targets | Sort-Object)) {
    if ($shown -ge $MaxResults) {
        Write-Output "... truncated ($($targets.Count - $shown) more)"
        break
    }
    if ($map.ContainsKey($g)) {
        Write-Output "$g -> $($map[$g])"
    } elseif ($g -match '^0{16}[ef]0{15}$') {
        Write-Output "$g -> [UnityBuiltin]"
    } else {
        Write-Output "$g -> UNRESOLVED (Packages or missing)"
    }
    $shown++
}
