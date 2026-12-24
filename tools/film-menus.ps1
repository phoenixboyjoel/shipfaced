# Films the menus in the built game, gone through as a person would with the keyboard, with their sound, for a person to judge.
#
#   pwsh tools/unity.ps1 build         first: the player has to hold this branch's code
#   pwsh tools/film-menus.ps1 [-Ffmpeg path\to\ffmpeg.exe] [-Width 1280] [-Height 720]
#
# One window, about a minute (Scenarios/MenuFilm.cs): the signs, the settings, the join board, hosting, the tavern and its floor
# board. Leave the window uncovered and not minimised, and the mouse off it. No Steam. The frames are deleted once the film is made.
# Out: docs/art/review/menus/menus.mp4 and menus.json (what was checked on the way).
[CmdletBinding()]
param([string]$Ffmpeg = 'ffmpeg', [int]$Width = 1280, [int]$Height = 720)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$Build = Join-Path $Root 'game\Builds\Shipfaced'
$Exe = Join-Path $Build 'Shipfaced.exe'
$Frames = Join-Path $Build 'menu-film'
$Result = Join-Path $Build 'selftest\menu-film-solo.json'
$Logs = Join-Path $Root 'game\Logs'
$Out = Join-Path $Root 'docs\art\review\menus'
$TimeoutSec = 180

if (-not (Get-Command $Ffmpeg -ErrorAction SilentlyContinue)) { Write-Host "FAIL: no ffmpeg at '$Ffmpeg'; pass -Ffmpeg"; exit 1 }
if (-not (Test-Path $Exe)) { Write-Host "FAIL: no player at $Exe, run 'build' first"; exit 1 }
New-Item -ItemType Directory -Force $Out, $Logs | Out-Null

# Only this script's own files.
function Clear-Frames {
    if (Test-Path $Frames) { Get-ChildItem $Frames -File | Where-Object { $_.Name -match '^(\d{5,}\.jpg|frames\.txt|sound\.wav)$' } | Remove-Item -Force }
}
Clear-Frames
if (Test-Path $Result) { Remove-Item $Result -Force }

$argv = @('-autotest', 'menu-film', '-menustage', '-timeout', "$TimeoutSec", '-nosteam', '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height",
    '-logFile', ('"' + (Join-Path $Logs 'menu-film.log') + '"'))
$window = Start-Process -FilePath $Exe -ArgumentList ($argv -join ' ') -PassThru
$null = $window.Handle   # keeps ExitCode readable after it ends
if (-not $window.WaitForExit(($TimeoutSec + 20) * 1000)) { Write-Host 'the window did not close in time; closing it'; Stop-Process -Id $window.Id -Force -ErrorAction SilentlyContinue }

$ok = $true
if (-not (Test-Path $Result)) { Write-Host 'missing: menu-film-solo.json'; $ok = $false }
else {
    foreach ($p in (Get-Content $Result -Raw | ConvertFrom-Json).PSObject.Properties) {
        $bad = ($p.Value -is [bool] -and -not $p.Value) -or $null -eq $p.Value -or ($p.Name -eq 'loggedErrors' -and $p.Value -ne 0)
        Write-Host ("  {0,-4} {1} = {2}" -f $(if ($bad) { 'FAIL' } else { 'ok' }), $p.Name, $p.Value)
        if ($bad) { $ok = $false }
    }
}

$list = Join-Path $Frames 'frames.txt'
$sound = Join-Path $Frames 'sound.wav'
if (-not (Test-Path $list) -or -not (Test-Path $sound)) { Write-Host "FAIL: no frames or no sound in $Frames"; exit 1 }
$film = Join-Path $Out 'menus.mp4'
& $Ffmpeg -y -v error -f concat -safe 0 -i $list -i $sound -map 0:v -map 1:a -vf "fps=30,scale=${Width}:-2" -c:v libx264 -preset slow -crf 20 `
    -pix_fmt yuv420p -c:a aac -b:a 96k -ac 2 -shortest -movflags +faststart $film
if ($LASTEXITCODE -ne 0) { Write-Host "FAIL: ffmpeg could not make $film (the frames are kept in $Frames)"; exit 1 }
Copy-Item $Result (Join-Path $Out 'menus.json') -Force -ErrorAction SilentlyContinue
Write-Host "made: $film ($([Math]::Round((Get-Item $film).Length / 1MB, 1)) MB)"
if (-not $ok) { Write-Host 'FAIL: film-menus: the film is made, but see the FAIL lines above (the frames are kept)'; exit 1 }
Clear-Frames
Write-Host 'OK: film-menus'
