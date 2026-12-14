# Bakes one portrait per live row of content/units.txt, the picture the wave
# bar and every other roster list shows for a unit.
#
# It draws through the real TowerView and CreepView with the art the scene is
# wired from, at the armed roster's 215 degree three-quarter view, framed from
# about the knees up off each unit's own body and lit to read on a dark card.
# Each lands at client/Assets/Art/Portraits/<type id>.png as a 256x256 PNG with
# a transparent background, imported uncompressed with no mipmaps. See
# docs/adr/0070-a-portrait-is-a-baked-render-of-the-unit-at-215-degrees.md.
#
# WHAT IT WRITES IS COMMITTED. The portraits reach a player build through the
# art asset, so after a bake run tools/build-test-assets.ps1 and
# tools/build-match-scene.ps1 and commit everything the three wrote together.
#
# -batchmode -executeMethod, so it needs no editor session, no bridge and
# nobody at a keyboard -- and therefore requires the editor to be CLOSED,
# because batchmode needs the project lock.

param(
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe",
    [string]$LogFile = "$PSScriptRoot\..\bake-portraits.log"
)

$ErrorActionPreference = 'Stop'

$project = (Resolve-Path "$PSScriptRoot\..\client").Path

if (-not (Test-Path $Unity)) { throw "Unity Editor not found at: $Unity" }

$unityArgs = @(
    '-batchmode', '-quit',
    '-projectPath', "`"$project`"",
    '-executeMethod', 'View.Editor.PortraitBake.Run',
    '-logFile', "`"$LogFile`""
)

Write-Host "baking the roster's portraits from $project"

$proc = Start-Process -FilePath $Unity -ArgumentList ($unityArgs -join ' ') -PassThru
$null = $proc.Handle
$proc.WaitForExit()

Write-Host "editor exited with $($proc.ExitCode)"

if ($proc.ExitCode -ne 0) {
    Write-Host "see $LogFile" -ForegroundColor Red
    exit $proc.ExitCode
}

$baked = @(Select-String -Path $LogFile -Pattern '^\[portrait\]')

if (-not ($baked | Where-Object { $_.Line -match 'portrait\(s\) baked' })) {
    Write-Host "The editor exited cleanly and baked nothing; see $LogFile" -ForegroundColor Red
    exit 1
}

$baked | ForEach-Object { "  " + $_.Line.Trim() }
exit 0
