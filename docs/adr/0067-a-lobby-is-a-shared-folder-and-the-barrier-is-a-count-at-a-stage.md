# 0067 — A lobby is a shared folder of stored rounds, and the barrier is a count at a stage

**Decided.** A lobby is a folder every machine in it can reach, holding one stored round
([ADR-0057](0057-a-stored-round-is-a-wall-and-a-wave-at-a-stage.md)) per player per stage. Each client writes
its round when it commits the round, waits until everybody present has written theirs, then resolves its round
against all of them. K is everyone present but the player; the pool tops nothing up. This is the vision's §7
lobby with the folder as the relay.

- **The name is whose and which stage**: `<identity>.stage-NN.round`. The identity is the player's name
  lower-cased, kept to `a`–`z` and `0`–`9`, every other run of characters one `-`, at most 24 characters, and a
  Windows device name (`con`, `lpt1`) given a trailing `-` that nothing else can produce. The stage is at least
  two digits and parsed only in that spelling. So `Sam` and `sam` are one identity, on a case-insensitive disk
  and a case-sensitive one alike, and `sam` never prefixes `sam-2` because the identity ends at the first `.`.
  `Sim.LobbyNaming` holds the rule.
- **A round in the folder is never written over.** `LobbyRound.Against` says Write, AlreadyThere (the same
  bytes) or Taken (different bytes under that name); the shell writes a `.partial` file and moves it into place
  without replacing. Taken is how a second player choosing a name already in the lobby is told.
- **The barrier** (`Sim.Lobby.Barrier`) is a pure function of the names and bytes in the folder and what this
  lobby cleared before. At stage 1 it waits for every name with a stage-1 file and for at least two players
  (`--players`, or the lobby's `smallest`). At stage *s* it waits for everybody who was in stage *s*−1's field,
  still has a stage-1 file and whose run has not ended. A file that does not read — half-synced, truncated,
  named for one stage and holding another — is not there yet, is named in `NotYetReadable`, and never throws.
  A player who joins after a stage cleared is never in this machine's field; a player who leaves is waited for
  until the owner deletes their files.
- **Every machine resolves the same matches.** A lobby pairing's seed is `fold("lobby-match/1") + stage +
  wave round's id + wall round's id`, not the run's seed, so A's wave at B's wall is one match wherever it is
  played. `Run` takes a lobby field only through `Lobby.Advance`, which refuses a run whose composed round is
  not the bytes in the folder under its name; the public surface `CommandStreamTests` pins is unchanged.
- **The score** (`Lobby.Score`) is computed off the folder, never exchanged: for the round, leak cost dealt and
  taken; for the run, those summed and health remaining. Every player's bar, in identity order, with the
  player's own marked, and each bar's position as `PerformanceField`'s percentile of the others it beats in
  the direction the metric reads (taken reads lower). Positions are never added up
  ([ADR-0035](0035-a-runs-outcome-is-a-vector-and-health-is-a-clock.md)).
- **A lobby round may stand no wall, send no wave, or both**, so a player who builds nothing still commits and
  is met: an empty wall leaks everything sent at it, an empty wave deals nothing. The stored-round format always
  had a count for each half; only the lobby's composer and reader let it be zero. A standalone defense or wave
  record and a pool round still refuse an empty half (ADR-0057).
- **Each pairing is resolved once.** A cleared stage owns its n×(n−1) matches; `Lobby.Advance`, `Score` and the
  next barrier all read the same results. `Lobby.Settle(ticks)` advances whatever is unresolved by at most that
  many simulation ticks and says whether everything cleared is settled, so a client spreads a heavy stage over
  frames and calls `Advance` and `Score` after it, which then cost nothing. `MatchesResolved` and
  `MatchesToResolve` count the work.
- **The settings file** is one setting to a line, a name, a space and a value: `name`, `folder`, and any key a
  later screen writes, kept in place as written. `Sim.LobbySettings` parses and writes it; the client and
  `simcli` open it. `content/lobby-settings.txt` is the template.

**Cost.** Two machines can disagree about stage 1 if somebody joins while it is clearing: one met them and one
did not, and their sheets differ from then on. Agreeing on the start needs an owner's "go", which is not built;
until then the room agrees out loud. Gold unspent is not a metric: the purse is not in a stored round, so no
machine can compute another's, and putting it there would be exchanging a result. A name with no `a`–`z` or digit
is refused, and two names that differ only outside them are one player. A lobby of one waits forever; solo play
is the pool. The lobby's state is in memory, so a client that restarts mid-lobby cannot rejoin it.

**Rejected.** Waiting for every name with a stage-1 file at every stage (a late joiner would hold the room
until they caught up). Writing a score file per round (the vision says nobody exchanges a result, and a
derived seed makes it unnecessary). Seeding a pairing off each player's run seed (A's dealt against B would
not be B's taken from A, and no two sheets would agree). Keeping the id-named files of ADR-0057 (nobody can
read whose a round is, or which stage, from a hash).

Lives in `sim/Lobby.cs`, `LobbyNaming.cs`, `LobbyRound.cs`, `LobbyField.cs`, `LobbyScore.cs`,
`LobbySettings.cs`, `RunLobby.cs`; `simcli/LobbyFolder.cs`, `LobbyVerbs.cs`; `tools/seed-lobby.ps1`. The client's
end is `client/Assets/View/LobbySession.cs` (commit, barrier, settle, advance, off any screen),
`LobbyDirectory.cs` (the folder, read off the main thread about once a second, written through a uniquely named
`.partial` file moved into place without replacing), `LobbyWait.cs`, `ScoreSheet.cs` and `LaunchSettings.cs`
(the settings file, `-settings <path>` choosing another so two players can share a machine); the client adds
one key, `players`, the lobby size it hands `Lobby` as `smallest`.
