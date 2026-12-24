# Packages the M1 playtest build.
#
#   pwsh tools/package-playtest.ps1 [-SkipBuild]
#
# 1. Builds the development player (tools/unity.ps1 build) unless -SkipBuild.
# 2. Copies game/Builds/Shipfaced to game/Builds/shipfaced-m1-<yyyyMMdd>, leaving out what a tester does not need:
#    selftest/ output, *_BurstDebugInformation_DoNotShip, *_BackUpThisFolder_ButDontShipItWithYourGame and logs.
# 3. Writes HOW-TO-PLAY.txt into that folder.
# 4. Zips the folder to game/Builds/shipfaced-m1-<yyyyMMdd>.zip and prints its size and contents.
#
# Everything lands under game/Builds/, which git ignores. A folder or zip with today's date is replaced.
# The build is a development build on purpose: FishNet's lag simulator only works in one.
[CmdletBinding()]
param([switch]$SkipBuild)

$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot
$Builds = Join-Path $RepoRoot 'game\Builds'
$Source = Join-Path $Builds 'Shipfaced'
$Name = 'shipfaced-m1-' + (Get-Date -Format 'yyyyMMdd')
$Dest = Join-Path $Builds $Name
$Zip = Join-Path $Builds "$Name.zip"
$MaxZipMB = 200

if (-not $SkipBuild) {
    & (Join-Path $PSScriptRoot 'unity.ps1') build
    if ($LASTEXITCODE -ne 0) { Write-Host "FAIL: build"; exit 1 }
}
if (-not (Test-Path (Join-Path $Source 'Shipfaced.exe'))) { Write-Host "FAIL: no player at $Source"; exit 1 }

# Only ever replace our own dated output under game/Builds.
foreach ($old in @($Dest, $Zip)) {
    if (Test-Path $old) {
        if (-not ([IO.Path]::GetFullPath($old)).StartsWith([IO.Path]::GetFullPath($Builds))) { throw "refusing to remove $old" }
        Remove-Item $old -Recurse -Force
    }
}

$ExcludeDirs = @('selftest', '*_BurstDebugInformation_DoNotShip', '*_BackUpThisFolder_ButDontShipItWithYourGame')
$ExcludeFiles = @('*.log')

Write-Host "copy $Source -> $Dest"
New-Item -ItemType Directory -Force $Dest | Out-Null
foreach ($item in Get-ChildItem $Source -Force) {
    $skip = $false
    if ($item.PSIsContainer) { foreach ($p in $ExcludeDirs) { if ($item.Name -like $p) { $skip = $true } } }
    else { foreach ($p in $ExcludeFiles) { if ($item.Name -like $p) { $skip = $true } } }
    if ($skip) { Write-Host "  left out: $($item.Name)"; continue }
    Copy-Item $item.FullName -Destination $Dest -Recurse -Force
}
# Logs can sit deeper than the top level.
Get-ChildItem $Dest -Recurse -File -Filter '*.log' | ForEach-Object { Write-Host "  left out: $($_.FullName.Substring($Dest.Length + 1))"; Remove-Item $_.FullName -Force }

$HowTo = @'
TODO(joel): placeholder text written by an agent, not final. Check every line before you send this.

SHIPFACED - M1 playtest build
=============================

This is an early test build. It is grey boxes and placeholder text.

1. UNZIP IT FIRST
   Right-click the zip, choose "Extract All...", and open the extracted folder.
   Do not run the game from inside the zip.

2. START THE GAME
   Double-click Shipfaced.exe.
   Windows may show "Windows protected your PC" (unknown publisher). The build is not signed.
   Click "More info", then "Run anyway".
   A small "Development Build" mark in a corner of the screen is expected. Leave it.

3. PLAY TOGETHER OVER STEAM (friends in different places)
   Steam must be running and signed in before you start the game.
   While the game is open and Steam is running, Steam will probably show you as playing
   "Spacewar", even in a home network game. This test build borrows Valve's test app, so that
   is expected (nobody has checked it yet).
   - Everyone needs this same zip. A different build is turned away and told so.
   - The host clicks "Host". The dock shows a boat code, five letters and numbers.
     C copies it. Send it to your friends.
   - Friends click "Join", type the code and press Enter.
   - Talking: just speak. Tab opens the settings, with the microphone, "Hear myself" and
     how loud each player is. M turns your mic off. Headphones stop echoes.

4. PLAY TOGETHER ON ONE NETWORK (same house, same router)
   - Close Steam first, or start the game with -lan. The host clicks "LAN", then "Host". The first time, Windows Firewall may ask whether Shipfaced can use
     the network. Allow it on private networks, or nobody can join.
   - The host's dock screen shows "Friends join at:" and an address.
   - Friends click "LAN", type that address under "Host's address:" and click "Join".

5. GOOD TO KNOW
   - A crew that is already out at sea takes you aboard at its next port. Leave the game open.
   - Up to six players in one crew.
   - There is no host migration: if the host quits, everyone goes back to the menu.
   - Everything else you need is on screen.
'@
Set-Content -Path (Join-Path $Dest 'HOW-TO-PLAY.txt') -Value $HowTo -Encoding utf8
Copy-Item (Join-Path $RepoRoot 'game\Assets\ThirdParty\NOTICES.txt') -Destination (Join-Path $Dest 'THIRD-PARTY-NOTICES.txt')

Write-Host "zip $Zip"
Compress-Archive -Path $Dest -DestinationPath $Zip -CompressionLevel Optimal

$zipMB = (Get-Item $Zip).Length / 1MB
$files = @(Get-ChildItem $Dest -Recurse -File)
$folderMB = ($files | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("folder: {0} ({1} files, {2:N1} MB)" -f $Dest, $files.Count, $folderMB)
Write-Host "top level:"
foreach ($item in Get-ChildItem $Dest -Force) {
    if ($item.PSIsContainer) {
        $sub = @(Get-ChildItem $item.FullName -Recurse -File)
        Write-Host ("  {0}/  ({1} files, {2:N1} MB)" -f $item.Name, $sub.Count, (($sub | Measure-Object Length -Sum).Sum / 1MB))
    } else {
        Write-Host ("  {0}  ({1:N1} MB)" -f $item.Name, ($item.Length / 1MB))
    }
}
Write-Host ("zip: {0} ({1:N1} MB)" -f $Zip, $zipMB)
if ($zipMB -ge $MaxZipMB) { Write-Host "FAIL: zip is $([int]$zipMB) MB, limit $MaxZipMB MB"; exit 1 }
Write-Host "OK: package $Name"
exit 0
