<#
.SYNOPSIS
    Fills a lobby folder with six bot players' rounds at every stage, played
    against each other through the barrier.

.DESCRIPTION
    A lobby is a folder every machine can reach (ADR-0067): each player writes
    its round there as <name>.stage-NN.round and waits until everybody present
    has written theirs. This starts one simcli lobby-run per player, all at
    once and all pointed at one folder, so what comes out is a lobby that
    really waited at every barrier rather than six runs written one after
    another. It is the sibling of seed-pool.ps1, for the end-of-round screen to
    render from and for anybody to watch the barrier work.

    NOTHING IT WRITES IS COMMITTED. The folder defaults to one under the
    system's temporary directory.

    THE BOTS PLAY WITH DEATH OFF, so every player reaches every stage and the
    folder holds a round per player per stage. Read it back with the same
    shape: lobby-score --no-death --waves <the same number>.

    THE PLAYERS ARE even-share, EACH ON ITS OWN CREEP AND SEED. even-share is
    the one scripted player whose rounds are storable (see seed-pool.ps1). The
    creeps are the walkers in content/units.txt, taken in turn, so the six
    rounds at a stage are not one round written six times.

    A FOLDER THAT ALREADY HOLDS ROUNDS IS REFUSED unless -Fresh is given, which
    deletes the .round files in it and nothing else. A round in a lobby folder
    is never written over, so a second lobby in the same folder would stop at
    its first write.

.PARAMETER Lobby
    The lobby folder. Defaults to td-lobby under the temporary directory.

.PARAMETER Players
    How many bot players sit in the lobby. Six by default.

.PARAMETER Waves
    How many stages each plays.

.PARAMETER FirstSeed
    The first player's seed; the rest count up from it.

.PARAMETER WaitSeconds
    How long any one player waits at any one barrier before giving up.

.PARAMETER Fresh
    Delete the .round files already in the folder first.

.EXAMPLE
    ./tools/seed-lobby.ps1 -Fresh
    Six bots, ten stages, in td-lobby under the temporary directory.

.EXAMPLE
    ./tools/seed-lobby.ps1 -Lobby D:/shared/lobby -Players 3 -Waves 4
    A small lobby somewhere of your own.
#>
param(
    [string]$Lobby,
    [int]$Players = 6,
    [int]$Waves = 10,
    [uint64]$FirstSeed = 20261214,
    [int]$WaitSeconds = 600,
    [switch]$Fresh
)

$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot '_shared.ps1')

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$content  = Join-Path $repoRoot 'content'

if (-not $Lobby) {
    $Lobby = Join-Path ([System.IO.Path]::GetTempPath()) 'td-lobby'
}

if ($Players -lt 2) {
    throw "-Players is how many sit in the lobby, and a lobby of $Players plays against nobody."
}

if ($Waves -lt 1) {
    throw "-Waves is how many stages each player plays, and $Waves is not one of them."
}

$creeps = @(
    Get-Content (Join-Path $content 'units.txt') |
        Where-Object { $_ -match '^\s*unit\s+(?<id>\d+)\s+\S+\s+moving\b' } |
        ForEach-Object { $Matches['id'] })

if ($creeps.Count -eq 0) {
    throw "content/units.txt has no walker in it, so there is no wave for a scripted player to compose."
}

New-Item -ItemType Directory -Force $Lobby | Out-Null

$already = @(Get-ChildItem -Path $Lobby -Filter '*.round' -File)

if ($already.Count -gt 0) {
    if (-not $Fresh) {
        throw "$Lobby already holds $($already.Count) rounds. Name an empty folder, or pass -Fresh to delete them."
    }

    $already | Remove-Item -Force
}

$build = Join-Path ([System.IO.Path]::GetTempPath()) 'simcli-seed-lobby'

Write-Host "Building simcli into $build"

& dotnet build (Join-Path $repoRoot 'simcli') --configuration Debug --nologo --output $build | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Building simcli failed (exit $LASTEXITCODE)." }

$program = Join-Path $build 'Sim.Cli.dll'
if (-not (Test-Path $program)) { throw "simcli built but $program is not there." }

$logs = Join-Path ([System.IO.Path]::GetTempPath()) 'td-lobby-logs'
New-Item -ItemType Directory -Force $logs | Out-Null

$started = @()

for ($seat = 1; $seat -le $Players; $seat++) {
    $name  = "bot-$seat"
    $seed  = $FirstSeed + [uint64]($seat - 1)
    $creep = $creeps[($seat - 1) % $creeps.Count]

    $arguments = @(
        $program,
        'lobby-run',
        '--lobby', "`"$Lobby`"",
        '--name', $name,
        '--seed', $seed.ToString([System.Globalization.CultureInfo]::InvariantCulture),
        '--creep', $creep,
        '--players', $Players,
        '--waves', $Waves,
        '--wait-seconds', $WaitSeconds,
        '--no-death',
        '--content', "`"$content`"")

    Write-Host "$name on creep $creep, seed $seed" -ForegroundColor Cyan

    $started += [pscustomobject]@{
        Name    = $name
        Out     = Join-Path $logs "$name.out.txt"
        Err     = Join-Path $logs "$name.err.txt"
        Process = Start-Process -FilePath 'dotnet' -ArgumentList $arguments -NoNewWindow -PassThru `
            -RedirectStandardOutput (Join-Path $logs "$name.out.txt") `
            -RedirectStandardError (Join-Path $logs "$name.err.txt")
    }
}

$failed = @()

foreach ($player in $started) {
    $player.Process.WaitForExit()

    if ($player.Process.ExitCode -ne 0) {
        $failed += $player
        Write-Host "$($player.Name) refused (exit $($player.Process.ExitCode)):" -ForegroundColor Red
        Get-Content $player.Err | Write-Host
    }
}

if ($failed.Count -gt 0) {
    throw "$($failed.Count) of $Players players did not finish; their reasons are above, and every log is in $logs."
}

$waits = @($started | ForEach-Object { Select-String -Path $_.Out -Pattern ': waiting' }).Count
$rounds = @(Get-ChildItem -Path $Lobby -Filter '*.round' -File).Count
$expected = $Players * $Waves

if ($rounds -ne $expected) {
    throw "$Lobby holds $rounds rounds where $Players players over $Waves stages make $expected."
}

Write-Host ""
Write-Host "Read back as bot-1:" -ForegroundColor Cyan

& dotnet $program lobby-score --lobby $Lobby --name 'bot-1' --players $Players --waves $Waves --no-death --content $content

if ($LASTEXITCODE -ne 0) { throw "lobby-score refused (exit $LASTEXITCODE); its reason is above." }

Write-Host ""
Write-Host "$Lobby holds $rounds rounds: $Players players at each of $Waves stages, with $waits waits at a barrier along the way." -ForegroundColor Green
Write-Host "Nothing here is committed. Each player's log is in $logs."

exit 0
