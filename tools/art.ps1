# Builds Shipfaced's models with Blender, headless. Every model is a Python script under tools/blender/assets.
#
#   pwsh tools/art.ps1 build [-Only crate,bucket]   validate, export .glb, save .blend, render the review sheet
#   pwsh tools/art.ps1 validate [-Only name]        validate only, nothing written
#   pwsh tools/art.ps1 selftest                     prove each validator rule catches a model built to break it
#   pwsh tools/art.ps1 intake [-Only chest,barrel]  take in GLBs made elsewhere (tools/blender/intake/<name>.json specs,
#                                                   tools/blender/intake/README.md): same outputs as build, and the
#                                                   review sheet adds the back. A spec's source must be under -Media.
#        [-Specs DIR] [-OutDir DIR]                 for trials: specs from DIR; GLB, sheet, manifest and .blend all into
#                                                   -OutDir (the .blend under -OutDir\source), never the game, docs,
#                                                   tools/blender/models.json or the media library. An -Only name
#                                                   with no spec, or no specs at all, fails.
#   pwsh tools/art.ps1 measure -Only <name> -Specs DIR -OutDir DIR
#                                                   a raw GLB's numbers before any spec number is written: triangles,
#                                                   extent, open edges, loose parts, image; its size turned by the
#                                                   spec's front_yaw_deg and scaled to size[2]; slices every 0.05 m up
#                                                   and across; a four-sides sheet <OutDir>\review\<name>_measure.png.
#                                                   Both folders required; nothing goes to the repo or the library.
#   pwsh tools/art.ps1 rig                          the rigged sailor (tools/blender/rig_sailor.py): the Tripo sailor skinned
#                                                   to a skeleton, with clips from the Quaternius animation library in
#                                                   the media library baked on. Writes Resources/Models/sailor_b_rig.glb
#                                                   and docs/art/review/sailor_b_rig.png.
#   pwsh tools/art.ps1 register                     write or update each model's sidecar in the media library
#                                                   (run after build; then run 'pfs asset index' to rebuild the index)
#   pwsh tools/art.ps1 approve -Only crate,bucket [-Note '...']
#                                                   record that Joel reviewed and approved these models as they are now,
#                                                   then register. Only Joel approves: an agent runs this only for
#                                                   models he has named as approved.
#
# Outputs of build:
#   game/Assets/Shipfaced/Resources/Models/<name>.glb   what the game loads
#   game/Assets/Shipfaced/Art/sf_palette.png            the one palette texture
#   docs/art/review/<name>.png                          the sheet a person judges the model from
#   <Media>/source/<kind>/shipfaced_<name>/*.blend      to open in Blender; never read by the game or the build
#   tools/blender/models.json                           what was built (triangles, size, parts), for the sidecars
# Run in the foreground, one at a time. Passes only if the last line says failed=0.
param(
    [Parameter(Position = 0)][ValidateSet('build', 'validate', 'selftest', 'intake', 'measure', 'rig', 'register', 'approve')][string]$Verb = 'build',
    [string[]]$Only = @(),
    [string]$Note = '',          # approve: what Joel said about them, in his words
    [string]$Specs = '',         # intake: folder of <name>.json specs (default tools/blender/intake); measure: required
    [string]$OutDir = '',        # intake: write GLB, sheet, manifest and .blend here, not the repo or library (trials); measure: required
    [string]$Blender = 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe',
    # .blend files never live on C: (studio rule): they go into the media library's source tree, beside their sidecars.
    [string]$Media = 'Q:\PFS-Media'
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if ($Verb -eq 'register' -or $Verb -eq 'approve') {
    # Plain Python, not Blender: reads models.json and the built files, writes sidecars, checks them against the schema.
    $pyArgs = @((Join-Path $repo 'tools\blender\register_art.py'), '--repo', $repo, '--media', $Media)
    if ($Verb -eq 'approve') {
        if ($Only.Count -eq 0) { throw 'approve needs -Only <model,model>: name the models Joel approved' }
        $pyArgs += @('--approve', ($Only -join ','), '--note', $Note)
    }
    & python @pyArgs
    if ($LASTEXITCODE -ne 0) { Write-Host 'ART FAIL'; exit 1 }
    Write-Host 'ART PASS'; exit 0
}
if (-not (Test-Path $Blender)) { throw "Blender not found at $Blender (pass -Blender)" }

$script = Join-Path $repo 'tools\blender\build_art.py'
$argv = @('-b', '--factory-startup', '--python-exit-code', '1', '-P', $script, '--', $Verb)
if ($Verb -eq 'rig') {
    $argv = @('-b', '--factory-startup', '--python-exit-code', '1', '-P', (Join-Path $repo 'tools\blender\rig_sailor.py'), '--',
              '--glb', (Join-Path $repo 'game\Assets\Shipfaced\Resources\Models'),
              '--review', (Join-Path $repo 'docs\art\review'), '--library', $Media)
}
if ($Only.Count -gt 0) { $argv += @('--only', ($Only -join ',')) }
if ($Verb -eq 'build') {
    $argv += @(
        '--glb', (Join-Path $repo 'game\Assets\Shipfaced\Resources\Models'),
        '--media', (Join-Path $Media 'source'),
        '--review', (Join-Path $repo 'docs\art\review'),
        '--palette', (Join-Path $repo 'game\Assets\Shipfaced\Art\sf_palette.png')
    )
}
if ($Verb -eq 'intake') {
    # -Media is where sources must be. With -OutDir (a trial) nothing goes into the media library or the repo: the
    # .blend lands in <OutDir>\source\<folder>\, whatever -Media is.
    $argv += @('--library', $Media)
    if ($Specs) { $argv += @('--specs', $Specs) }
    if ($OutDir) {
        $argv += @('--glb', (Join-Path $OutDir 'glb'), '--review', (Join-Path $OutDir 'review'),
                   '--manifest', (Join-Path $OutDir 'models.json'), '--media', (Join-Path $OutDir 'source'))
    } else {
        $argv += @('--glb', (Join-Path $repo 'game\Assets\Shipfaced\Resources\Models'),
                   '--review', (Join-Path $repo 'docs\art\review'), '--media', (Join-Path $Media 'source'))
    }
}
if ($Verb -eq 'measure') {
    if (-not $Specs -or -not $OutDir) { throw 'measure needs -Specs <dir> and -OutDir <dir>; nothing it writes goes to the repo or the library' }
    $argv += @('--specs', $Specs, '--review', (Join-Path $OutDir 'review'))
}

$out = & $Blender @argv 2>&1 | ForEach-Object { "$_" }
$code = $LASTEXITCODE
$out | Where-Object { $_ -match '^SF_ART|Traceback|Error|^\s+File ' } | ForEach-Object { Write-Host $_ }
$result = $out | Where-Object { $_ -match '^SF_ART_RESULT' } | Select-Object -Last 1
$selftestFail = $out | Where-Object { $_ -match '^SF_ART_SELFTEST .* FAIL' }
if ($Verb -eq 'selftest') {
    if ($code -ne 0 -or $selftestFail -or -not $result) { Write-Host 'ART FAIL'; exit 1 }
    Write-Host 'ART PASS'; exit 0
}
if ($code -ne 0 -or -not $result -or $result -notmatch 'failed=0') {
    if (-not $result) { $out | Select-Object -Last 30 | ForEach-Object { Write-Host $_ } }
    Write-Host 'ART FAIL'; exit 1
}
if ($Verb -eq 'build' -or $Verb -eq 'intake' -or $Verb -eq 'measure' -or $Verb -eq 'rig') {
    $tiles = if (($Verb -eq 'intake' -or $Verb -eq 'measure') -and $OutDir) { Join-Path $OutDir 'review\_tiles' } else { Join-Path $repo 'docs\art\review\_tiles' }
    if (Test-Path $tiles) { Remove-Item -Recurse -Force $tiles }
}
Write-Host 'ART PASS'
