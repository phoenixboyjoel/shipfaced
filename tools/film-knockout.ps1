# Films the same knockout three times in the built game and makes four clips for a person to judge.
#
#   pwsh tools/unity.ps1 build            first: the player has to hold this branch's code
#   pwsh tools/film-knockout.ps1 [-Ffmpeg path\to\ffmpeg.exe]
#
# before: the model turned onto its back at once (-oldknockout). after: the clips the sailor's file already holds.
# after-turned: the same, but the sailor has their back to the arm (-lookaway), so the throw spins them round.
# All are `unity.ps1 pair knockout-film` (Scenarios/VitalsScenarios.Film.cs), filmed from the host's eyes, without sound.
# Out: docs/art/review/knockout/before.mp4, after.mp4, after-turned.mp4 and side-by-side.mp4 (before on the left, both from 3 s before the slam lands).
[CmdletBinding()]
param([string]$Ffmpeg = 'ffmpeg')

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$Frames = Join-Path $Root 'game\Builds\Shipfaced\knockout'
$Out = Join-Path $Root 'docs\art\review\knockout'

if (-not (Get-Command $Ffmpeg -ErrorAction SilentlyContinue)) { Write-Host "FAIL: no ffmpeg at '$Ffmpeg'; pass -Ffmpeg"; exit 1 }
New-Item -ItemType Directory -Force $Out | Out-Null

function Invoke-Ffmpeg([string[]]$argv, [string]$file) {
    & $Ffmpeg -y -v error @argv -an -c:v libx264 -crf 22 -pix_fmt yuv420p -movflags +faststart $file
    if ($LASTEXITCODE -ne 0) { Write-Host "FAIL: ffmpeg could not make $file"; exit 1 }
    Write-Host "made: $file"
}

$cut = @{}
foreach ($take in @(@{ N = 'before'; A = '-rig -oldknockout' }, @{ N = 'after'; A = '-rig' }, @{ N = 'after-turned'; A = '-rig -lookaway' })) {
    $dir = Join-Path $Frames $take.N
    # Only this script's own frames from an earlier run.
    if (Test-Path $dir) { Get-ChildItem $dir -File | Where-Object { $_.Name -match '^(\d{4,}\.jpg|frames\.txt|cold\.txt)$' } | Remove-Item -Force }
    & (Join-Path $PSScriptRoot 'unity.ps1') -Command pair -Scenario knockout-film -HostArgs $take.A -TimeoutSec 120
    if ($LASTEXITCODE -ne 0) { Write-Host "FAIL: the '$($take.N)' take; see the lines above"; exit 1 }
    $list = Join-Path $dir 'frames.txt'
    if (-not (Test-Path $list)) { Write-Host "FAIL: no frames in $dir"; exit 1 }
    Invoke-Ffmpeg @('-r', '30', '-f', 'concat', '-safe', '0', '-i', $list, '-vf', 'scale=1280:-2') (Join-Path $Out "$($take.N).mp4")
    $cold = [double]::Parse((Get-Content (Join-Path $dir 'cold.txt') -Raw).Trim(), [Globalization.CultureInfo]::InvariantCulture)
    $cut[$take.N] = [Math]::Max(0, $cold - 3).ToString('0.000', [Globalization.CultureInfo]::InvariantCulture)
}
Invoke-Ffmpeg @('-ss', $cut['before'], '-i', (Join-Path $Out 'before.mp4'), '-ss', $cut['after'], '-i', (Join-Path $Out 'after.mp4'),
    '-filter_complex', '[0:v]scale=960:-2[a];[1:v]scale=960:-2[b];[a][b]hstack=inputs=2:shortest=1') (Join-Path $Out 'side-by-side.mp4')
Write-Host 'OK: film-knockout'
