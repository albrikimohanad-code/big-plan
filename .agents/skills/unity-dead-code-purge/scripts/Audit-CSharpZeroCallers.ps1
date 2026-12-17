param(
    [string]$Target = 'Assets\_Project\Foundation',
    [string[]]$SearchScopes = @('Assets\_Project\Foundation', 'Tests\Foundation'),
    [switch]$IncludePrivate,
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
$targetFull = if ([System.IO.Path]::IsPathRooted($Target)) { $Target } else { Join-Path $root $Target }
if (-not (Test-Path $targetFull)) { throw "Target not found: $Target" }

# 1. Tokenize all .cs files in SearchScopes to count identifier occurrences
$wordFreq = @{}
$rxWord = [regex]::new('\b[A-Za-z_][A-Za-z0-9_]*\b', [System.Text.RegularExpressions.RegexOptions]::Compiled)
$scannedFiles = 0
foreach ($scope in $SearchScopes) {
    $sp = if ([System.IO.Path]::IsPathRooted($scope)) { $scope } else { Join-Path $root $scope }
    if (-not (Test-Path $sp)) { continue }
    $csList = if ((Get-Item $sp).PSIsContainer) { [System.IO.Directory]::EnumerateFiles($sp, '*.cs', [System.IO.SearchOption]::AllDirectories) } else { @($sp) }
    foreach ($f in $csList) {
        $scannedFiles++
        $txt = [System.IO.File]::ReadAllText($f)
        foreach ($wm in $rxWord.Matches($txt)) {
            $w = $wm.Value
            if ($wordFreq.ContainsKey($w)) { $wordFreq[$w]++ } else { $wordFreq[$w] = 1 }
        }
    }
}

# 2. Collect UnityEvent m_MethodName references in .unity/.prefab
$unityEventMethods = New-Object System.Collections.Generic.HashSet[string]
$rxUnityMethod = [regex]::new('m_MethodName:\s*([A-Za-z_][A-Za-z0-9_]*)', [System.Text.RegularExpressions.RegexOptions]::Compiled)
foreach ($ext in @('*.unity', '*.prefab')) {
    foreach ($yf in [System.IO.Directory]::EnumerateFiles((Join-Path $root 'Assets'), $ext, [System.IO.SearchOption]::AllDirectories)) {
        foreach ($m in (Select-String -Path $yf -Pattern 'm_MethodName:\s*[A-Za-z_]')) {
            $um = $rxUnityMethod.Match($m.Line)
            if ($um.Success) { [void]$unityEventMethods.Add($um.Groups[1].Value) }
        }
    }
}

$ignoreNames = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::Ordinal)
@(
    'Awake','Start','Update','LateUpdate','FixedUpdate','OnEnable','OnDisable','OnDestroy',
    'OnValidate','OnGUI','OnInspectorGUI','OnSceneGUI','OnDrawGizmos','OnDrawGizmosSelected',
    'Reset','Main','ToString','Equals','GetHashCode','Dispose','OnBeforeSerialize','OnAfterDeserialize'
) | ForEach-Object { [void]$ignoreNames.Add($_) }

$visPattern = if ($IncludePrivate) { '(?:public|internal|private|protected)' } else { '(?:public|internal)' }
$rxType = [regex]::new("^\s*$visPattern\s+(?:static\s+|sealed\s+|abstract\s+|partial\s+)*(?:class|struct|enum|interface|record)\s+([A-Za-z_][A-Za-z0-9_]*)", [System.Text.RegularExpressions.RegexOptions]::Compiled)
$rxMethod = [regex]::new("^\s*$visPattern\s+(?:static\s+|virtual\s+|sealed\s+|async\s+|extern\s+|new\s+)*(?:[A-Za-z_][A-Za-z0-9_<>\[\],\.\?\s]*?\s+)([A-Za-z_][A-Za-z0-9_]*)\s*\(", [System.Text.RegularExpressions.RegexOptions]::Compiled)

$targetFiles = if ((Get-Item $targetFull).PSIsContainer) {
    [System.IO.Directory]::EnumerateFiles($targetFull, '*.cs', [System.IO.SearchOption]::AllDirectories) | Sort-Object
} else {
    @((Resolve-Path $targetFull).Path)
}

$hits = New-Object System.Collections.Generic.List[string]
foreach ($tf in $targetFiles) {
    $rel = $tf.Substring($root.Length + 1).Replace('\', '/')
    $lineNum = 0
    $prevAttr = ''
    foreach ($line in [System.IO.File]::ReadLines($tf)) {
        $lineNum++
        $trimmed = $line.Trim()
        if ($trimmed.StartsWith('[')) { $prevAttr += ' ' + $trimmed; continue }
        if (-not $trimmed -or $trimmed.StartsWith('//') -or $trimmed.StartsWith('/*') -or $trimmed.StartsWith('*')) { $prevAttr = ''; continue }

        if ($prevAttr -match 'InitializeOnLoad|MenuItem|CustomEditor|CustomPropertyDrawer|RuntimeInitializeOnLoadMethod|Test|UnityTest') {
            $prevAttr = ''
            continue
        }
        $prevAttr = ''

        if ($trimmed -match '\boverride\b') { continue }

        $sym = ''
        $kind = ''
        $tm = $rxType.Match($line)
        if ($tm.Success) {
            $sym = $tm.Groups[1].Value
            $kind = 'type'
        } else {
            $mm = $rxMethod.Match($line)
            if ($mm.Success -and -not ($trimmed -match '^(?:if|for|foreach|while|switch|catch|using|lock|return|new)\b')) {
                $sym = $mm.Groups[1].Value
                $kind = 'method'
            }
        }
        if (-not $sym) { continue }
        if ($ignoreNames.Contains($sym) -or $unityEventMethods.Contains($sym)) { continue }

        $count = if ($wordFreq.ContainsKey($sym)) { $wordFreq[$sym] } else { 0 }
        if ($count -le 1) {
            $hits.Add("${rel}:$lineNum | $kind | $sym")
        }
    }
}

Write-Output "Tokenized $scannedFiles .cs file(s) | Zero-caller candidates (<=1 mention): $($hits.Count)"
$shown = 0
foreach ($h in $hits) {
    if ($shown -ge $MaxResults) { Write-Output "... truncated ($($hits.Count - $shown) more)"; break }
    Write-Output "  $h"
    $shown++
}
