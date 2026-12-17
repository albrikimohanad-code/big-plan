param(
    [string]$Path = 'Assets\_Project\Foundation',
    [string]$Pattern = '',
    [ValidateSet('all', 'types', 'methods')][string]$Kind = 'all',
    [int]$MaxResults = 80,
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
$target = if ([System.IO.Path]::IsPathRooted($Path)) { $Path } else { Join-Path $root $Path }
if (-not (Test-Path $target)) { throw "Path not found: $Path" }

$files = if ((Get-Item $target).PSIsContainer) {
    [System.IO.Directory]::EnumerateFiles($target, '*.cs', [System.IO.SearchOption]::AllDirectories) | Sort-Object
} else {
    @((Resolve-Path $target).Path)
}

$rxType = [regex]::new('^\s*(?:public|internal|private|protected)?\s*(?:static\s+|sealed\s+|abstract\s+|partial\s+)*(?:class|struct|enum|interface|record)\s+([A-Za-z_][A-Za-z0-9_]*)', [System.Text.RegularExpressions.RegexOptions]::Compiled)
$rxMethod = [regex]::new('^\s*(?:public|internal|private|protected)\s+(?:static\s+|virtual\s+|override\s+|sealed\s+|async\s+|extern\s+|new\s+)*(?:[A-Za-z_][A-Za-z0-9_<>\[\],\.\?\s]*?\s+)([A-Za-z_][A-Za-z0-9_]*)\s*\(', [System.Text.RegularExpressions.RegexOptions]::Compiled)
$rxFilter = if ($Pattern) { [regex]::new($Pattern, [System.Text.RegularExpressions.RegexOptions]::IgnoreCase -bor [System.Text.RegularExpressions.RegexOptions]::Compiled) } else { $null }

$results = New-Object System.Collections.Generic.List[string]
$fileCount = 0
$totalMatched = 0

foreach ($f in $files) {
    $fileCount++
    $rel = if ($f.StartsWith($root, [System.StringComparison]::OrdinalIgnoreCase)) { $f.Substring($root.Length + 1).Replace('\', '/') } else { $f }
    $lineNum = 0
    $sr = [System.IO.StreamReader]::new($f)
    try {
        while ($null -ne ($line = $sr.ReadLine())) {
            $lineNum++
            $trimmed = $line.Trim()
            if (-not $trimmed -or $trimmed.StartsWith('//') -or $trimmed.StartsWith('/*') -or $trimmed.StartsWith('*')) { continue }

            $kindHit = ''
            if ($Kind -ne 'methods') {
                $mt = $rxType.Match($line)
                if ($mt.Success) { $kindHit = 'type' }
            }
            if (-not $kindHit -and $Kind -ne 'types') {
                $mm = $rxMethod.Match($line)
                if ($mm.Success -and -not ($trimmed -match '^(?:if|for|foreach|while|switch|catch|using|lock|return|new)\b')) {
                    $kindHit = 'method'
                }
            }
            if (-not $kindHit) { continue }
            if ($rxFilter -and -not $rxFilter.IsMatch($trimmed)) { continue }

            $totalMatched++
            if ($results.Count -lt $MaxResults) {
                $sig = if ($trimmed.Length -gt 110) { $trimmed.Substring(0, 107) + '...' } else { $trimmed }
                $results.Add("${rel}:$lineNum | $kindHit | $sig")
            }
        }
    } finally { $sr.Dispose() }
}

Write-Output "Scanned $fileCount .cs file(s) | Matched: $totalMatched (showing $($results.Count))"
foreach ($r in $results) { Write-Output $r }
