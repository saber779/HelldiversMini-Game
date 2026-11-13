param(
    [ValidateRange(30, 600)][int]$DelaySeconds = 60,
    [string]$ReportRelativePath = 'Art/EliteField/Shutdown.json'
)

$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$reportPath = [IO.Path]::GetFullPath((Join-Path $taskRoot $ReportRelativePath))
if (-not $reportPath.StartsWith($taskRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Shutdown report must stay inside the project workspace.'
}
$chinaZone = [TimeZoneInfo]::FindSystemTimeZoneById('China Standard Time')
$scheduledAt = [TimeZoneInfo]::ConvertTime([DateTimeOffset]::UtcNow, $chinaZone)
$state = [ordered]@{
    status = 'scheduled'
    scheduledAt = $scheduledAt.ToString('o')
    shutdownAt = $scheduledAt.AddSeconds($DelaySeconds).ToString('o')
    delaySeconds = $DelaySeconds
    processId = $PID
    mode = 'normal'
    forceCloseApplications = $false
    authorization = 'User requested shutdown after task completion.'
}
$state | ConvertTo-Json | Set-Content -LiteralPath $reportPath -Encoding UTF8
Start-Sleep -Seconds $DelaySeconds
$state.status = 'shutdown_requested'
$state | ConvertTo-Json | Set-Content -LiteralPath $reportPath -Encoding UTF8

# The timer is in this helper. A zero shutdown timeout avoids Windows implicitly
# enabling forced application closure for a nonzero shutdown.exe timeout.
& (Join-Path $env:WINDIR 'System32/shutdown.exe') /s /t 0
$state['exitCode'] = $LASTEXITCODE
if ($LASTEXITCODE -ne 0) {
    $state.status = 'failed'
    $state | ConvertTo-Json | Set-Content -LiteralPath $reportPath -Encoding UTF8
    exit $LASTEXITCODE
}
$state.status = 'command_accepted'
$state | ConvertTo-Json | Set-Content -LiteralPath $reportPath -Encoding UTF8
