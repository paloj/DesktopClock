# Windows x64, PowerShell 7. Each measurement gets a new process and in-memory settings.
[CmdletBinding()]
param(
    [string[]]$Scenarios = @('basic','basic4k','minute','factory','factory4k','thin','led','flip','alpha4k',
        'dashboard','summon','animation','widgets','watch','cycle','tasks','multi','editors','settings','hidden'),
    [ValidateRange(4,10000)][int]$Rounds = 8,
    [ValidateRange(0,86400)][int]$IdleSeconds = 0,
    [switch]$Natural,
    [switch]$CheckBudgets
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dotnet = Join-Path $root '.tools/dotnet.exe'
if (!(Test-Path $dotnet)) { throw "Missing repository SDK" }
$artifacts = Join-Path $root '.tools/measure'
$output = Join-Path $artifacts (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
New-Item -ItemType Directory -Path $output -Force | Out-Null
& $dotnet build (Join-Path $PSScriptRoot 'ClockTests.csproj') -c Release --artifacts-path $artifacts
if ($LASTEXITCODE) { throw 'Build failed' }
$runner = Join-Path $artifacts 'bin/ClockTests/release_win-x64/ClockTests.dll'
& $dotnet $runner --perf verify
if ($LASTEXITCODE) { throw 'Compact render differs from full render' }
$failures = @()
$summary = foreach ($mode in $Scenarios) {
    if ($mode -notmatch '^[a-z0-9]+$') { throw 'Invalid scenario name' }
    $file = Join-Path $output "$mode.csv"
    Write-Host "Measuring $mode"
    $flags = @()
    if ($Natural) { $flags += '--natural' }
    & $dotnet $runner --perf $mode $Rounds 2500 @flags | Set-Content -Encoding utf8 $file
    if ($LASTEXITCODE) { throw "Probe failed for $mode" }
    $samples = Import-Csv $file
    if ($Natural -and $samples.phase -contains 'retained') { throw 'Unexpected forced collections' }
    $phase = $Natural ? 'load' : 'retained'
    $kept = @($samples | Where-Object phase -eq $phase)
    if ($mode -ne 'hidden' -and $kept.Count -ne $Rounds) { throw "Incomplete run for $mode" }
    $last = $kept.Count ? $kept[-1] : $samples[-1]
    # Compare against a settled midpoint to exclude startup and initial native font caches.
    $mid = $kept.Count ? $kept[[int][math]::Floor($kept.Count/2)-1] : $last
    $cpu = $null
    if ($IdleSeconds) {
        $idle = Join-Path $output "$mode-idle.csv"
        & $dotnet $runner --perf $mode 0 ($IdleSeconds * 1000) | Set-Content -Encoding utf8 $idle
        if ($LASTEXITCODE) { throw "Idle probe failed for $mode" }
        $a,$b = Import-Csv $idle
        $cpu = [math]::Round(100 * ([long]$b.cpuMs - $a.cpuMs) / ([long]$b.ms - $a.ms) / [Environment]::ProcessorCount, 3)
    }
    $result = [pscustomobject]@{
        Scenario = $mode
        Steps = [int]$last.count
        WorkingMB = [math]::Round($last.working / 1e6, 2)
        PeakMB = [math]::Round($last.peak / 1e6, 2)
        PrivateMB = [math]::Round($last.private / 1e6, 2)
        PrivateDeltaMB = [math]::Round(([long]$last.private - $mid.private) / 1e6, 2)
        ManagedDeltaKB = [math]::Round(([long]$last.managed - $mid.managed) / 1e3, 2)
        HandleDelta = [int]$last.handles - $mid.handles
        GdiDelta = [int]$last.gdi - $mid.gdi
        UserDelta = [int]$last.user - $mid.user
        IdleMachineCpuPct = $cpu
    }
    $limit = switch ($mode) {
        { $_ -in 'basic','basic4k','minute','thin','factory','factory4k' } { 100; break }
        'alpha4k' { 180 }
        default { 140 }
    }
    if ([long]$last.peak -ge $limit * 1e6) {
        $failures += "$mode reached the $limit MB peak working set budget"
    }
    if ($result.GdiDelta -gt 4 -or $result.UserDelta -gt 4 -or $result.HandleDelta -gt 12 -or
        (!$Natural -and $result.ManagedDeltaKB -gt 512) -or $result.PrivateDeltaMB -gt 8) {
        $failures += "$mode shows late resource growth. Inspect its CSV and repeat with more rounds."
    }
    $result
}
$summary | Export-Csv (Join-Path $output 'summary.csv') -UseCulture
$summary | Format-Table * -AutoSize | Out-String -Width 220 | Write-Host
Write-Host "CSV reports in $output"
foreach ($failure in $failures) { Write-Warning $failure }
if ($CheckBudgets -and $failures.Count) { throw 'Performance budget review needed' }
