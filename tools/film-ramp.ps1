# Films one whole first voyage in the built game, with its sound, for a person to judge.
#
#   pwsh tools/unity.ps1 build         first: the player has to hold this branch's code
#   pwsh tools/film-ramp.ps1 [-Ffmpeg path\to\ffmpeg.exe] [-Crew 3] [-Seed n] [-Ship n] [-Into hold]
#
# One window (1280x720) is filmed from its player's eyes; -Crew smaller, silent windows join it as crewmates (0 to 5). Every
# player is played by the computer as a person would (Scenarios/DeckHand.cs). Leave the filmed window uncovered and not minimised.
# Takes about five minutes and 1 GB of disk while it runs; the frames are deleted once the film is made.
# -Ship: the boat (Boats.All: 0 the dinghy, 1 the sloop, 2 the brig with its hold, which is what a session starts on).
# -Take 3 or 4: the two clips Joel liked best, made again in the game: their troubles at their seconds (Sim/Take.cs), 75.5 s each,
# saved as take-3.mp4 or take-4.mp4. Always on the brig.
# Out: docs/art/review/<Into>/voyage-one.mp4 (under about 30 MB) and voyage-one.json (what happened in it).
[CmdletBinding()]
param([string]$Ffmpeg = 'ffmpeg', [ValidateRange(0, 5)][int]$Crew = 3, [int]$Seed = -1, [ValidateRange(-1, 2)][int]$Ship = -1, [ValidateSet(0, 3, 4)][int]$Take = 0,
    [ValidatePattern('^[a-z-]+$')][string]$Into = 'hold')

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$Build = Join-Path $Root 'game\Builds\Shipfaced'
$Exe = Join-Path $Build 'Shipfaced.exe'
$Frames = Join-Path $Build 'ramp-film'
$Results = Join-Path $Build 'selftest'
$Logs = Join-Path $Root 'game\Logs'
$Out = Join-Path $Root "docs\art\review\$Into"
$TimeoutSec = 420

if (-not (Get-Command $Ffmpeg -ErrorAction SilentlyContinue)) { Write-Host "FAIL: no ffmpeg at '$Ffmpeg'; pass -Ffmpeg"; exit 1 }
if (-not (Test-Path $Exe)) { Write-Host "FAIL: no player at $Exe, run 'build' first"; exit 1 }
New-Item -ItemType Directory -Force $Out, $Logs | Out-Null

# Only this script's own files.
function Clear-Frames {
    if (Test-Path $Frames) { Get-ChildItem $Frames -File | Where-Object { $_.Name -match '^(\d{5,}\.jpg|frames\.txt|sound\.wav)$' } | Remove-Item -Force }
}
Clear-Frames
if (Test-Path $Results) { Get-ChildItem $Results -File | Where-Object { $_.Name -match '^ramp-(film|crew-\d)-\w+\.json$' } | Remove-Item -Force }

function Start-Window([string]$scenario, [string[]]$role, [int]$width, [int]$height, [string[]]$more) {
    $argv = $role + @('-autotest', $scenario, '-timeout', "$TimeoutSec", '-keg', '-rig', '-nosteam', '-screen-fullscreen', '0',
        '-screen-width', "$width", '-screen-height', "$height", '-logFile', ('"' + (Join-Path $Logs "$scenario.log") + '"')) + $more
    $p = Start-Process -FilePath $Exe -ArgumentList ($argv -join ' ') -PassThru
    $null = $p.Handle   # keeps ExitCode readable after it ends
    Write-Host "started $scenario"
    return $p
}

$takes = @(if ($Take -gt 0) { '-take', "$Take" })
$pinned = @(if ($Seed -ge 0) { '-seed', "$Seed" }) + @(if ($Ship -ge 0) { '-ship', "$Ship" })
$windows = @(Start-Window 'ramp-film' @('-host') 1280 720 (@('-crew', "$Crew") + $pinned + $takes))
Start-Sleep -Seconds 6
for ($i = 1; $i -le $Crew; $i++) {
    $windows += Start-Window "ramp-crew-$i" @('-join', '127.0.0.1') 480 270 $takes
    Start-Sleep -Seconds 2
}
$deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSec + 20)
foreach ($w in $windows) {
    $left = [int][Math]::Max(0, ($deadline - [DateTime]::UtcNow).TotalMilliseconds)
    if (-not $w.WaitForExit($left)) { Write-Host 'a window did not close in time; closing it'; Stop-Process -Id $w.Id -Force -ErrorAction SilentlyContinue }
}

$ok = $true
foreach ($name in @('ramp-film-host') + @(1..5 | Where-Object { $_ -le $Crew } | ForEach-Object { "ramp-crew-$_-joiner" })) {
    $file = Join-Path $Results "$name.json"
    if (-not (Test-Path $file)) { Write-Host "missing: $name.json"; $ok = $false; continue }
    Write-Host "${name}:"
    foreach ($p in (Get-Content $file -Raw | ConvertFrom-Json).PSObject.Properties) {
        $bad = ($p.Value -is [bool] -and -not $p.Value) -or $null -eq $p.Value -or ($p.Name -eq 'loggedErrors' -and $p.Value -ne 0)
        Write-Host ("  {0,-4} {1} = {2}" -f $(if ($bad) { 'FAIL' } else { 'ok' }), $p.Name, $p.Value)
        if ($bad) { $ok = $false }
    }
}

$list = Join-Path $Frames 'frames.txt'
$sound = Join-Path $Frames 'sound.wav'
if (-not (Test-Path $list) -or -not (Test-Path $sound)) { Write-Host "FAIL: no frames or no sound in $Frames"; exit 1 }
$name = if ($Take -gt 0) { "take-$Take" } else { 'voyage-one' }
$film = Join-Path $Out "$name.mp4"
$rate = if ($Take -gt 0) { 2200 } else { 1100 }   # kbit/s: a take is short, and its fast turns went to blocks at half of this
& $Ffmpeg -y -v error -f concat -safe 0 -i $list -i $sound -map 0:v -map 1:a -vf 'fps=30,scale=1280:-2' -c:v libx264 -preset slow -crf 24 `
    -maxrate "${rate}k" -bufsize "$(2 * $rate)k" -pix_fmt yuv420p -c:a aac -b:a 160k -ac 2 -shortest -movflags +faststart $film
if ($LASTEXITCODE -ne 0) { Write-Host "FAIL: ffmpeg could not make $film (the frames are kept in $Frames)"; exit 1 }
Copy-Item (Join-Path $Results 'ramp-film-host.json') (Join-Path $Out "$name.json") -Force -ErrorAction SilentlyContinue
Write-Host "made: $film ($([Math]::Round((Get-Item $film).Length / 1MB, 1)) MB)"
if (-not $ok) { Write-Host "FAIL: film-ramp: the film is made, but see the FAIL lines above (the frames are kept)"; exit 1 }
Clear-Frames
Write-Host 'OK: film-ramp'
