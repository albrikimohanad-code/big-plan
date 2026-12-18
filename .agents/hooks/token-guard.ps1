# Antigravity lifecycle hook: token-guard (Windows PowerShell 5.1)
# Fail-open on any unexpected input or error so sessions are never blocked.

$ErrorActionPreference = 'Stop'

function Write-JsonAndExit([object]$obj) {
    $json = $obj | ConvertTo-Json -Compress -Depth 6
    [Console]::Out.WriteLine($json)
    exit 0
}

function Fail-Open([string]$eventName) {
    if ($eventName -eq 'PreInvocation') {
        Write-JsonAndExit @{ injectSteps = @(); terminationBehavior = '' }
    }
    elseif ($eventName -eq 'PreToolUse') {
        Write-JsonAndExit @{ decision = 'allow' }
    }
    else {
        [Console]::Out.WriteLine('{}')
        exit 0
    }
}

$eventName = ''
try {
    $raw = [Console]::In.ReadToEnd()
    if ([string]::IsNullOrWhiteSpace($raw)) {
        [Console]::Out.WriteLine('{}')
        exit 0
    }

    $payload = $raw | ConvertFrom-Json
    if ($null -eq $payload) {
        [Console]::Out.WriteLine('{}')
        exit 0
    }

    $eventName = [string]$payload.hookEventName

    if ($eventName -eq 'PreToolUse') {
        $toolName = ''
        if ($null -ne $payload.toolCall) {
            $toolName = [string]$payload.toolCall.name
        }
        if ($toolName -ne 'read_file' -or $null -eq $payload.toolCall.args) {
            Write-JsonAndExit @{ decision = 'allow' }
        }

        $argsObj = $payload.toolCall.args
        $targetPath = [string]$argsObj.Path
        if ([string]::IsNullOrWhiteSpace($targetPath)) {
            Write-JsonAndExit @{ decision = 'allow' }
        }

        $ext = [System.IO.Path]::GetExtension($targetPath)
        if ($ext -notin @('.unity', '.prefab', '.asset')) {
            Write-JsonAndExit @{ decision = 'allow' }
        }

        if (-not (Test-Path -LiteralPath $targetPath -PathType Leaf)) {
            Write-JsonAndExit @{ decision = 'allow' }
        }

        $fileSize = (Get-Item -LiteralPath $targetPath).Length
        if ($fileSize -le 102400) {
            Write-JsonAndExit @{ decision = 'allow' }
        }

        $hasStart = ($null -ne $argsObj.PSObject.Properties['StartLine']) -and ($null -ne $argsObj.StartLine) -and (-not [string]::IsNullOrWhiteSpace([string]$argsObj.StartLine))
        $hasEnd = ($null -ne $argsObj.PSObject.Properties['EndLine']) -and ($null -ne $argsObj.EndLine) -and (-not [string]::IsNullOrWhiteSpace([string]$argsObj.EndLine))

        $startLine = 0
        $endLine = 0
        $validStart = $hasStart -and [int]::TryParse([string]$argsObj.StartLine, [ref]$startLine)
        $validEnd = $hasEnd -and [int]::TryParse([string]$argsObj.EndLine, [ref]$endLine)

        $shouldDeny = $false
        $reason = ''
        $sizeKb = [Math]::Round($fileSize / 1024.0, 1)

        if (-not $validStart -or -not $validEnd) {
            $shouldDeny = $true
            $reason = "Blocked unbounded read of large Unity YAML ($sizeKb KB > 100 KB). Use .agents/skills/token-frugal-unity-inspector/scripts/Inspect-UnityYaml.ps1 or Select-String first, then call read_file with StartLine/EndLine (span <= 200 lines)."
        }
        elseif (($endLine - $startLine + 1) -gt 200) {
            $span = $endLine - $startLine + 1
            $shouldDeny = $true
            $reason = "Blocked wide read ($span lines > 200) of large Unity YAML ($sizeKb KB > 100 KB). Narrow with Inspect-UnityYaml.ps1 or Select-String, then call read_file with span <= 200 lines."
        }

        if ($shouldDeny) {
            Write-JsonAndExit @{ decision = 'deny'; reason = $reason }
        }

        Write-JsonAndExit @{ decision = 'allow' }
    }
    elseif ($eventName -eq 'PreInvocation') {
        $modelName = [string]$payload.modelName
        if ($modelName -notmatch '(?i)opus|carbon|neon') {
            Write-JsonAndExit @{ injectSteps = @(); terminationBehavior = '' }
        }

        $convId = [string]$payload.conversationId
        if ([string]::IsNullOrWhiteSpace($convId)) {
            $convId = 'unknown'
        }
        $safeConvId = $convId -replace '[^a-zA-Z0-9_-]', '_'

        $invNum = -1
        if ($null -ne $payload.PSObject.Properties['invocationNum'] -and $null -ne $payload.invocationNum) {
            [void][int]::TryParse([string]$payload.invocationNum, [ref]$invNum)
        }

        $txSize = 0L
        $txPath = [string]$payload.transcriptPath
        if (-not [string]::IsNullOrWhiteSpace($txPath) -and (Test-Path -LiteralPath $txPath -PathType Leaf)) {
            $txSize = (Get-Item -LiteralPath $txPath).Length
        }

        $triggered = @()
        $newMarkers = @()

        if ($invNum -ge 10) {
            $m = Join-Path $env:TEMP "agy-token-guard-$safeConvId-inv10.flag"
            if (-not (Test-Path -LiteralPath $m -PathType Leaf)) {
                $triggered += "invocationNum=$invNum (>=10)"
                $newMarkers += $m
            }
        }

        if ($txSize -gt 256000) {
            $m = Join-Path $env:TEMP "agy-token-guard-$safeConvId-tx250kb.flag"
            if (-not (Test-Path -LiteralPath $m -PathType Leaf)) {
                $txKb = [Math]::Round($txSize / 1024.0, 0)
                $triggered += "transcript=${txKb}KB (>250KB)"
                $newMarkers += $m
            }
        }

        if ($triggered.Count -gt 0) {
            $stamp = (Get-Date).ToUniversalTime().ToString('o')
            foreach ($marker in $newMarkers) {
                try {
                    Set-Content -LiteralPath $marker -Value $stamp -NoNewline -Encoding UTF8
                }
                catch {
                    # Ignore marker write failure; still emit reminder fail-open.
                }
            }

            $detail = $triggered -join ', '
            $msg = "Token guard ($modelName, $detail): keep reads <=150 lines, delegate routine work to Helium/Orchestrator, and consider /compact or model switch if continuing."
            Write-JsonAndExit @{
                injectSteps = @(
                    @{
                        systemMessage = @{
                            systemMessage = $msg
                        }
                    }
                )
                terminationBehavior = ''
            }
        }

        Write-JsonAndExit @{ injectSteps = @(); terminationBehavior = '' }
    }
    else {
        Fail-Open $eventName
    }
}
catch {
    Fail-Open $eventName
}
