using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sim;
using UnityEngine;

namespace View
{
    /// <summary>What the screen is doing: composing a round, watching one, or finished.</summary>
    public enum RunMode
    {
        /// <summary>A round is being composed. No match is drawn.</summary>
        Building = 0,

        /// <summary>The round that was just committed is being watched.</summary>
        Watching = 1,

        /// <summary>The run has stopped and its last frame is up.</summary>
        Over = 2,

        Waiting = 3,

        Scoring = 4,
    }

    /// <summary>
    /// The run loop: build, commit, watch, and round again, ten times, then an
    /// end frame — and the session written down on the way out.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>One scene and two modes.</b> Nothing here loads a scene. Committing
    /// takes the build chrome down and puts a match up; going on takes the
    /// match down and puts a fresh round's chrome up. The header
    /// (<see cref="RunHeader"/>) is built once and outlives both, which is why
    /// it does not move when the mode does.
    /// </para>
    /// <para>
    /// <b>Committing is the only thing on this screen that reaches the
    /// run.</b> Everything the player clicks composes a <see cref="BuildPhase"/>
    /// in a local — that is <see cref="ComposedRound"/>, ADR-0051 — and the
    /// phase reaches the simulation through <see cref="Run.Advance"/> and by no
    /// other route. What is watched afterwards is asked for with
    /// <see cref="Run.MatchAt"/> rather than kept from the resolving, so the run
    /// never carries a match it might not draw.
    /// </para>
    /// <para>
    /// <b>The commit is not a gate.</b> By the time the button is pressed the
    /// phase already resolves, because a phase that did not was never
    /// composable. So the refusal from <see cref="Run.Advance"/> is not caught:
    /// one arriving here means an affordance offered something the rules turn
    /// down, which is a defect in the view and wants a stack trace. ADR-0051
    /// makes that assertion the reason prevention is safe to rely on.
    /// </para>
    /// <para>
    /// <b>The field is a number and the player watches one member of it.</b> A
    /// round resolves against K opponents and is paid on the average of what it
    /// got past them, so the rest of them feed the purse too; drawing one of
    /// them is what a round looks like. See <see cref="WatchedOpponent"/>.
    /// </para>
    /// <para>
    /// <b>Two screens, and the second one has two views.</b> Building is a
    /// single joint screen: the towers and the wave are composed together and
    /// committed together. Watching is the Offence and Defence Results Screen,
    /// and the pairing it draws is resolved in both directions - so the same
    /// round can be watched as your towers against their wave or as your wave
    /// against their defence, and neither is a fresh simulation. It opens on the
    /// defence, which is the loop the game is about: you build towers and you
    /// watch those towers work. <see cref="ResultsSwitch"/> is the control, and
    /// <see cref="Watch"/> is what it presses.
    /// </para>
    /// <para>
    /// <b>The session is proved before it is kept.</b> At the end the decisions
    /// are compiled into a command script, played into a run built fresh on the
    /// same seed and the same shape, and held round for round against what the
    /// player was shown — <see cref="ProvedSession"/>. A session that disagrees
    /// hands back no script, so nothing is written. A playtest is a determinism
    /// test.
    /// </para>
    /// <para>
    /// <b>A run does not survive quitting.</b> There is no save and no resume:
    /// the only thing that outlives the session is the script, and that is a
    /// record of what was played rather than a place to carry on from.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class RunLoop : MonoBehaviour
    {
        /// <summary>
        /// Which member of the field is drawn.
        /// </summary>
        /// <remarks>
        /// The first, always, because a round has to be watched against
        /// somebody and every choice among K identically-derived pairings is
        /// arbitrary. It is not <c>fieldSize: 1</c>: the round still resolves
        /// against the whole field, and what the wave dealt — and therefore what
        /// the purse is paid — is the average over all K of them.
        /// </remarks>
        public const int WatchedOpponent = 0;

        /// <summary>What the button says while a round is being composed.</summary>
        public const string CommitLabel = "Done";

        /// <summary>What it says while a round is being watched.</summary>
        public const string GoOnLabel = "Next wave";

        public const string BackToMenuLabel = "Back to menu";

        public const string ScoresLabel = "Scores";

        public const float PollSeconds = 1f;

        public const double SettleMillisecondsPerFrame = 8.0;

        public const int SettleTicksPerStep = 100;

        /// <summary>
        /// The value of <see cref="WatchingAttack"/> that means this round's own
        /// towers are the ones on screen. What a committed round opens on.
        /// </summary>
        /// <remarks>
        /// The core viewing loop, and the direction the header's health is spent
        /// on - so the number on the bar and the picture under it are the same
        /// match. #206: it was the other one, and a player watched their own
        /// wave walk into a stranger's towers with none of theirs on the board.
        /// </remarks>
        private const bool TheDefence = false;

        private readonly List<BuildPhase> _decisions = new List<BuildPhase>();

        private readonly List<RoundReport> _rounds = new List<RoundReport>();

        private MatchRoot _root;

        private MatchArt _art;

        private Func<Run> _afresh;

        private string _directory;

        private readonly List<string> _opponents = new List<string>();

        private readonly Dictionary<(int Opponent, bool Attacking), PlaybackMark> _marks =
            new Dictionary<(int Opponent, bool Attacking), PlaybackMark>();

        private Task<LobbyReading> _reading;

        private float _nextPoll;

        private int _composedGold;

        private int _composedTokens;

        public LobbySession Lobby { get; private set; }

        public bool InLobby => Lobby != null;

        public int Opponent { get; private set; }

        public IReadOnlyList<string> Opponents => _opponents;

        public LobbyScore Score { get; private set; }

        public string ScoreProblem { get; private set; }

        public string LobbyEnding { get; private set; } = string.Empty;

        public LobbyWait Wait { get; private set; }

        public ScoreSheet Sheet { get; private set; }

        public PicksChrome Picks { get; private set; }

        public OrdersChrome Orders { get; private set; }

        public MatchRoot Root => _root;

        public int ForecastsSpent { get; private set; }

        public RoundForecast LastForecast { get; private set; }

        public IReadOnlyList<string> ForecastNames { get; private set; } = Array.Empty<string>();

        public bool ForecastAgainstLastRound { get; private set; }

        private int _forecastVersion;

        public int ForecastsHeld =>
            Mode == RunMode.Building && _root.Composing != null
                ? Run.Modifiers.ForecastsIn(_root.Composing.PicksInForce)
                : Run.ForecastsHeld;

        public bool CanForecast => Mode == RunMode.Building && _root.Composing != null && ForecastsHeld > ForecastsSpent;

        public bool ForecastIsStale =>
            LastForecast != null && (_root.Composing == null || _root.Composing.Version != _forecastVersion);

        public RoundForecast Forecast()
        {
            if (!CanForecast)
            {
                throw new InvalidOperationException(
                    "A forecast was asked for with none left to spend, or outside a build phase. The button "
                    + "that asks for one is shown only while one is held and unspent.");
            }

            ComposedRound composing = _root.Composing;
            var names = new List<string>();
            RoundForecast forecast;

            if (InLobby)
            {
                var against = new List<RoundOrders>();

                foreach (LobbyMember other in Lobby.Lobby.FieldAt(Run.Round).Others)
                {
                    against.Add(other.Orders);
                    names.Add(other.Player);
                }

                forecast = Run.Forecast(composing.Phase, against.ToArray());
            }
            else
            {
                forecast = Run.Forecast(composing.Phase);

                for (int index = 0; index < forecast.Pairings.Count; index++)
                {
                    names.Add(ForecastWords.Opponent(index));
                }
            }

            if (Run.ForecastsHeld <= ForecastsSpent)
            {
                composing.LockPick();
            }

            ForecastsSpent++;
            LastForecast = forecast;
            ForecastNames = names;
            ForecastAgainstLastRound = InLobby;
            _forecastVersion = composing.Version;

            return forecast;
        }

        /// <summary>The run every round of the session is played into.</summary>
        public Run Run { get; private set; }

        /// <summary>What the screen is doing.</summary>
        public RunMode Mode { get; private set; }

        /// <summary>The header. Built once, up in every mode.</summary>
        public RunHeader Header { get; private set; }

        public ComposedRound Composing => _root.Composing;

        /// <summary>
        /// The results screen's two views and the control between them. Built
        /// once, drawn only while a round is being watched.
        /// </summary>
        public ResultsSwitch Switch { get; private set; }

        /// <summary>
        /// Whether the round on screen is the offence - this round's wave
        /// against an opponent's defence - rather than the defence.
        /// </summary>
        /// <remarks>
        /// False every time a round is committed and every time one is left, so
        /// a run is a sequence of defences unless somebody asks otherwise. It
        /// means nothing outside <see cref="RunMode.Watching"/>: there is no
        /// match on screen for it to be a direction of.
        /// </remarks>
        public bool WatchingAttack { get; private set; }

        /// <summary>
        /// Which wave is on screen: the one being composed, or the one being
        /// watched. They are the same number either side of a commit, which is
        /// what lets the header carry one field for both.
        /// </summary>
        public int Wave => Mode == RunMode.Building || Mode == RunMode.Waiting ? Run.Round + 1 : Run.Round;

        /// <summary>
        /// What there is to spend: what the composed round would leave while one
        /// is being composed, and what the run holds otherwise.
        /// </summary>
        /// <remarks>
        /// The composed figure and not the run's, because the purse is the only
        /// limit on a wave and a player composing one needs the number to move
        /// as they spend it. Neither is a forecast: both are settled arithmetic
        /// over what has already been decided.
        /// </remarks>
        public int Gold =>
            Puzzle != null && Verdict != null && Mode != RunMode.Building ? Verdict.Report.Build.Purse.Gold
            : Mode == RunMode.Waiting ? _composedGold
            : Mode == RunMode.Building && _root.Composing != null
                ? _root.Composing.Gold
                : Run.Purse.Gold;

        /// <summary>
        /// The capstone tokens in hand: what the composed round would leave
        /// while one is being composed, and what the wave on screen had
        /// otherwise.
        /// </summary>
        /// <remarks>
        /// The composed figure for the reason <see cref="Gold"/> is: a capstone
        /// bought this round is a token no longer held, and the count has to
        /// move as the ladder is climbed. Off the composing side it is counted
        /// through the wave on screen and not through the one after it, which
        /// is what <see cref="Run.CapstoneTokens"/> looks ahead to -- a run
        /// watching wave two has not been handed wave three's token yet.
        /// </remarks>
        public int CapstoneTokensHeld =>
            Mode == RunMode.Waiting ? _composedTokens
            : Mode == RunMode.Building && _root.Composing != null
                ? _root.Composing.CapstoneTokens
                : Run.CapstoneTokensGrantedThrough(Wave) - CapstoneTokensSpentByRoundsPlayed;

        public int CapstoneTokensGranted => Run.CapstoneTokensGrantedThrough(Wave);

        /// <summary>Capstone tokens the run has spent, this round's included while one is composed.</summary>
        public int CapstoneTokensSpent => Run.CapstoneTokensGrantedThrough(Wave) - CapstoneTokensHeld;

        /// <summary>Capstone tokens the schedule has still to grant after the wave on screen.</summary>
        public int CapstoneTokensToCome => Puzzle != null ? 0 : Run.CapstoneTokenRounds.Count - Run.CapstoneTokensGrantedThrough(Wave);

        /// <summary>
        /// What the rounds already played spent, read back out of the run's
        /// own figure: the run counts what it has been granted for the round
        /// about to build, less this.
        /// </summary>
        private int CapstoneTokensSpentByRoundsPlayed =>
            Run.CapstoneTokensGrantedThrough(Run.Round + 1) - Run.CapstoneTokens;

        public string ActionLabel
        {
            get
            {
                if (Puzzle != null)
                {
                    return Mode == RunMode.Building ? PuzzleWords.TryIt
                        : Mode == RunMode.Watching ? PuzzleWords.SeeResult
                        : Mode == RunMode.Scoring ? PuzzleWords.Retry
                        : string.Empty;
                }

                switch (Mode)
                {
                    case RunMode.Building: return CommitLabel;
                    case RunMode.Watching: return !Run.IsOver ? ScoresLabel : GoOnLabel;
                    case RunMode.Scoring: return GoOnLabel;
                    case RunMode.Over: return BackToMenuLabel;
                    default: return string.Empty;
                }
            }
        }

        /// <summary>Every phase the session committed, in wave order.</summary>
        public IReadOnlyList<BuildPhase> Decisions => _decisions;

        /// <summary>What each of those rounds came to, as the player was shown it.</summary>
        public IReadOnlyList<RoundReport> Rounds => _rounds;

        /// <summary>
        /// The session held against a fresh run of the script it wrote, once the
        /// run is over. Null before that.
        /// </summary>
        public ProvedSession Proved { get; private set; }

        /// <summary>
        /// Where the script was written, or null where nothing was written —
        /// which is every case in which the session was not proved.
        /// </summary>
        public string ScriptPath { get; private set; }

        /// <summary>
        /// What the run put into the pool, one sentence a round: the ones it
        /// stored and the ones it could not. Empty until the run is over, and
        /// empty for a session the prover did not agree with.
        /// </summary>
        public IReadOnlyList<string> Stored { get; private set; } = new string[0];

        /// <summary>
        /// The run's last frame, in words, or nothing while it is still going.
        /// </summary>
        /// <remarks>
        /// <see cref="RunOutcome.ToString"/> and not
        /// <see cref="RunSummary.Outcome"/>: the summary line is prefixed and
        /// suffixed for a terminal and names the ending by its enum member,
        /// which is the record's vocabulary rather than a person's. What is left
        /// is the fold itself, which is already a sentence.
        /// </remarks>
        public string EndingText { get; private set; } = string.Empty;

        /// <summary>
        /// Stands the loop up on <paramref name="root"/> and opens the first
        /// round's build phase.
        /// </summary>
        /// <param name="root">The scene root, which draws whatever the mode asks for.</param>
        /// <param name="art">What a tower and a creep are drawn with.</param>
        /// <param name="afresh">
        /// A run on the same seed and the same shape with nothing played into
        /// it. Called once here for the run the session plays and once more at
        /// the end for the run its script is proved against — recording a stream
        /// refuses a run that has already resolved a round, so the second one
        /// cannot be the first.
        /// </param>
        /// <param name="directory">Where an agreeing session's script is written.</param>
        public static RunLoop Build(MatchRoot root, MatchArt art, Func<Run> afresh, string directory) =>
            Build(root, art, afresh, directory, seat: null);

        public static RunLoop Build(MatchRoot root, MatchArt art, Func<Run> afresh, string directory, LobbySeat seat) =>
            Build(root, art, afresh, directory, seat, puzzle: null);

        public static RunLoop BuildPuzzle(MatchRoot root, MatchArt art, PuzzleEntry puzzle)
        {
            if (puzzle == null) throw new ArgumentNullException(nameof(puzzle));

            if (!puzzle.IsPlayable)
            {
                throw new InvalidOperationException("Puzzle " + puzzle.Puzzle + " cannot be played: " + puzzle.Problem);
            }

            return Build(root, art, puzzle.Round.Fresh, puzzle.Folder, seat: null, puzzle);
        }

        private static RunLoop Build(MatchRoot root, MatchArt art, Func<Run> afresh, string directory, LobbySeat seat, PuzzleEntry puzzle)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (art == null) throw new ArgumentNullException(nameof(art));
            if (afresh == null) throw new ArgumentNullException(nameof(afresh));
            if (directory == null) throw new ArgumentNullException(nameof(directory));

            var host = new GameObject("RunLoop");
            host.transform.SetParent(root.transform, worldPositionStays: false);

            var loop = host.AddComponent<RunLoop>();

            loop._root = root;
            loop._art = art;
            loop._afresh = afresh;
            loop._directory = directory;
            loop.Puzzle = puzzle;
            loop.Run = afresh();

            if (seat != null)
            {
                loop.Lobby = new LobbySession(
                    new Lobby(loop.Run, seat.PlayerName, seat.Players),
                    new LobbyDirectory(seat.Folder));
                Application.runInBackground = true;
            }

            loop.Header = RunHeader.Build(root.transform, loop);
            loop.Switch = ResultsSwitch.Build(root.transform, loop);

            if (seat != null)
            {
                loop.Wait = LobbyWait.Build(root.transform, loop);
            }

            loop.Sheet = ScoreSheet.Build(root.transform, loop);
            if (puzzle == null)
            {
                loop.Picks = PicksChrome.Build(loop.Header, loop);
            }

            if (puzzle == null || puzzle.Puzzle.Kind == PuzzleKind.Hold)
            {
                loop.Orders = OrdersChrome.Build(loop.Header, loop);
            }

            loop.OpenBuildPhase();

            // Last, as it is everywhere else here: the mode names what is on
            // screen, so it is written once whatever it names is actually up.
            loop.Mode = RunMode.Building;

            loop.FollowAll();

            return loop;
        }

        private void FollowAll()
        {
            Header.Follow();
            Switch.Follow();

            if (Wait != null) Wait.Follow();
            if (Sheet != null) Sheet.Follow();
            if (Picks != null) Picks.Follow();
        }

        public void Press()
        {
            switch (Mode)
            {
                case RunMode.Building:
                    Commit();

                    break;

                case RunMode.Watching:
                case RunMode.Scoring:
                    GoOn();

                    break;

                case RunMode.Over:
                    _root.ReturnToMenu();

                    break;
            }
        }

        /// <summary>
        /// Commits the composed round — the towers and the wave together — and
        /// puts the match it resolved to on screen.
        /// </summary>
        /// <remarks>
        /// The order is the whole of the mode switch: the run moves first, so a
        /// refusal leaves the build chrome exactly as it was; then the build
        /// chrome comes down, which is what stops a composed tower being drawn
        /// on the same hex as a watched one; then the match goes up.
        /// </remarks>
        public void Commit()
        {
            if (Mode != RunMode.Building)
            {
                return;
            }

            if (_root.Composing == null)
            {
                throw new InvalidOperationException(
                    "The loop is in build mode with no round being composed, so there is nothing to "
                    + "commit. Something took the build chrome down without changing the mode.");
            }

            BuildPhase phase = _root.Composing.Phase;

            if (Puzzle != null)
            {
                CommitPuzzle(phase);

                return;
            }

            if (InLobby)
            {
                CommitToTheLobby(phase);

                return;
            }

            RoundReport report = Run.Advance(phase);
            SoundDirector.Play(Sound.Commit);

            _decisions.Add(phase);
            _rounds.Add(report);

            _root.EndBuilding();
            _marks.Clear();
            Show(TheDefence);

            // Last, so that anything above throwing leaves the loop saying what
            // is actually on screen rather than naming a mode nothing drew.
            Mode = RunMode.Watching;

            Header.Follow();
            Switch.Follow();
        }

        /// <summary>
        /// Draws the other direction of the round already on screen: the wave
        /// this round sent, or the towers it built.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>A view control and not a mode.</b> Both matches were resolved when
        /// the round was committed - a wave is scored against every opponent and
        /// the defence is scored against the same ones - so this asks
        /// <see cref="Run.MatchAt"/> for a copy of a fight that is over. The run
        /// does not move, the purse does not move, the health does not move, and
        /// there is no phase being composed to disturb. It is the same
        /// re-simulation a scrub already does, over the other pairing of one
        /// round.
        /// </para>
        /// <para>
        /// <b>The match comes down before the next one goes up</b>, for the
        /// reason a root refuses a second one: the scrub bar is wired to the
        /// view it was built for, so one left standing over a replaced view is a
        /// bar that moves and changes nothing on screen.
        /// </para>
        /// </remarks>
        /// <param name="attacking">
        /// True for the offence - this round's wave against an opponent's
        /// defence. False for the defence, which is what a round opens on.
        /// </param>
        private void CommitToTheLobby(BuildPhase phase)
        {
            _composedGold = _root.Composing.Gold;
            _composedTokens = _root.Composing.CapstoneTokens;

            Lobby.Commit(phase);
            SoundDirector.Play(Sound.Commit);

            _root.EndBuilding();
            _nextPoll = 0f;

            Mode = RunMode.Waiting;

            FollowAll();
        }

        private void Update()
        {
            if (Mode != RunMode.Waiting || Lobby == null)
            {
                return;
            }

            if (Lobby.Step == LobbyStep.Writing || Lobby.Step == LobbyStep.Waiting)
            {
                Poll();
            }

            if (Lobby.Step == LobbyStep.Settling)
            {
                SettleForAFrame();
            }

            if (Lobby.Step == LobbyStep.Ready)
            {
                Resolve();
            }
        }

        private void OnDestroy()
        {
            _reading = null;
        }

        private void Poll()
        {
            if (_reading != null)
            {
                if (!_reading.IsCompleted)
                {
                    return;
                }

                Task<LobbyReading> done = _reading;
                _reading = null;
                _nextPoll = Time.realtimeSinceStartup + PollSeconds;

                if (done.Status == TaskStatus.RanToCompletion)
                {
                    Lobby.Take(done.Result);
                }

                return;
            }

            if (Time.realtimeSinceStartup < _nextPoll)
            {
                return;
            }

            LobbyDirectory folder = Lobby.Folder;
            int stage = Lobby.Stage;

            _reading = Task.Run(() => folder.Read(stage));
        }

        public void LeaveTheLobby()
        {
            _reading = null;
            enabled = false;
            _root.ReturnToMenu();
        }

        public void PollNow()
        {
            if (Mode != RunMode.Waiting || Lobby == null)
            {
                return;
            }

            if (Lobby.Step == LobbyStep.Writing || Lobby.Step == LobbyStep.Waiting)
            {
                _reading = null;
                Lobby.Take(Lobby.Folder.Read(Lobby.Stage));
            }

            while (Lobby.Step == LobbyStep.Settling)
            {
                Lobby.Settle(int.MaxValue);
            }

            if (Lobby.Step == LobbyStep.Ready)
            {
                Resolve();
            }

            FollowAll();
        }

        private void SettleForAFrame()
        {
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

            while (Lobby.Step == LobbyStep.Settling && clock.Elapsed.TotalMilliseconds < SettleMillisecondsPerFrame)
            {
                Lobby.Settle(SettleTicksPerStep);
            }
        }

        private void Resolve()
        {
            BuildPhase phase = Lobby.Phase;
            RoundReport report;

            try
            {
                report = Lobby.Advance();
            }
            catch (Exception fault) when (!(fault is OutOfMemoryException))
            {
                Lobby.Fail(fault);

                return;
            }

            _decisions.Add(phase);
            _rounds.Add(report);

            _opponents.Clear();

            foreach (LobbyMember other in Lobby.Lobby.FieldAt(Run.Round).Others)
            {
                _opponents.Add(other.Player);
            }

            Opponent = 0;
            _marks.Clear();

            if (_opponents.Count > 0)
            {
                Show(TheDefence);

                Mode = RunMode.Watching;
            }
            else if (Run.IsOver)
            {
                Finish();
            }
            else
            {
                Scored();
            }

            FollowAll();
        }

        private void Scored()
        {
            TakeScore();

            Mode = RunMode.Scoring;
        }

        private void TakeScore()
        {
            try
            {
                Score = Lobby.Lobby.Score();
                ScoreProblem = null;
            }
            catch (Exception fault) when (!(fault is OutOfMemoryException))
            {
                Score = null;
                ScoreProblem = LobbySession.WentWrong + fault.Message;
            }
        }

        public void Pick(int opponent)
        {
            if (Mode != RunMode.Watching || opponent < 0 || opponent >= _opponents.Count || opponent == Opponent)
            {
                return;
            }

            Remember();
            _root.EndMatch();
            Opponent = opponent;
            Show(WatchingAttack);

            Switch.Follow();
        }

        public void Watch(bool attacking)
        {
            if (Mode != RunMode.Watching || attacking == WatchingAttack)
            {
                return;
            }

            Remember();
            _root.EndMatch();
            Show(attacking);

            Switch.Follow();
        }

        private void Remember()
        {
            if (_root.Playback != null)
            {
                _marks[(ShownOpponent, WatchingAttack)] = _root.Playback.Mark();
            }
        }

        private int ShownOpponent => InLobby ? Opponent : WatchedOpponent;

        private WatchPlan WatchedDefence =>
            Mode == RunMode.Watching && !WatchingAttack && Run.Round > 0 && _root.Playback != null
                ? _root.Playback.Plan
                : null;

        public int HealthBeforeTheRound
        {
            get
            {
                IReadOnlyList<RoundOutcome> rounds = Run.Outcome.Rounds;
                long taken = 0;

                for (int round = 0; round < rounds.Count - 1; round++)
                {
                    taken += rounds[round].LeakCostTaken;
                }

                int pool = Run.Outcome.HealthPoolGold;

                return taken >= pool ? 0 : pool - (int)taken;
            }
        }

        public int HealthOnScreen
        {
            get
            {
                WatchPlan plan = WatchedDefence;

                if (plan == null)
                {
                    return Run.Health;
                }

                int before = HealthBeforeTheRound;
                int after = Run.Health;
                int tick = _root.Playback.Tick;

                if (plan.Leaks == 0)
                {
                    return tick >= plan.FinalTick ? after : before;
                }

                return before - (int)((long)(before - after) * plan.LeakedBy(tick) / plan.Leaks);
            }
        }

        public float LeakPulse
        {
            get
            {
                WatchPlan plan = WatchedDefence;

                return plan == null ? 0f : plan.PulseAt(_root.Playback.Tick, _root.Playback.Alpha);
            }
        }

        public bool Remembers(bool attacking) => _marks.ContainsKey((ShownOpponent, attacking));

        /// <summary>
        /// Puts one direction of the round just resolved on screen. The one
        /// place a watched match is asked for, so the two ways into watch mode
        /// -- committing a round and switching the view of one -- cannot become
        /// two statements of what a watched match is.
        /// </summary>
        private void Show(bool attacking)
        {
            _root.BeginWatching(
                Run.MatchAt(Run.Round - 1, ShownOpponent, attacking),
                Run.Types,
                _art,
                _marks.TryGetValue((ShownOpponent, attacking), out PlaybackMark mark) ? mark : (PlaybackMark?)null);
            _root.MatchView.Sounds.Attacking = attacking;
            _root.Meter.Title = attacking ? DamageMeter.TheirTowers : DamageMeter.YourTowers;
            _root.Director.Shakes = !attacking;

            // Last, for the reason the mode is written last: a refusal above
            // this has to leave the loop naming the direction that is actually
            // drawn rather than one nothing put up.
            WatchingAttack = attacking;
        }

        /// <summary>
        /// Leaves the watched match: on to the next round's build phase, or to
        /// the end frame where the run has stopped.
        /// </summary>
        public void GoOn()
        {
            if (Puzzle != null)
            {
                GoOnInPuzzle();

                return;
            }
            if (Mode == RunMode.Watching && !Run.IsOver)
            {
                _root.EndMatch();
                WatchingAttack = TheDefence;

                if (InLobby)
                {
                    Scored();
                }
                else
                {
                    Mode = RunMode.Scoring;
                }

                FollowAll();

                return;
            }

            if (Mode != RunMode.Watching && Mode != RunMode.Scoring)
            {
                return;
            }

            if (Mode == RunMode.Watching)
            {
                _root.EndMatch();
            }

            // The next round opens on its defence whatever this one was left
            // showing, so switching is a decision about one round rather than a
            // setting that follows the run.
            WatchingAttack = TheDefence;

            if (Run.IsOver)
            {
                Finish();
            }
            else
            {
                OpenBuildPhase();

                Mode = RunMode.Building;
            }

            FollowAll();
        }

        private void OpenBuildPhase() => OpenBuildPhase(null);

        private void OpenBuildPhase(BuildPhase answer)
        {
            ComposedRound round = ComposedRound.For(Run);
            ComposedRound shown = null;

            if (Puzzle != null)
            {
                if (Puzzle.Puzzle.Kind == PuzzleKind.Hold)
                {
                    round.HoldAgainst(Puzzle.Setup);
                    shown = ComposedRound.Showing(Run, Puzzle.Setup);
                }
                else
                {
                    round.BreakAgainst(Puzzle.DefenseBoard, Puzzle.Setup.Orders, Puzzle.Puzzle.Sends);
                }

                if (answer != null)
                {
                    round.Adopt(answer);
                }

                if (Verdict != null)
                {
                    round.Review(Verdict.Run);
                }
            }

            _ = round.LastRound;
            LastForecast = null;
            ForecastNames = Array.Empty<string>();
            _root.BeginBuilding(round, _art, Header == null ? null : Header.Document, shown);
        }

        public PuzzleEntry Puzzle { get; private set; }

        public PuzzleVerdict Verdict { get; private set; }

        public BuildPhase Tried { get; private set; }

        public bool SavedBest { get; private set; }

        public string SaveProblem { get; private set; }

        public PuzzleScores Scores { get; private set; }

        private void CommitPuzzle(BuildPhase phase)
        {
            PuzzleVerdict verdict = Puzzle.Round.Judge(phase);
            SoundDirector.Play(Sound.Commit);

            Verdict = verdict;
            Tried = phase;
            Run = verdict.Run;
            Scores = null;
            _decisions.Clear();
            _rounds.Clear();
            _decisions.Add(phase);
            _rounds.Add(verdict.Report);
            SaveBest(verdict);

            _root.EndBuilding();
            _marks.Clear();
            Show(Puzzle.Puzzle.Kind == PuzzleKind.Break);

            Mode = RunMode.Watching;

            FollowAll();
        }

        private void SaveBest(PuzzleVerdict verdict)
        {
            try
            {
                SavedBest = Puzzle.Record(verdict);
                SaveProblem = null;
            }
            catch (Exception fault) when (fault is System.IO.IOException || fault is UnauthorizedAccessException)
            {
                SavedBest = false;
                SaveProblem = fault.Message;
            }
        }

        private void GoOnInPuzzle()
        {
            if (Mode == RunMode.Watching)
            {
                _root.EndMatch();
                WatchingAttack = TheDefence;
                Scores = ReadScores();
                Mode = RunMode.Scoring;
                FollowAll();
            }
            else if (Mode == RunMode.Scoring)
            {
                Retry();
            }
        }

        private PuzzleScores ReadScores()
        {
            try
            {
                return Puzzle.Scores();
            }
            catch (Exception fault) when (fault is System.IO.IOException || fault is UnauthorizedAccessException)
            {
                return null;
            }
        }

        public void Retry() => Again(Tried);

        public void Reset() => Again(null);

        public void ShowPar()
        {
            if (Puzzle != null && Puzzle.ShowsPar)
            {
                Again(Puzzle.ParAnswer);
            }
        }

        public void BackToList()
        {
            MainMenu.OpenPuzzlesNext = true;
            _root.ReturnToMenu();
        }

        private void Again(BuildPhase answer)
        {
            if (Puzzle == null || (Mode != RunMode.Scoring && Mode != RunMode.Watching))
            {
                return;
            }

            if (Mode == RunMode.Watching)
            {
                _root.EndMatch();
            }

            WatchingAttack = TheDefence;
            Run = _afresh();
            OpenBuildPhase(answer);

            Mode = RunMode.Building;

            FollowAll();
        }

        /// <summary>
        /// The end of the run: what it came to, and the session proved and
        /// written.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The write is the client's and the proving is the simulation's:
        /// <c>System.IO</c> is a banned namespace in <c>sim</c>, so a session
        /// that agreed hands back a script and where it lands is whoever is
        /// holding it. A disagreement hands back no script at all, so there is
        /// nothing here that could write one by ignoring the sentence.
        /// </para>
        /// <para>
        /// <b>An agreeing session's rounds go into the pool as well, which is
        /// what closes the loop.</b> A run draws its opponents out of a folder
        /// and adds its own rounds back to it, so the population grows by being
        /// played. It is gated on the same agreement the script is: a run whose
        /// record does not play back to what the player was shown is a run
        /// nobody can reproduce, and a pool of those could not be checked
        /// against anything.
        /// </para>
        /// </remarks>
        private void Finish()
        {
            Mode = RunMode.Over;

            if (InLobby)
            {
                TakeScore();
                LobbyEnding = Run.Outcome.ToString();

                return;
            }

            Proved = ProvedSession.Of(_decisions, _rounds, Run, _afresh);
            ScriptPath = WrittenRun.Written(Proved, Run, _directory);

            Stored = ScriptPath == null
                ? new string[0]
                : WrittenRun.Stored(Run, _root.Map, Run.Types, _root.PoolDirectory);

            EndingText = Run.Outcome.ToString() + "\n\n" + WrittenRun.Wording(Proved, ScriptPath);
        }
    }
}
