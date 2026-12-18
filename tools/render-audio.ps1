# Renders every synthesised sound and twenty seconds of each music bed to WAV
# files, so a person can audition them, and analyses them: analysis.csv holds
# peak, RMS, the loudest 50 ms window, spectral centroid, low-end share, DC
# offset and clipped samples per clip, spectrograms.png is a numbered contact
# sheet of every clip and music.png the three beds at a readable width.
#
# Nothing is downloaded and nothing is read from disk: the sounds are made in
# code by client/Assets/View/SoundRecipes.cs and MusicScore.cs, the same code
# the game runs at load. See docs/adr/0072-sound-is-synthesised-at-load-and-triggered-by-the-tick.md.
#
# -batchmode -executeMethod, so the editor must be CLOSED, and never edit a
# file while a run is going.

param(
    [string]$Folder = (Join-Path ([System.IO.Path]::GetTempPath()) "tower-defense-audio"),
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Unity.exe",
    [string]$LogFile = "$PSScriptRoot\..\render-audio.log"
)

$ErrorActionPreference = 'Stop'

$project = (Resolve-Path "$PSScriptRoot\..\client").Path

if (-not (Test-Path $Unity)) { throw "Unity Editor not found at: $Unity" }

$unityArgs = @(
    '-batchmode', '-quit', '-nographics',
    '-projectPath', "`"$project`"",
    '-executeMethod', 'View.Editor.AudioAuditionTool.Run',
    '-auditionFolder', "`"$Folder`"",
    '-logFile', "`"$LogFile`""
)

Write-Host "rendering the sounds into $Folder"

$proc = Start-Process -FilePath $Unity -ArgumentList ($unityArgs -join ' ') -PassThru
$null = $proc.Handle
$proc.WaitForExit()

Write-Host "editor exited with $($proc.ExitCode)"

if ($proc.ExitCode -ne 0) {
    Write-Host "see $LogFile" -ForegroundColor Red
    exit $proc.ExitCode
}

$lines = @(Select-String -Path $LogFile -Pattern '^\[audio\]')

if (-not ($lines | Where-Object { $_.Line -match 'rendered into' })) {
    Write-Host "The editor exited cleanly and rendered nothing; see $LogFile" -ForegroundColor Red
    exit 1
}

$lines | ForEach-Object { "  " + $_.Line.Trim() }
exit 0
