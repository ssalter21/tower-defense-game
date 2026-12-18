# Renders the lobby's two screens -- the wait at the barrier and the score
# sheet -- through the real chrome at 1600x900, the size the built player runs
# at, from a folder of bot rounds that tools/seed-lobby.ps1 writes.
#
# The spec is docs/chrome/lobby/spec.json and this passes it through
# capture-ui-previews.ps1. Each shot copies some of the bots' rounds into a
# scratch folder and plays the capture's own player into it:
#
#   lobby-wait   plays up to the shot's wave, commits it, and stops at the
#                barrier, with the last `withheld` bots' rounds at that wave
#                held back so the screen has somebody to wait for.
#   lobby-score  plays the shot's wave through the barrier and opens the
#                score sheet for it.
#
# `players` counts the capture's own player. The bots are seed-lobby's,
# five of them, -Waves stages (two unless told), in td-lobby-capture under
# the temp directory.
#
# -batchmode -executeMethod, so the editor must be CLOSED. Never edit a file
# while a run is going: it forces a synchronous recompile and the run dies with
# exit 3 and no results.

param(
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe",
    [string]$Spec,
    [int]$Waves = 2
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

if (-not $Spec) { $Spec = Join-Path $repoRoot 'docs/chrome/lobby/spec.json' }

$lobby = Join-Path ([System.IO.Path]::GetTempPath()) 'td-lobby-capture'

& (Join-Path $PSScriptRoot 'seed-lobby.ps1') -Lobby $lobby -Players 5 -Waves $Waves -Fresh
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& (Join-Path $PSScriptRoot 'capture-ui-previews.ps1') -Unity $Unity -Spec $Spec `
    -LogFile (Join-Path $repoRoot 'capture-lobby.log')

exit $LASTEXITCODE
