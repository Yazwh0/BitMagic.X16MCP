# Started by X16M as it closes, when a newer version is known. Waits for that X16M to go,
# then updates the tool if no other X16M from the same install is still running. Short-lived:
# if others are running it just exits, and the last one to close tries again.
param(
    [int]$ParentPid,
    [string]$StoreDir,
    [string]$Version,
    [string]$StateDir,
    [string]$ToolPath = '',
    [string]$Feed = ''
)

$logPath = Join-Path $StateDir 'x16m.log'
function Write-UpdateLog([string]$message) {
    $line = '{0} [updater {1}] {2}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $PID, $message
    try { Add-Content -LiteralPath $logPath -Value $line } catch { }
}

# one update at a time, should two X16Ms close together
try {
    $lock = [System.IO.File]::Open((Join-Path $StateDir 'update.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
} catch {
    Write-UpdateLog 'another update is already running'
    exit 0
}

try {
    $parent = Get-Process -Id $ParentPid -ErrorAction SilentlyContinue
    if ($parent -and -not $parent.WaitForExit(30000)) {
        Write-UpdateLog "X16M $ParentPid still running after 30s, leaving the update for next time"
        exit 0
    }

    $prefix = $StoreDir.TrimEnd('\', '/') + '\'
    function Get-FromStore([string]$name) {
        Get-Process $name -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -and $_.Path.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase) }
    }

    $others = @(Get-FromStore 'X16M')
    if ($others.Count -gt 0) {
        Write-UpdateLog ('other X16Ms still running ({0}), leaving the update to the last one to close' -f (($others | ForEach-Object Id) -join ', '))
        exit 0
    }

    # nothing but X16M starts the bundled X16D, so with no X16M left these are orphans, and
    # they'd stop the old version's folder being removed
    foreach ($orphan in @(Get-FromStore 'X16D')) {
        Write-UpdateLog "stopping orphaned X16D $($orphan.Id)"
        Stop-Process -Id $orphan.Id -Force -ErrorAction SilentlyContinue
        $orphan.WaitForExit(5000) | Out-Null
    }

    $dotnetArgs = @('tool', 'update')
    if ($ToolPath) { $dotnetArgs += @('--tool-path', $ToolPath) } else { $dotnetArgs += '-g' }
    $dotnetArgs += @('BitMagic.X16M', '--version', $Version)
    if ($Feed) { $dotnetArgs += @('--add-source', $Feed) }

    Write-UpdateLog ('running dotnet ' + ($dotnetArgs -join ' '))
    Push-Location $StateDir
    try {
        $output = (& dotnet @dotnetArgs 2>&1 | Out-String).Trim()
        $code = $LASTEXITCODE
    } finally {
        Pop-Location
    }
    Write-UpdateLog "dotnet exited with $code`: $output"
    Set-Content -LiteralPath (Join-Path $StateDir 'last-update.txt') -Value ('{0} {1} exit {2}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Version, $code)
} finally {
    $lock.Dispose()
}
