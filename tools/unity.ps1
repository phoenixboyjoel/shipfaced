# Batch wrapper for the Shipfaced Unity project in game/.
#
#   pwsh tools/unity.ps1 setup                      run BuildTools.Setup (settings, URP, scene, materials)
#   pwsh tools/unity.ps1 test [-Filter name]        EditMode tests, results in game/Logs/editmode.xml
#   pwsh tools/unity.ps1 build                      development player to game/Builds/Shipfaced/Shipfaced.exe
#   pwsh tools/unity.ps1 selftest <scenario>        one window: Shipfaced.exe -autotest <scenario>
#       [-ExtraArgs '...']  extra arguments for that window, e.g. -ExtraArgs '-nosteam'
#   pwsh tools/unity.ps1 pair <scenario> [-LagMs n] host window plus a joining window on 127.0.0.1
#       [-HostArgs '...']   extra arguments for the host window only, e.g. -HostArgs '-maxplayers 1'
#   selftest and pair also take [-TimeoutSec n]: the scenario's own time limit (AutoTest -timeout n, default 80 s);
#       the players are then killed n + 10 s (pair) or n + 40 s (selftest) after they start, instead of 90 s / 120 s.
#   pwsh tools/unity.ps1 all [-BuildDir path]       every registered scenario once, each with the mode, lag, timeout and
#       arguments it needs (the table below), one PASS or FAIL line each and a count. Takes about 15 minutes.
#       [-TimeoutSec n] given to all replaces every run's own timeout.
#   selftest, pair and all take [-Greybox]: every player starts with -greybox, which draws the primitives with the M1
#       sea, sky and light instead of the Blender models and the art look. Run 'all' both ways after changing anything
#       that draws.
#   selftest, pair and all take [-BuildDir path]: the player folder to run (default game/Builds/Shipfaced), e.g. a
#       packaged playtest copy. Results are read from <BuildDir>/selftest/.
#
# The player builds the scene each scenario declares when it registers, so no scene is passed here.
#
# selftest and pair read every game/Builds/Shipfaced/selftest/*.json the run wrote and fail unless
# each value is true or a number, and loggedErrors is 0. Exit code 0 means pass, 1 means fail.
#
# When a selftest or pair run fails, its player logs (game/Logs/player-solo.log, or player-host.log and player-joiner.log)
# and everything in <BuildDir>/selftest/ are copied to game/Builds/failed-rows/<scenario>-<art|greybox>-<UTC time>/, and
# one line 'kept: <folder>' is printed. The art or greybox part follows this run's -Greybox switch, so a row whose own
# arguments carry -greybox while the switch is off is named art. Two failures in the same second get a -2, -3 suffix.
# A passing run keeps nothing. The copy never changes the verdict or the exit code, and nothing is ever deleted there.
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)]
    [ValidateSet('setup', 'test', 'build', 'selftest', 'pair', 'all')]
    [string]$Command,
    [Parameter(Position = 1)]
    [string]$Scenario,
    [int]$LagMs = 0,
    [string]$Filter,
    [string]$HostArgs,
    [string]$ExtraArgs,
    [int]$TimeoutSec = 0,
    [string]$BuildDir,
    [string]$Only,       # all only: comma-separated scenario names to run instead of every one
    [switch]$Greybox     # selftest, pair, all: start every player with -greybox (primitives, M1 sea, sky and light; no models)
)

$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot
$Project = Join-Path $RepoRoot 'game'
$LogDir = Join-Path $Project 'Logs'
$UnityExe = if ($env:SHIPFACED_UNITY) { $env:SHIPFACED_UNITY } else { 'C:\Program Files\Unity\Hub\Editor\6000.3.21f1\Editor\Unity.exe' }
$BuildDir = if ($BuildDir) { [IO.Path]::GetFullPath($BuildDir) } else { Join-Path $Project 'Builds\Shipfaced' }
$PlayerExe = Join-Path $BuildDir 'Shipfaced.exe'
$SelftestDir = Join-Path $BuildDir 'selftest'
$FailedRowsDir = Join-Path $Project 'Builds\failed-rows'

# Every registered scenario, as each was last run in the M1 task reports. Keep this in step with AutoTest.Register calls.
$AllScenarios = @(
    @{ N = 'boot'; M = 'selftest' }
    @{ N = 'dinghy-look'; M = 'selftest' }
    @{ N = 'slosh'; M = 'selftest' }
    @{ N = 'input-idle'; M = 'selftest' }
    @{ N = 'shove'; M = 'selftest' }
    @{ N = 'menu-look'; M = 'selftest'; A = @{ TimeoutSec = 100 } }
    @{ N = 'steam-init'; M = 'selftest' }
    @{ N = 'steam-init'; M = 'selftest'; A = @{ ExtraArgs = '-nosteam' }; L = 'steam-init -nosteam' }
    @{ N = 'join-look'; M = 'selftest' }
    @{ N = 'voice-pair'; M = 'pair' }
    @{ N = 'voice-pair'; M = 'pair'; A = @{ LagMs = 100 }; L = 'voice-pair 100 ms' }
    @{ N = 'sea-agrees'; M = 'pair' }
    @{ N = 'net-carry'; M = 'pair'; A = @{ LagMs = 100 } }
    @{ N = 'net-contend'; M = 'pair' }
    @{ N = 'net-host-quits'; M = 'pair' }
    @{ N = 'net-full'; M = 'pair'; A = @{ HostArgs = '-maxplayers 1' } }
    @{ N = 'net-bad-input'; M = 'pair' }
    @{ N = 'overboard'; M = 'pair'; A = @{ LagMs = 100 } }
    @{ N = 'knock-back'; M = 'pair'; A = @{ LagMs = 100 } }
    @{ N = 'fixes'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 120 } }
    @{ N = 'fix-abandon'; M = 'pair' }
    @{ N = 'fix-bad-input'; M = 'pair' }
    @{ N = 'carry-fling'; M = 'pair' }
    @{ N = 'bail'; M = 'pair'; A = @{ LagMs = 100 } }
    @{ N = 'bail-bad-input'; M = 'pair' }
    @{ N = 'bail-reset'; M = 'pair'; A = @{ LagMs = 100 } }
    @{ N = 'nibbler'; M = 'pair'; A = @{ TimeoutSec = 150 } }
    @{ N = 'nibbler-loop'; M = 'pair'; A = @{ LagMs = 100 } }
    @{ N = 'nibbler-two'; M = 'pair' }
    @{ N = 'nibbler-opening'; M = 'pair'; A = @{ TimeoutSec = 200 } }
    @{ N = 'nibbler-struggle'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }
    @{ N = 'punch'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }
    @{ N = 'arm'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 300 } }
    @{ N = 'arm-plan'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }
    @{ N = 'arm-voyage'; M = 'selftest'; A = @{ TimeoutSec = 480 } }
    @{ N = 'health'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }
    @{ N = 'out-cold'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }
    @{ N = 'revive'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }
    @{ N = 'barrels'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }
    @{ N = 'wobble'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }
    @{ N = 'lunge'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 300 } }
    @{ N = 'bites'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 420 } }
    @{ N = 'salvage-drift'; M = 'pair'; A = @{ TimeoutSec = 200 } }
    @{ N = 'salvage-hands'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 150 } }
    @{ N = 'salvage-gadget'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }
    @{ N = 'salvage-harpoon'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 200 } }
    @{ N = 'salvage-pay'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 240 } }
    @{ N = 'full-run'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 300 } }
    @{ N = 'session-end-clean'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 130 } }
    @{ N = 'steam-untouched'; M = 'pair' }
    @{ N = 'nibbler-loop'; M = 'pair'; A = @{ LagMs = 100; HostArgs = '-greybox' }; L = 'nibbler-loop host -greybox' }
    @{ N = 'art-slice'; M = 'selftest' }
    @{ N = 'art-slice'; M = 'selftest'; A = @{ ExtraArgs = '-greybox' }; L = 'art-slice -greybox' }
    @{ N = 'art-salvage'; M = 'selftest'; A = @{ TimeoutSec = 150 } }
    @{ N = 'art-salvage'; M = 'selftest'; A = @{ TimeoutSec = 150; ExtraArgs = '-greybox' }; L = 'art-salvage -greybox' }
    @{ N = 'arm-look'; M = 'selftest'; A = @{ TimeoutSec = 150 } }
    @{ N = 'looks'; M = 'pair' }
    @{ N = 'tavern-room'; M = 'selftest'; A = @{ TimeoutSec = 150 } }
    @{ N = 'tavern-signon'; M = 'pair'; A = @{ LagMs = 100; TimeoutSec = 150 } }
    @{ N = 'controller-gaps'; M = 'selftest'; A = @{ TimeoutSec = 150 } }
    @{ N = 'shop'; M = 'selftest'; A = @{ TimeoutSec = 200 } }
    @{ N = 'places'; M = 'selftest'; A = @{ TimeoutSec = 240 } }
    @{ N = 'sloop'; M = 'selftest'; A = @{ TimeoutSec = 200 } }
)

$EditorTimeoutMs = 15 * 60 * 1000
$SelftestTimeoutMs = if ($TimeoutSec -gt 0) { [Math]::Max(120, $TimeoutSec + 40) * 1000 } else { 120 * 1000 }
$PairTimeoutMs = if ($TimeoutSec -gt 0) { [Math]::Max(90, $TimeoutSec + 10) * 1000 } else { 90 * 1000 }

New-Item -ItemType Directory -Force $LogDir | Out-Null

function Quote([string]$s) { if ($s -match '[\s|"]') { '"' + $s.Replace('"', '\"') + '"' } else { $s } }

# Start-Process -Wait hangs on Unity (child processes linger), so wait on the main process with a timeout.
function Start-Tracked([string]$exe, [string[]]$argv) {
    $p = Start-Process -FilePath $exe -ArgumentList (($argv | ForEach-Object { Quote $_ }) -join ' ') -PassThru
    $null = $p.Handle # caches the handle so ExitCode is readable after exit
    return $p
}

function Wait-Tracked($p, [int]$timeoutMs, [string]$label) {
    if (-not $p.WaitForExit($timeoutMs)) {
        Write-Host "$label did not exit within $([int]($timeoutMs / 1000)) s, killing it"
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
        $null = $p.WaitForExit(10000)
        return $false
    }
    return $true
}

function Invoke-Editor([string]$name, [string[]]$extra) {
    $log = Join-Path $LogDir "$name.log"
    Remove-Item $log -ErrorAction SilentlyContinue
    $argv = @('-batchmode', '-nographics', '-projectPath', $Project, '-logFile', $log) + $extra
    Write-Host "unity $name ... (log: $log)"
    $p = Start-Tracked $UnityExe $argv
    $exited = Wait-Tracked $p $EditorTimeoutMs "Unity ($name)"
    $text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
    $compileErrors = @(($text -split "`r?`n") | Where-Object { $_ -match 'error CS\d+' } | Select-Object -Unique)
    [pscustomobject]@{ Exited = $exited; ExitCode = $p.ExitCode; Log = $text; LogPath = $log; CompileErrors = $compileErrors }
}

function Show-CompileErrors($r) {
    if ($r.CompileErrors.Count -gt 0) {
        Write-Host "compile errors:"
        $r.CompileErrors | ForEach-Object { Write-Host "  $_" }
        return $true
    }
    return $false
}

function Invoke-EditorMethod([string]$name, [string]$method, [string]$marker) {
    $r = Invoke-Editor $name @('-quit', '-executeMethod', $method)
    $hadErrors = Show-CompileErrors $r
    # Unity can exit 0 when the -executeMethod class never compiled, so trust only our own marker.
    if ($hadErrors -or -not $r.Exited -or $r.Log -notmatch [regex]::Escape($marker)) {
        $r.Log -split "`r?`n" | Where-Object { $_ -match 'Exception|SHIPFACED_' } | Select-Object -First 20 | ForEach-Object { Write-Host "  $_" }
        Write-Host "FAIL: $name (exit $($r.ExitCode), marker '$marker' missing or errors above; see $($r.LogPath))"
        exit 1
    }
    Write-Host "OK: $name"
}

function Invoke-Tests {
    $xml = Join-Path $LogDir 'editmode.xml'
    Remove-Item $xml -ErrorAction SilentlyContinue
    $extra = @('-runTests', '-testPlatform', 'EditMode', '-testResults', $xml)
    if ($Filter) { $extra += @('-testFilter', $Filter) }
    $r = Invoke-Editor 'test' $extra
    $hadErrors = Show-CompileErrors $r
    if ($hadErrors -or -not (Test-Path $xml)) {
        Write-Host "FAIL: tests did not run (exit $($r.ExitCode); see $($r.LogPath))"
        exit 1
    }
    $run = ([xml](Get-Content $xml -Raw)).'test-run'
    $failedCases = $run.SelectNodes("//test-case[@result='Failed']")
    foreach ($c in $failedCases) {
        Write-Host "  failed: $($c.fullname)"
        if ($c.failure.message) { Write-Host "    $($c.failure.message.InnerText.Trim())" }
    }
    Write-Host "passed=$($run.passed) failed=$($run.failed) total=$($run.total)"
    if ([int]$run.total -eq 0) { Write-Host "FAIL: no tests matched"; exit 1 }
    if ([int]$run.failed -gt 0 -or $run.result -notlike 'Passed*') { Write-Host "FAIL: tests"; exit 1 }
    Write-Host "OK: tests"
}

function Reset-Selftest {
    if (-not (Test-Path $PlayerExe)) { Write-Host "FAIL: no player at $PlayerExe, run 'build' first"; exit 1 }
    if (-not $Scenario) { Write-Host "FAIL: $Command needs a scenario name"; exit 1 }
    Remove-Item (Join-Path $SelftestDir '*') -Force -ErrorAction SilentlyContinue
}

function Start-Player([string]$role, [string[]]$roleArgs) {
    $log = Join-Path $LogDir "player-$role.log"
    Remove-Item $log -ErrorAction SilentlyContinue
    $argv = $roleArgs + @('-autotest', $Scenario, '-screen-fullscreen', '0', '-screen-width', '1600', '-screen-height', '900', '-logFile', $log)
    if ($LagMs -gt 0) { $argv += @('-latency', "$LagMs") }
    if ($TimeoutSec -gt 0) { $argv += @('-timeout', "$TimeoutSec") }
    if ($Greybox -and $argv -notcontains '-greybox') { $argv += '-greybox' }
    Write-Host "player $role ... (log: $log)"
    Start-Tracked $PlayerExe $argv
}

# Pass rule: every value true or a number, loggedErrors present and 0, and every expected role reported.
function Test-SelftestResults([string[]]$expectedFiles) {
    $ok = $true
    foreach ($f in $expectedFiles) {
        if (-not (Test-Path (Join-Path $SelftestDir $f))) { Write-Host "  missing: $f"; $ok = $false }
    }
    foreach ($file in Get-ChildItem $SelftestDir -Filter '*.json' -ErrorAction SilentlyContinue) {
        Write-Host "$($file.Name):"
        try { $data = Get-Content $file.FullName -Raw | ConvertFrom-Json }
        catch { Write-Host "  unreadable json: $_"; $ok = $false; continue }
        $sawErrors = $false
        foreach ($prop in $data.PSObject.Properties) {
            $v = $prop.Value
            $good = ($v -is [bool] -and $v) -or ($v -is [long] -or $v -is [int] -or $v -is [double] -or $v -is [decimal])
            if ($prop.Name -eq 'loggedErrors') { $sawErrors = $true; $good = $good -and ($v -eq 0) }
            Write-Host ("  {0,-4} {1} = {2}" -f ($(if ($good) { 'ok' } else { 'FAIL' })), $prop.Name, ($v | ConvertTo-Json -Compress))
            if (-not $good) { $ok = $false }
        }
        if (-not $sawErrors) { Write-Host "  FAIL loggedErrors missing"; $ok = $false }
    }
    Get-ChildItem $SelftestDir -Filter '*.png' -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "screenshot: $($_.FullName)" }
    return $ok
}

# A failing selftest or pair run keeps its player logs and everything in the selftest folder, because the next run
# empties that folder and deletes the logs. The copy never changes the verdict: a copy that fails prints a line and the
# run still fails as it would have. Nothing here deletes anything.
function Save-FailedRow([string[]]$roles) {
    try {
        $look = if ($Greybox) { 'greybox' } else { 'art' }
        $stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss', [Globalization.CultureInfo]::InvariantCulture)
        $base = Join-Path $FailedRowsDir "$Scenario-$look-$stamp"
        $dest = $base
        $n = 2
        while (Test-Path $dest) { $dest = "$base-$n"; $n++ }
        New-Item -ItemType Directory -Force $dest | Out-Null
        foreach ($role in $roles) {
            $log = Join-Path $LogDir "player-$role.log"
            if (Test-Path $log) { Copy-Item $log $dest }
        }
        if (Test-Path $SelftestDir) {
            Get-ChildItem $SelftestDir -Force | Copy-Item -Destination $dest -Recurse -Force
        }
        Write-Host "kept: $dest"
    } catch {
        Write-Host "could not keep the failing run's files: $(($_.Exception.Message -replace '\s+', ' ').Trim())"
    }
}

switch ($Command) {
    'setup' { Invoke-EditorMethod 'setup' 'Shipfaced.EditorTools.BuildTools.Setup' 'SHIPFACED_SETUP_DONE' }
    'build' { Invoke-EditorMethod 'build' 'Shipfaced.EditorTools.BuildTools.Build' 'SHIPFACED_BUILD_RESULT Succeeded' }
    'test' { Invoke-Tests }
    'selftest' {
        Reset-Selftest
        $soloExtra = if ($ExtraArgs) { @($ExtraArgs -split '\s+' | Where-Object { $_ }) } else { @() }
        $p = Start-Player 'solo' $soloExtra
        $exited = Wait-Tracked $p $SelftestTimeoutMs 'player (solo)'
        Write-Host "player solo exited=$exited code=$($p.ExitCode)"
        $ok = (Test-SelftestResults @("$Scenario-solo.json")) -and $exited
        if (-not $ok) { Save-FailedRow @('solo'); Write-Host "FAIL: selftest $Scenario"; exit 1 }
        Write-Host "OK: selftest $Scenario"
    }
    'pair' {
        Reset-Selftest
        $deadline = [DateTime]::UtcNow.AddMilliseconds($PairTimeoutMs)
        $hostExtra = if ($HostArgs) { @($HostArgs -split '\s+' | Where-Object { $_ }) } else { @() }
        $host_ = Start-Player 'host' (@('-host') + $hostExtra)
        Start-Sleep -Seconds 4
        $joiner = Start-Player 'joiner' @('-join', '127.0.0.1')
        $exited = $true
        foreach ($pr in @(@{ P = $host_; N = 'host' }, @{ P = $joiner; N = 'joiner' })) {
            $left = [int][Math]::Max(0, ($deadline - [DateTime]::UtcNow).TotalMilliseconds)
            if (-not (Wait-Tracked $pr.P $left "player ($($pr.N))")) { $exited = $false }
            Write-Host "player $($pr.N) code=$($pr.P.ExitCode)"
        }
        $ok = (Test-SelftestResults @("$Scenario-host.json", "$Scenario-joiner.json")) -and $exited
        if (-not $ok) { Save-FailedRow @('host', 'joiner'); Write-Host "FAIL: pair $Scenario"; exit 1 }
        Write-Host "OK: pair $Scenario"
    }
    'all' {
        if (-not (Test-Path $PlayerExe)) { Write-Host "FAIL: no player at $PlayerExe, run 'build' first"; exit 1 }
        $runs = $AllScenarios
        if ($Only) {
            $wanted = @($Only -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
            $unknown = @($wanted | Where-Object { $_ -notin $AllScenarios.N })
            if ($unknown.Count -gt 0) { Write-Host "FAIL: -Only names unknown scenario(s): $($unknown -join ', ')"; exit 1 }
            $runs = @($AllScenarios | Where-Object { $_.N -in $wanted })
        }
        $results = @()
        foreach ($s in $runs) {
            $label = if ($s.L) { $s.L } else { $s.N }
            $opts = if ($s.A) { $s.A.Clone() } else { @{} }
            if ($TimeoutSec -gt 0) { $opts.TimeoutSec = $TimeoutSec }
            $started = [DateTime]::UtcNow
            $why = ''
            # Each scenario runs as its own invocation of this script, so it keeps the exact selftest/pair verdict.
            # A throw inside it (e.g. the player fails to launch) is that scenario's FAIL, and the run carries on.
            try {
                & $PSCommandPath -Command $s.M -Scenario $s.N -BuildDir $BuildDir -Greybox:$Greybox @opts
                $pass = ($LASTEXITCODE -eq 0)
            } catch {
                $pass = $false
                $why = ' threw: ' + ($_.Exception.Message -replace '\s+', ' ').Trim()
            }
            $secs = [int]([DateTime]::UtcNow - $started).TotalSeconds
            $line = "{0} {1} {2} ({3} s){4}" -f $(if ($pass) { 'PASS' } else { 'FAIL' }), $s.M, $label, $secs, $why
            Write-Host "ALL: $line"
            $results += [pscustomobject]@{ Pass = $pass; Line = $line }
        }
        Write-Host ""
        Write-Host "Scenarios against $BuildDir"
        $results | ForEach-Object { Write-Host "  $($_.Line)" }
        $passed = @($results | Where-Object Pass).Count
        Write-Host "ALL DONE: passed=$passed failed=$($results.Count - $passed) total=$($results.Count)"
        if ($passed -ne $results.Count) { exit 1 }
    }
}
exit 0
