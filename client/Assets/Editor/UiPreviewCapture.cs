using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace View.Editor
{
    /// <summary>
    /// Renders candidate chrome to PNGs, so a layout can be chosen by looking at
    /// it rather than by reading a description of it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The same argument as <see cref="ArtPreviewCapture"/>, one seam
    /// over.</b> Art is never picked from a filename here because "Idle_A" and
    /// "Skeletons_Idle" are the same string to everyone and two different poses
    /// to nobody. A layout has the identical failure: "the purse goes in the
    /// header" and "the purse goes over the palette" are two sentences that
    /// agree with each other and two screens that do not. This is the thing put
    /// in front of the developer so the choosing is a choice.
    /// </para>
    /// <para>
    /// <b>It draws the real chrome over the real board.</b> The playfield is a
    /// real <see cref="MatchRoot"/> on the committed map, the run is a real
    /// <see cref="RunLoop"/> holding a real <see cref="ComposedRound"/>, and the
    /// prices, names and purse on screen are what the content files say. A
    /// mockup with invented numbers on it is a picture of a game this project
    /// does not ship, and the numbers are most of what a build phase looks
    /// like.
    /// </para>
    /// <para>
    /// <b>These are documentation, not an oracle</b> — the call
    /// <c>docs/frames/README.md</c> already makes for match frames. Nothing
    /// compares a sheet to anything and nothing fails if one changes. What
    /// catches broken chrome is <c>Tests.PlayMode/ChromeLayoutTests</c>.
    /// </para>
    /// <para>
    /// <b>It runs in play mode, and that is measured rather than chosen.</b> In
    /// an edit-mode batchmode editor a runtime panel never lays out: a bar built
    /// there resolves to <c>NaN</c> by <c>NaN</c> and renders zero pixels. In
    /// play mode the same bar measures 399 by 199.5 and draws. So this enters
    /// play mode, which is also why it must not be launched with <c>-quit</c> —
    /// it exits the editor itself when the last sheet is written.
    /// </para>
    /// <para>
    /// <b>Everything is drawn to one render texture, because a batchmode screen
    /// cannot be photographed.</b> <see cref="ScreenCapture"/> returns null
    /// there and <see cref="Screen.SetResolution"/> is ignored. So the camera
    /// and every bar are pointed at a single texture at the sheet's own size:
    /// the camera clears it and draws the board, the bars draw over it without
    /// clearing, and the frame composites itself exactly as it would on a
    /// screen.
    /// </para>
    /// <para>
    /// <b>And the play mode resolution is set as well as the texture, which
    /// looks redundant and is not.</b> A batchmode editor's screen is 640 by
    /// 480, and <see cref="RuntimePanelUtils.CameraTransformWorldToPanel"/> —
    /// which is how the upgrade offer finds the hex it is pinned to — reads that
    /// screen rather than the surface being rendered. Left at 640 by 480 the
    /// ladder lands 44 pixels above the top of a 900-pixel sheet, and what gets
    /// written is a perfectly reasonable-looking build phase with no offer on
    /// it. <see cref="PlayModeWindow.SetCustomRenderingResolution"/> is what
    /// moves it; <see cref="Screen"/> goes on reporting 640 by 480 for the rest
    /// of that frame, so the evidence that it worked is the offer's own
    /// position and not what the screen says.
    /// </para>
    /// <para>
    /// <b>One surface rather than two, and that is a correctness matter and not
    /// a tidiness one.</b> The upgrade offer is pinned to a hex by converting a
    /// world point through the camera and then into panel coordinates, so it is
    /// only in the right place when the camera's pixel rect and the panel's
    /// target are the same surface. Rendering the board to one texture and the
    /// bars to another put the ladder 44 pixels above the top of the sheet,
    /// which reads as chrome that does not work rather than as a capture that
    /// does not.
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    public static class UiPreviewCapture
    {
        private const string SpecArgument = "-uiPreviewSpec";

        /// <summary>
        /// Where the spec path is left for the other side of the domain reload
        /// that entering play mode performs. <see cref="SessionState"/> rather
        /// than a static, because a static is exactly what that reload clears.
        /// </summary>
        private const string SpecKey = "UiPreviewCapture.Spec";

        private const string PendingKey = "UiPreviewCapture.Pending";

        /// <summary>
        /// The aspect every sheet is rendered at, and the aspect the camera is
        /// framed for. Chrome is anchored to the bottom and top edges of a
        /// 16-by-9 panel, so a square sheet would be a picture of a window
        /// nobody plays in.
        /// </summary>
        private const float FrameAspect = 16f / 9f;

        private static float _aspect = FrameAspect;

        /// <summary>
        /// How many frames a shot is left to settle before it is read.
        /// </summary>
        /// <remarks>
        /// A runtime panel lays out when it is updated, so a capture taken on
        /// the frame the bars were built reads zero off every one of them — the
        /// same reason <c>ChromeLayoutTests</c> yields twice before it asserts.
        /// Eight rather than two because a panel pointed at a render texture has
        /// to repaint into it as well as lay out, and a settle that is too short
        /// fails as an empty sheet, which looks like a layout that drew nothing.
        /// </remarks>
        private const int SettleFrames = 8;

        private static Spec _spec;

        private static IDisposable _motion;

        private static Manifest _manifest;

        private static List<string> _failures;

        private static int _shot;

        private static int _frames;

        private static GameObject _host;

        /// <summary>The one surface a sheet is drawn on: board first, bars over it.</summary>
        private static RenderTexture _sheet;

        private static readonly List<PanelSettings> _redirected = new List<PanelSettings>();

        /// <summary>This shot's bars, kept so the last frame can repaint them.</summary>
        private static readonly List<UIDocument> _bars = new List<UIDocument>();

        static UiPreviewCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        /// <summary>
        /// What a candidate layout implements. Named in a spec by type name and
        /// found by reflection, so a candidate can be a scratch file staged into
        /// the project for one run and deleted afterwards — nothing unchosen is
        /// hard-coded here. A candidate that is waiting on a sitting lives
        /// under <c>Editor/ChromeCandidates/</c> beside the sheets it drew,
        /// the way a candidate art file lives beside its frames, and comes
        /// out when the sitting has signed — as #282's did when #285 signed.
        /// </summary>
        public interface IUiPreviewLayout
        {
            /// <summary>
            /// Rearranges, replaces or adds to the chrome the run has already
            /// put up. Called after the state below has been applied, so what it
            /// is handed is a build phase with real money spent on it.
            /// </summary>
            void Build(MatchRoot root, RunLoop loop);
        }

        [Serializable]
        private sealed class Spec
        {
            /// <summary>Absolute directory the PNGs and the manifest are written to.</summary>
            public string outDir;

            /// <summary>Pixel width of a sheet. Height follows from the aspect.</summary>
            public int width = 1600;

            public int height;

            public ShotSpec[] shots = Array.Empty<ShotSpec>();
        }

        [Serializable]
        private sealed class ShotSpec
        {
            public string id;

            public string label;

            /// <summary>
            /// Which moment of a run to draw: <c>build</c>, <c>build-placed</c>,
            /// <c>build-hover</c>, <c>build-wheel</c> or <c>build-offer</c>. See
            /// <see cref="ApplyState"/>.
            /// </summary>
            public string state = "build";

            /// <summary>
            /// The <see cref="IUiPreviewLayout"/> to run, by type name. Empty
            /// means the chrome the game ships, which is the baseline every
            /// candidate is being compared against.
            /// </summary>
            public string candidate;

            /// <summary>
            /// The tower a composed state buys, by its label in
            /// <c>content/units.txt</c>. Empty means the cheapest thing the
            /// opening purse can afford.
            /// </summary>
            /// <remarks>
            /// It is named rather than inferred because which tower is standing
            /// decides what the chrome has to draw: the ladder has one edge in
            /// it today, so a shot of the upgrade offer is a shot of an archer
            /// and of nothing else. A tool that picked for you would produce a
            /// sheet with no offer on it and no way to tell why.
            /// </remarks>
            public string place;

            public string upgrade;

            public int wave = 1;

            public string cell;

            public int hover = -1;

            public int creeps = 2;

            public string lobby;

            public string name = "ana";

            public int players = 2;

            public int withheld;

            public int back;

            public bool towers;

            public int seed;

            public string notes;
        }

        [Serializable]
        private sealed class Manifest
        {
            public List<ManifestShot> shots = new List<ManifestShot>();
        }

        [Serializable]
        private sealed class ManifestShot
        {
            public string id;
            public string label;
            public string state;
            public string candidate;
            public int wave;
            public string png;
            public string notes;
        }

        public static void Run()
        {
            using var motion = ChromeMotion.Stop();
            string specPath = BatchArguments.Value(SpecArgument);

            if (string.IsNullOrEmpty(specPath))
            {
                throw new InvalidDataException("UiPreviewCapture needs " + SpecArgument + " <path>.");
            }

            if (!File.Exists(specPath))
            {
                throw new FileNotFoundException("No spec at " + specPath, specPath);
            }

            SessionState.SetString(SpecKey, Path.GetFullPath(specPath));
            SessionState.SetBool(PendingKey, true);

            Debug.Log("UiPreviewCapture: entering play mode for " + specPath);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false))
            {
                return;
            }

            // Cleared first: a shot that throws must not leave a play-mode entry
            // armed for whatever the developer opens the editor for next.
            SessionState.SetBool(PendingKey, false);

            _motion = ChromeMotion.Stop();

            try
            {
                _spec = JsonUtility.FromJson<Spec>(File.ReadAllText(SessionState.GetString(SpecKey, string.Empty)));

                if (_spec == null || _spec.shots == null || _spec.shots.Length == 0)
                {
                    throw new InvalidDataException("The spec names no shots.");
                }

                // Relative to the repository rather than to whatever directory
                // the editor was launched from, so a committed spec means the
                // same place wherever it is run from.
                _spec.outDir = Path.GetFullPath(
                    Path.IsPathRooted(_spec.outDir)
                        ? _spec.outDir
                        : Path.Combine(Application.dataPath, "..", "..", _spec.outDir));

                Directory.CreateDirectory(_spec.outDir);

                int width = Mathf.Max(320, _spec.width);
                int height = _spec.height > 0 ? _spec.height : Mathf.Max(1, Mathf.RoundToInt(width / FrameAspect));
                _aspect = (float)width / height;

                // The screen as well as the texture. See the note on this class:
                // the offer is pinned through a conversion that reads the screen,
                // and a batchmode screen is 640 by 480 until this is called.
                PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "UI preview");

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.38f, 1f);

                _sheet = new RenderTexture(width, height, 24) { name = "UiPreviewSheet" };
                _sheet.Create();

                _manifest = new Manifest();
                _failures = new List<string>();
                _shot = 0;

                BeginShot();
                EditorApplication.update += Tick;
            }
            catch (Exception error)
            {
                Debug.LogError("UiPreviewCapture: could not start -- " + error);
                RestoreMotion();
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Stands a whole playfield up for one shot, applies its state and hands
        /// it to its candidate.
        /// </summary>
        /// <remarks>
        /// A playfield per shot rather than one reused across all of them: a
        /// build phase is a purse being spent, so a shot that ran after another
        /// would be drawing whatever money the one before it left behind.
        /// </remarks>
        private static void BeginShot()
        {
            ShotSpec shot = _spec.shots[_shot];

            _host = new GameObject("UiPreviewRoot");
            _redirected.Clear();
            _bars.Clear();

            ReplayBundle record = StreamingContent.ReadRecordedMatch();

            var root = _host.AddComponent<MatchRoot>();
            // The tiles and scenery the scene carries. Without them the sheet
            // draws the blockout, which on a board with tiers is a flat hexagon
            // with no sides and shows the background through every step.
            root.Build(record.Map, MatchSceneBuilder.Tiles(), MatchSceneBuilder.Scenery(), MatchSceneBuilder.Dressing());

            RunLoop loop = OpensOnTheWrapper(shot) ? null
                : IsPuzzle(shot) ? root.BeginPuzzle(PuzzleFor(shot), MatchSceneBuilder.Art())
                : IsLobby(shot) ? root.BeginLobbyRun(SeedOf(shot, record), LobbySeatFor(shot), MatchSceneBuilder.Art(), shot.seed > 0)
                : root.BeginRun(SeedOf(shot, record), RunFolder(shot), MatchSceneBuilder.Art(), shot.seed > 0);

            Camera camera = root.CameraRig.Camera;
            camera.backgroundColor = SceneFraming.BackgroundColor;

            // Framed for the sheet rather than for whatever aspect a headless
            // editor reports, which is 640 by 480 and never rendered.
            camera.aspect = _aspect;

            // Pointed at the sheet for the whole shot rather than for the read,
            // because the offer is positioned off the camera's pixel rect every
            // frame -- and until this line that rect is the batchmode screen,
            // 640 by 480, which is neither the sheet's size nor its shape.
            camera.targetTexture = _sheet;

            root.CameraRig.Reframe(root.Floor.WorldBounds);
            root.CameraRig.PointAt(
                SceneFraming.CameraDefaultYawDegrees,
                SceneFraming.CameraDefaultPitchDegrees,
                root.CameraRig.FramedDistance);

            if (loop == null)
            {
                OpenWrapper(shot, root, record.Seed);
            }
            else if (IsPuzzle(shot))
            {
                ApplyPuzzle(shot, root, loop);
            }
            else
            {
                PlayTo(root, loop, shot.wave);
                ApplyState(shot, root, loop);

                if (shot.state != "build-celebrate" && loop.Header != null)
                {
                    loop.Header.DismissCelebration();
                }
            }

            ApplyCandidate(shot, root, loop);

            Redirect(root, loop);

            _frames = 0;
        }

        private static void PlayTo(MatchRoot root, RunLoop loop, int wave)
        {
            if (wave < 1)
            {
                throw new InvalidDataException(
                    "A shot's wave is " + wave + ". The opening round is 1, and there is nothing "
                    + "before it.");
            }

            while (loop.Wave < wave)
            {
                int played = loop.Wave;
                PlayOneRound(root, loop);

                if (loop.Run.IsOver)
                {
                    throw new InvalidOperationException(
                        "The run ended at wave " + played + " (" + loop.Run.Outcome + "), so wave "
                        + wave + " is not a round it ever composes. The scripted player lost the "
                        + "board before the shot.");
                }

                GoOnToTheNextRound(loop);
            }
        }

        private static void GoOnToTheNextRound(RunLoop loop)
        {
            do
            {
                loop.GoOn();
            }
            while (loop.Mode == RunMode.Scoring);
        }

        private static bool IsLobby(ShotSpec shot) => shot.state.StartsWith("lobby-", StringComparison.Ordinal);

        private static LobbySeat LobbySeatFor(ShotSpec shot)
        {
            string source = Path.Combine(Path.GetTempPath(), shot.lobby ?? string.Empty);
            string folder = Path.Combine(Path.GetTempPath(), "UiPreviewCapture-lobby");

            if (string.IsNullOrWhiteSpace(shot.lobby) || !Directory.Exists(source))
            {
                throw new InvalidDataException(
                    "A lobby shot reads its other players from " + source + ", which is not there. "
                    + "tools/capture-lobby.ps1 fills it with tools/seed-lobby.ps1 before it captures.");
            }

            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            Directory.CreateDirectory(folder);

            var bots = new SortedSet<string>(StringComparer.Ordinal);

            foreach (string path in Directory.GetFiles(source, "*" + LobbyNaming.Extension))
            {
                if (LobbyNaming.TryParse(Path.GetFileName(path), out string bot, out _))
                {
                    bots.Add(bot);
                }
            }

            var seated = new List<string>(bots);

            if (seated.Count < shot.players - 1)
            {
                throw new InvalidDataException(
                    source + " holds " + seated.Count + " players, and the shot sits " + (shot.players - 1)
                    + " beside its own.");
            }

            seated = seated.GetRange(0, shot.players - 1);

            for (int index = 0; index < seated.Count; index++)
            {
                bool held = index >= seated.Count - shot.withheld;

                for (int stage = RoundRecord.FirstStage; stage <= shot.wave; stage++)
                {
                    if (held && stage == shot.wave)
                    {
                        continue;
                    }

                    string name = LobbyNaming.FileName(seated[index], stage);
                    File.Copy(Path.Combine(source, name), Path.Combine(folder, name));
                }
            }

            return new LobbySeat(shot.name, folder, Lobby.SmallestLobby);
        }

        private static void PlayToTheEnd(MatchRoot root, RunLoop loop)
        {
            while (loop.Mode != RunMode.Over)
            {
                PlayOneRound(root, loop);
                GoOnToTheNextRound(loop);
            }
        }

        private static void PlayOneRound(MatchRoot root, RunLoop loop) => PlayOneRound(root, loop, null);

        private static readonly int[] OrderedTicks = { 300, 420 };

        private static TimedOrder OrderOnTheRoad(ComposedRound round, int orderId, int along, int tick)
        {
            Hex.ToOddRowOffset(round.Map.Route[Mathf.Min(along, round.Map.Route.Count - 1)], out int column, out int row);

            return TimedOrder.Of(orderId, column, row, tick);
        }

        private static void Ordered(MatchRoot root, RunLoop loop, int first, int second, int seekTo, bool sheet)
        {
            int along = root.Composing.Map.Route.Count / 3;

            PlayOneRound(root, loop, round =>
            {
                round.Order(OrderOnTheRoad(round, first, along, OrderedTicks[0]));
                round.Order(OrderOnTheRoad(round, second, along + 4, OrderedTicks[1]));
            });

            if (sheet)
            {
                loop.GoOn();
                loop.Sheet.Follow();
                VisualElement section = loop.Sheet.Orders.Root;
                section.schedule.Execute(() => section.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(section));

                return;
            }

            root.Playback.SeekTo(seekTo);
            root.Playback.IsPaused = true;
        }

        private static void OrderPlaced(MatchRoot root, RunLoop loop)
        {
            ComposedRound round = root.Composing;

            SendOneOfEach(root);
            TimedOrder order = OrderOnTheRoad(round, 1, round.Map.Route.Count / 3, 0);
            round.Order(TimedOrder.Of(order.OrderId, order.Column, order.Row, round.DefaultTickAt(order.Column, order.Row) + 60));
            round.Point(order.Column, order.Row);
            loop.Orders.Follow();
            root.Pointer.Orders.Follow();
        }

        private static void PlayOneRound(MatchRoot root, RunLoop loop, Action<ComposedRound> orders)
        {
            ComposedRound round = root.Composing;

            foreach (BuildAction action in CoverThenUpgradeBot.Decide(loop.Run))
            {
                round.Do(action);
            }

            root.Building.Follow();
            SendOneOfEach(root);
            orders?.Invoke(round);

            loop.Commit();

            if (loop.InLobby)
            {
                loop.PollNow();

                if (loop.Mode == RunMode.Waiting)
                {
                    throw new InvalidOperationException(
                        "Wave " + loop.Wave + " is still waiting at the barrier (" + loop.Lobby.Barrier
                        + (loop.Lobby.Problem == null ? string.Empty : "; " + loop.Lobby.Problem)
                        + "), so the shot cannot play past it.");
                }
            }
        }

        private static void ComposeAndCommit(MatchRoot root, RunLoop loop)
        {
            foreach (BuildAction action in CoverThenUpgradeBot.Decide(loop.Run))
            {
                root.Composing.Do(action);
            }

            root.Building.Follow();
            SendOneOfEach(root);

            loop.Commit();
            loop.PollNow();
        }

        private static bool OpensOnTheWrapper(ShotSpec shot) =>
            shot.state == "menu" || shot.state == "settings" || shot.state == "pause" || shot.state == "puzzle-list";

        private static bool IsPuzzle(ShotSpec shot) => shot.state.StartsWith("puzzle-", StringComparison.Ordinal) && shot.state != "puzzle-list";

        private const string PuzzlePlayer = "ana";

        private static string PuzzleFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "UiPreviewCapture-puzzles");

            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            return PuzzleShelf.SolutionsIn(folder);
        }

        private static PuzzleEntry PuzzleFor(ShotSpec shot)
        {
            int id = Math.Max(1, shot.seed);
            string folder = PuzzleFolder();
            var found = PuzzleShelf.Texts(PuzzleShelf.Directory).First(text => text.Source == Puzzle.FileNameOf(id));
            PuzzleEntry entry = PuzzleEntry.Of(found.Source, found.Text, found.Par, PuzzleShelf.Content(), folder, PuzzlePlayer);

            if (shot.state == "puzzle-solved")
            {
                Directory.CreateDirectory(folder);
                BuildPhase par = entry.ParAnswer;
                File.WriteAllText(Path.Combine(folder, PuzzleSolution.FileNameOf(id, "ben")), PuzzleSolution.Of(entry.Puzzle, "ben", par).ToText());
                File.WriteAllText(Path.Combine(folder, PuzzleSolution.FileNameOf(id, "cy")), PuzzleSolution.Of(entry.Puzzle, "cy", Worse(entry, par, 1)).ToText());
                File.WriteAllText(Path.Combine(folder, PuzzleSolution.FileNameOf(id, "dee")), PuzzleSolution.Of(entry.Puzzle, "dee", Worse(entry, par, 2)).ToText());
            }

            entry.ReadBest();

            return entry;
        }

        private static LaunchSettings PuzzleLaunch()
        {
            string lobby = Path.GetDirectoryName(PuzzleFolder());
            var launch = new LaunchSettings { LobbyFolder = lobby };
            string folder = PuzzleShelf.SolutionsIn(lobby);
            string player = PuzzleShelf.PlayerOf(launch);
            PuzzleContent content = PuzzleShelf.Content();
            var texts = PuzzleShelf.Texts(PuzzleShelf.Directory);

            for (int index = 0; index < 3; index++)
            {
                PuzzleEntry entry = PuzzleEntry.Of(texts[index].Source, texts[index].Text, texts[index].Par, content, folder, player);
                BuildPhase answer = index == 1 || entry.Puzzle.Kind == PuzzleKind.Break ? entry.ParAnswer : Worse(entry, entry.ParAnswer, index);
                entry.Record(entry.Round.Judge(answer));
            }

            return launch;
        }

        private static BuildPhase Worse(PuzzleEntry entry, BuildPhase par, int steps)
        {
            Run run = entry.Round.Fresh();
            ComposedRound round = ComposedRound.For(run);
            round.HoldAgainst(entry.Setup);
            round.Adopt(par);

            for (int step = 0; step < steps; step++)
            {
                BuildAction? extra = Extra(round);

                if (extra == null)
                {
                    break;
                }

                round.Do(extra.Value);
            }

            return round.Phase;
        }

        private static BuildAction? Extra(ComposedRound round)
        {
            foreach (UnitType tower in round.Palette)
            {
                for (int row = 0; row < round.Map.Height; row++)
                {
                    for (int column = 0; column < round.Map.Width; column++)
                    {
                        BuildAction place = BuildAction.Of(ActionKind.Place, tower.Id, column, row);

                        if (round.Allows(place))
                        {
                            return place;
                        }
                    }
                }
            }

            return null;
        }

        private static void ApplyPuzzle(ShotSpec shot, MatchRoot root, RunLoop loop)
        {
            loop.Header.DismissCelebration();

            switch (shot.state)
            {
                case "puzzle-build":
                    break;

                case "puzzle-break-sent":
                    root.Wave.Open(0);
                    root.Wave.Choose(root.Composing.Sendable(0)[0]);
                    root.Wave.Increase(0);
                    root.Wave.Increase(0);
                    root.Wave.Close();
                    break;

                case "puzzle-solved":
                    root.Composing.Adopt(loop.Puzzle.ParAnswer);
                    loop.Press();
                    loop.Press();
                    loop.Sheet.Follow();
                    break;

                case "puzzle-failed":
                    loop.Press();
                    loop.Press();
                    loop.Sheet.Follow();
                    break;

                default:
                    throw new InvalidDataException("No puzzle state called '" + shot.state + "'.");
            }
        }

        private static string RunFolder(ShotSpec shot) =>
            shot.state == "over" ? EmptiedOverFolder() : Path.GetTempPath();

        private static string EmptiedOverFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "UiPreviewCapture-over");

            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            return folder;
        }

        private static void OpenWrapper(ShotSpec shot, MatchRoot root, ulong seed)
        {
            MainMenu menu = root.OpenMenu(
                seed,
                MatchSceneBuilder.Art(),
                shot.state == "pause" ? new LaunchSettings { LobbyFolder = Path.GetTempPath() }
                : shot.state == "puzzle-list" ? PuzzleLaunch()
                : new LaunchSettings());

            if (shot.state == "settings")
            {
                menu.OpenSettings();
            }

            if (shot.state == "puzzle-list")
            {
                menu.OpenPuzzles();
                menu.Puzzles.WaitUntilRead();
            }

            if (shot.state == "pause")
            {
                menu.StartRun();
                menu.Pause();
            }
        }

        private static void SendOneOfEach(MatchRoot root)
        {
            ComposedRound round = root.Composing;

            foreach (UnitType creep in round.Roster)
            {
                int index = round.Slots.Count;

                if (!Offered(round.Sendable(index), creep))
                {
                    continue;
                }

                root.Wave.Open(index);
                root.Wave.Choose(creep);
            }

            root.Wave.Close();
        }

        private static bool Offered(IReadOnlyList<UnitType> sendable, UnitType creep)
        {
            foreach (UnitType offered in sendable)
            {
                if (offered.Id == creep.Id)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Puts the run into the moment this shot is about.
        /// </summary>
        /// <remarks>
        /// Every state here is reached through the same methods the pointer goes
        /// through — <see cref="ComposedRound.Do"/> and
        /// <see cref="BuildInput.Open"/> — so a state that the rules would
        /// refuse a player is a state this cannot reach either. A sheet showing
        /// an arrangement the game cannot produce is worse than no sheet, since
        /// it gets chosen and then cannot be built.
        /// </remarks>
        private static void ApplyState(ShotSpec shot, MatchRoot root, RunLoop loop)
        {
            switch (shot.state)
            {
                case "build":
                    return;

                case "over":
                    PlayToTheEnd(root, loop);
                    return;

                case "lobby-wait":
                    ComposeAndCommit(root, loop);
                    return;

                case "watch":
                    PlayOneRound(root, loop);
                    root.Playback.SeekTo(root.Playback.FinalTick / 3);
                    root.Playback.IsPaused = true;
                    return;

                case "watch-leak":
                    PlayOneRound(root, loop);
                    root.Playback.SeekTo(Mathf.Max(0, root.Playback.Plan.FirstLeakTick));
                    root.Playback.IsPaused = true;
                    return;

                case "lobby-watch":
                    PlayOneRound(root, loop);
                    loop.Pick(loop.Opponents.Count - 1);
                    return;

                case "lobby-score":
                    PlayOneRound(root, loop);
                    loop.GoOn();
                    ReviewEarlier(loop, shot);
                    return;

                case "score":
                    PlayOneRound(root, loop);
                    loop.GoOn();
                    ReviewEarlier(loop, shot);
                    return;

                case "build-placed":
                    Place(root, shot, out _, out _);
                    Send(root, shot.creeps);
                    return;

                case "build-hover":
                    Place(root, shot, out _, out _);

                    // Two, and the number is the purse again. A hex lights only
                    // where the rules would take a tower, so a state that had
                    // spent the last of the gold on creeps refuses to hover at
                    // all -- correctly, and uselessly for a sheet about
                    // hovering.
                    Send(root, 2);
                    Hover(root);
                    return;

                case "build-offer":
                    Place(root, shot, out int column, out int row);
                    OpenWheel(root, shot, column, row);
                    return;

                case "build-creep-card":
                    Place(root, shot, out _, out _);
                    Send(root, shot.creeps);
                    root.Wave.Inspect(Mathf.Max(0, shot.hover));
                    return;

                case "build-creep-list":
                    Place(root, shot, out _, out _);
                    Send(root, shot.creeps);
                    root.Wave.Open(root.Composing.Slots.Count);
                    root.Wave.InspectChoice(Mathf.Max(0, shot.hover));
                    return;

                case "build-celebrate":
                    loop.Header.Follow();
                    return;

                case "watch-resume":
                    PlayOneRound(root, loop);
                    root.Playback.SeekTo(root.Playback.FinalTick / 2);
                    root.Playback.IsPaused = true;
                    loop.Watch(attacking: true);
                    root.Playback.SeekTo(root.Playback.FinalTick / 5);
                    loop.Watch(attacking: false);
                    return;

                case "build-sell":
                    Place(root, shot, out int soldColumn, out int soldRow);
                    OpenWheel(root, shot, soldColumn, soldRow);
                    root.Wheel.Hover(SellWedge(root));
                    return;

                case "build-bonus":
                    OpenOn(root, shot, shot.cell == "damage" ? MapCell.DamageBonus : MapCell.RangeBonus);
                    return;

                case "build-range-hover":
                    Place(root, shot, out int rangedColumn, out int rangedRow);
                    root.Building.Lit(rangedColumn, rangedRow);
                    root.Pointer.Range.Show(rangedColumn, rangedRow);
                    return;

                case "build-standing-hover":
                    Placement standing = root.Composing.Board.Placements[0];
                    root.Building.Lit(standing.Column, standing.Row);
                    root.Pointer.Range.Show(standing.Column, standing.Row);
                    return;

                case "build-against":
                    Send(root, Mathf.Max(1, shot.creeps));
                    root.Wave.Inspect(root.Composing.Slots.Count - 1);
                    root.Wave.StopInspecting();

                    if (!OpenableCell(root, shot.cell, out int againstColumn, out int againstRow))
                    {
                        throw new InvalidOperationException("No empty cell opens the wheel.");
                    }

                    OpenWheel(root, shot, againstColumn, againstRow);
                    return;

                case "build-picked-card":
                    PickedCard(root, loop, shot);
                    return;

                case "build-forecast":
                    Forecasted(root, loop);
                    return;

                case "build-orders":
                    OrderPlaced(root, loop);
                    return;

                case "build-hold":
                    SendOneOfEach(root);
                    root.Wave.HoldLonger(0);
                    root.Wave.HoldLonger(0);
                    root.Wave.HoldLonger(0);
                    return;

                case "watch-order-countdown":
                    Ordered(root, loop, 3, 1, OrderedTicks[0] - 40, false);
                    return;

                case "watch-order-strike":
                    Ordered(root, loop, 3, 1, OrderedTicks[0] + 5, false);
                    return;

                case "watch-order-slow":
                    Ordered(root, loop, 1, 2, OrderedTicks[0] + 8, false);
                    return;

                case "watch-order-strip":
                    Ordered(root, loop, 1, 2, OrderedTicks[1] + 8, false);
                    return;

                case "score-orders":
                    Ordered(root, loop, 3, 1, 0, true);
                    return;

                case "build-bonus-hover":
                    HoverOn(root, shot.cell == "damage" ? MapCell.DamageBonus : MapCell.RangeBonus);
                    return;

                case "build-sight":
                    OpenBehindAHill(root);
                    return;

                case "build-wheel":
                    if (!string.IsNullOrWhiteSpace(shot.place))
                    {
                        Place(root, shot, out _, out _);
                    }

                    if (!OpenableCell(root, shot.cell, out int emptyColumn, out int emptyRow))
                    {
                        throw new InvalidOperationException(
                            "No empty cell opens the wheel" + (shot.cell == "edge" ? " near the screen's edge." : "."));
                    }

                    OpenWheel(root, shot, emptyColumn, emptyRow);
                    return;

                default:
                    throw new InvalidDataException(
                        "No state called \"" + shot.state + "\". It is build, build-placed, build-hover, "
                        + "build-wheel, build-offer, build-creep-card, build-creep-list, build-celebrate, watch, "
                        + "watch-resume, over, score, build-standing-hover, build-against, build-picked-card, build-forecast, build-orders, build-hold, watch-order-countdown, "
                        + "watch-order-strike, watch-order-slow, watch-order-strip, score-orders, lobby-wait, "
                        + "lobby-watch, lobby-score, menu or settings.");
            }
        }

        private static Modifier PlayToAnOffer(MatchRoot root, RunLoop loop, Func<Modifier, bool> wanted)
        {
            while (true)
            {
                foreach (Modifier row in root.Composing.Offer)
                {
                    if (wanted(row))
                    {
                        return row;
                    }
                }

                if (loop.Wave >= ModifierTable.OfferRounds[ModifierTable.OfferRounds.Count - 1])
                {
                    throw new InvalidOperationException("No offer this run makes holds the row the shot wants.");
                }

                PlayTo(root, loop, loop.Wave + 1);
            }
        }

        private static void PickedCard(MatchRoot root, RunLoop loop, ShotSpec shot)
        {
            Modifier pick = PlayToAnOffer(root, loop, row => row.Kind == ModifierKind.Towers);
            loop.Picks.Choose(pick.Id);
            loop.Picks.Follow();

            UnitType tower = null;

            foreach (UnitType row in root.Composing.Palette)
            {
                if (tower == null && pick.Touches(row) && row.DamageMax > 0)
                {
                    tower = row;
                }
            }

            if (tower == null || !OpenableCell(root, shot.cell, out int column, out int hexRow))
            {
                throw new InvalidOperationException("No tower the pick changes can be shown on an empty hex.");
            }

            OpenWheel(root, shot, column, hexRow);

            for (int index = 0; index < root.Wheel.Wedges.Count; index++)
            {
                if (root.Wheel.Wedges[index].Type?.Id == tower.Id)
                {
                    root.Wheel.Hover(index);
                }
            }
        }

        private static void Forecasted(MatchRoot root, RunLoop loop)
        {
            Modifier forecast = PlayToAnOffer(root, loop, row => row.IsForecast);

            foreach (BuildAction action in CoverThenUpgradeBot.Decide(loop.Run))
            {
                root.Composing.Do(action);
            }

            root.Building.Follow();
            SendOneOfEach(root);
            loop.Picks.Choose(forecast.Id);
            loop.Picks.ConfirmForecast();
            loop.Picks.Follow();
        }

        private static void ReviewEarlier(RunLoop loop, ShotSpec shot)
        {
            loop.Sheet.Follow();

            for (int step = 0; step < shot.back; step++)
            {
                loop.Sheet.Towers.ShowEarlier();
            }

            if (shot.towers)
            {
                VisualElement towers = loop.Sheet.Towers.Root;
                towers.RegisterCallback<GeometryChangedEvent>(_ =>
                    loop.Sheet.Sections.scrollOffset = new Vector2(0f, Mathf.Max(0f, towers.layout.y - ChromeTheme.Size.ButtonHeightLarge)));
            }
        }

        private static ulong SeedOf(ShotSpec shot, ReplayBundle record) =>
            shot.seed > 0 ? (ulong)shot.seed : record.Seed;

        private static int SellWedge(MatchRoot root)
        {
            for (int index = 0; index < root.Wheel.Wedges.Count; index++)
            {
                if (root.Wheel.Wedges[index].Sells)
                {
                    return index;
                }
            }

            throw new InvalidOperationException("The wheel on the placed tower offers no sale.");
        }

        private static void OpenOn(MatchRoot root, ShotSpec shot, MapCell kind)
        {
            HexMap map = root.Map;

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    if (map.CellAt(column, row) == kind && HexWheelChoices.Opens(root.Composing, column, row))
                    {
                        OpenWheel(root, shot, column, row);
                        return;
                    }
                }
            }

            throw new InvalidOperationException("No " + kind + " hex opens the wheel on this map.");
        }

        private static void HoverOn(MatchRoot root, MapCell kind)
        {
            HexMap map = root.Map;

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    if (map.CellAt(column, row) == kind)
                    {
                        root.Building.Lit(column, row);
                        root.Pointer.Bonus.Show(column, row);
                        return;
                    }
                }
            }

            throw new InvalidOperationException("No " + kind + " hex on this map.");
        }

        private static void OpenBehindAHill(MatchRoot root)
        {
            ComposedRound round = root.Composing;
            HexMap map = round.Map;
            UnitType best = null;
            int bestColumn = 0;
            int bestRow = 0;
            int bestHidden = 0;

            foreach (UnitType type in round.Palette)
            {
                for (int row = 0; row < map.Height; row++)
                {
                    for (int column = 0; column < map.Width; column++)
                    {
                        if (!round.Allows(BuildAction.Of(ActionKind.Place, type.Id, column, row)))
                        {
                            continue;
                        }

                        int hidden = RoadHidden(round, type, column, row);

                        if (hidden > bestHidden)
                        {
                            best = type;
                            bestColumn = column;
                            bestRow = row;
                            bestHidden = hidden;
                        }
                    }
                }
            }

            if (best == null)
            {
                throw new InvalidOperationException("No affordable tower on this map has a hill between it and the road.");
            }

            root.Pointer.Open(bestColumn, bestRow);
            root.Wheel.Settle();

            for (int index = 0; index < root.Wheel.Wedges.Count; index++)
            {
                if (!root.Wheel.Wedges[index].Sells && root.Wheel.Wedges[index].Type.Id == best.Id)
                {
                    root.Wheel.Hover(index);
                    Debug.Log(
                        "UiPreviewCapture: the sight shot opens " + best.Label + " at " + bestColumn + "," + bestRow
                        + " with " + bestHidden + " road hexes hidden");
                    return;
                }
            }

            throw new InvalidOperationException("The wheel at the hidden-road hex does not offer " + best.Label + ".");
        }

        private static int RoadHidden(ComposedRound round, UnitType type, int column, int row)
        {
            HexMap map = round.Map;
            Hex from = Hex.FromOddRowOffset(column, row);
            int range = SightedReach.RangeOf(map, round.Rules, type, column, row);
            int hidden = 0;
            int seen = 0;

            foreach (Hex step in map.Route)
            {
                if (!SightedReach.InRange(map, from, range, step))
                {
                    continue;
                }

                if (Sight.Clear(map, from, step))
                {
                    seen++;
                }
                else
                {
                    hidden++;
                }
            }

            return seen >= 2 ? hidden : 0;
        }

        private static void OpenWheel(MatchRoot root, ShotSpec shot, int column, int row)
        {
            if (!root.Pointer.Open(column, row))
            {
                throw new InvalidOperationException(
                    "The wheel did not open at (" + column + ", " + row + "), so the sheet would be an "
                    + "ordinary build phase under a caption claiming otherwise.");
            }

            root.Wheel.Settle();
            root.Wheel.Hover(shot.hover);
        }

        private static bool OpenableCell(MatchRoot root, string where, out int column, out int row)
        {
            ComposedRound round = root.Composing;
            HexMap map = round.Map;
            Camera camera = root.CameraRig.Camera;
            float height = RuntimePanel.ReferenceResolution.y;
            float lowest = WaveBar.BarHeight / height;
            float highest = 1f - (RunHeader.BarHeight / height);
            bool edge = where == "edge";

            column = 0;
            row = 0;

            bool any = false;
            float best = float.MaxValue;

            for (int candidateRow = 0; candidateRow < map.Height; candidateRow++)
            {
                for (int candidateColumn = 0; candidateColumn < map.Width; candidateColumn++)
                {
                    if (!(round.StandingOn(candidateColumn, candidateRow) is null)
                        || HexWheelChoices.At(round, candidateColumn, candidateRow).Count == 0)
                    {
                        continue;
                    }

                    Vector3 viewport = camera.WorldToViewportPoint(
                        HexGeometry.ToWorld(candidateColumn, candidateRow, map.LevelAt(candidateColumn, candidateRow)));

                    if (viewport.z <= 0f || viewport.x < 0.02f || viewport.x > 0.98f
                        || viewport.y < lowest || viewport.y > highest)
                    {
                        continue;
                    }

                    float score = edge
                        ? (viewport.x * viewport.x) + ((viewport.y - lowest) * (viewport.y - lowest))
                        : ((viewport.x - 0.5f) * (viewport.x - 0.5f)) + ((viewport.y - 0.5f) * (viewport.y - 0.5f));

                    if (score >= best)
                    {
                        continue;
                    }

                    best = score;
                    column = candidateColumn;
                    row = candidateRow;
                    any = true;
                }
            }

            return any;
        }

        /// <summary>
        /// Buys one tower - the one <paramref name="label"/> names, or the
        /// cheapest the opening purse can cover - and reports the cell it stands
        /// on.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>One tower, and the number is load-bearing.</b> The purse is
        /// single, so every tower bought is a rung nobody can afford and a creep
        /// nobody can send: three of them spend an opening hundred down to
        /// thirty, at which point the wheel's every rung
        /// refuses to open - a tower with no affordable upgrade offers none. A
        /// sheet meant to show the ladder would have shown an empty board
        /// instead, and looked like a bug in the offer.
        /// </para>
        /// <para>
        /// <b>Then the board is told, because nothing tells it.</b>
        /// <see cref="BuildBoard.Follow"/> is called after a change rather than
        /// on a frame, so a placement made straight on the round is real, paid
        /// for and invisible until this line runs - which is exactly what the
        /// first sheet off this tool showed.
        /// </para>
        /// </remarks>
        private static void Place(MatchRoot root, ShotSpec shot, out int column, out int row)
        {
            ComposedRound round = root.Composing;
            string label = shot.place;
            UnitType chosen = null;

            foreach (UnitType tower in round.Palette)
            {
                if (!string.IsNullOrWhiteSpace(label))
                {
                    if (string.Equals(tower.Label, label, StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = tower;
                        break;
                    }

                    continue;
                }

                if (round.CanAfford(tower))
                {
                    chosen = tower;
                    break;
                }
            }

            if (chosen == null)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(label)
                        ? "The opening purse could not place a single tower, so a composed shot would "
                          + "be an empty board with a caption claiming otherwise."
                        : "No tower called \"" + label + "\" is on the palette. The labels are the ones "
                          + "in content/units.txt.");
            }

            if (!round.CanAfford(chosen))
            {
                throw new InvalidOperationException(
                    "The purse cannot cover a " + chosen.Label + " at " + round.PriceOf(chosen)
                    + " gold; it holds " + round.Gold + ".");
            }

            if (!FirstLegalCell(round, chosen, out column, out row))
            {
                throw new InvalidOperationException(
                    "No cell on this map accepts a " + chosen.Label + ". A unit some edge of "
                    + "content/upgrades.txt points at is refused to place and reached by upgrading "
                    + "into.");
            }

            round.Do(BuildAction.Of(ActionKind.Place, chosen.Id, column, row));

            if (!string.IsNullOrWhiteSpace(shot.upgrade))
            {
                foreach (string rung in shot.upgrade.Split(','))
                {
                    Climb(round, rung.Trim(), column, row);
                }
            }

            root.Building.Follow();
        }

        private static void Climb(ComposedRound round, string label, int column, int row)
        {
            foreach (UnitType rung in round.UpgradesOn(column, row))
            {
                if (!string.Equals(rung.Label, label, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                round.Do(BuildAction.Of(ActionKind.Upgrade, rung.Id, column, row));

                return;
            }

            throw new InvalidOperationException(
                "The " + round.StandingOn(column, row).Label + " at (" + column + ", " + row
                + ") is not offering \"" + label + "\". Either no edge of content/upgrades.txt goes "
                + "there from it, or the purse cannot cover the rung: " + round.Gold + " gold is left.");
        }

        /// <summary>
        /// Lights the cell the pointer would be over: the nearest one to the
        /// middle that would take a tower.
        /// </summary>
        /// <remarks>
        /// <b>Through <see cref="BuildBoard.Lit"/>, which is the game's own
        /// hover.</b> The lit hex is prevention made visible — it lights where
        /// the rules resolved and nowhere else — so a candidate that draws a
        /// menu beside it is drawing beside the real affordance rather than
        /// beside a rectangle somebody invented for a sheet. Where the cell is
        /// is then readable off <see cref="BuildBoard.LitColumn"/>, which is how
        /// a candidate knows where to put the menu.
        /// </remarks>
        private static void Hover(MatchRoot root)
        {
            ComposedRound round = root.Composing;

            foreach (UnitType tower in round.Palette)
            {
                if (FirstLegalCell(round, tower, out int column, out int row))
                {
                    root.Building.Lit(column, row);

                    return;
                }
            }

            throw new InvalidOperationException(
                "No cell would take a tower, so there is no hover to draw and a sheet of one would be "
                + "a picture of a pointer over nothing.");
        }

        /// <summary>
        /// Composes the front of the wave: <paramref name="slots"/> creeps, sent
        /// through the bar's own methods.
        /// </summary>
        /// <remarks>
        /// Through <see cref="WaveBar.Open"/> and <see cref="WaveBar.Choose"/>
        /// rather than through <see cref="ComposedRound.Send"/>, because the bar
        /// redraws on the choosing and not on the round — a send made behind it
        /// is a creep the wave has and the picture does not. The wave opens
        /// empty, so the index sent to is always the box past the last one
        /// filled.
        /// </remarks>
        internal static void Send(MatchRoot root, int slots)
        {
            ComposedRound round = root.Composing;

            for (int sent = 0; sent < slots; sent++)
            {
                int index = round.Slots.Count;
                IReadOnlyList<UnitType> sendable = round.Sendable(index);

                if (sendable.Count == 0)
                {
                    break;
                }

                UnitType creep = sendable[sent % sendable.Count];

                if (round.PriceOf(creep) > round.Gold)
                {
                    break;
                }

                root.Wave.Open(index);
                root.Wave.Choose(creep);
            }

            root.Wave.Close();
        }

        /// <summary>
        /// A legal cell for <paramref name="tower"/>, as near the middle of the
        /// board as the rules allow.
        /// </summary>
        /// <remarks>
        /// Nearest the middle rather than first in the scan, which is a
        /// framing decision and not a rules one: the first legal cell is a
        /// corner, and a sheet of the upgrade offer pinned to a corner is a
        /// sheet of the offer half off the screen. Every candidate is still one
        /// <see cref="ComposedRound.Allows"/> accepted.
        /// </remarks>
        internal static bool FirstLegalCell(ComposedRound round, UnitType tower, out int column, out int row)
        {
            HexMap map = round.Map;

            float middleColumn = (map.Width - 1) / 2f;
            float middleRow = (map.Height - 1) / 2f;

            column = 0;
            row = 0;

            bool any = false;
            float nearest = float.MaxValue;

            for (int candidateRow = 0; candidateRow < map.Height; candidateRow++)
            {
                for (int candidateColumn = 0; candidateColumn < map.Width; candidateColumn++)
                {
                    if (!round.Allows(BuildAction.Of(ActionKind.Place, tower.Id, candidateColumn, candidateRow)))
                    {
                        continue;
                    }

                    float away =
                        ((candidateColumn - middleColumn) * (candidateColumn - middleColumn))
                        + ((candidateRow - middleRow) * (candidateRow - middleRow));

                    if (away >= nearest)
                    {
                        continue;
                    }

                    nearest = away;
                    column = candidateColumn;
                    row = candidateRow;
                    any = true;
                }
            }

            return any;
        }

        private static void ApplyCandidate(ShotSpec shot, MatchRoot root, RunLoop loop)
        {
            if (string.IsNullOrWhiteSpace(shot.candidate))
            {
                return;
            }

            Type type = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(Types)
                .FirstOrDefault(candidate =>
                    string.Equals(candidate.FullName, shot.candidate, StringComparison.Ordinal)
                    || string.Equals(candidate.Name, shot.candidate, StringComparison.Ordinal));

            if (type == null)
            {
                throw new InvalidDataException(
                    "No layout type called \"" + shot.candidate + "\" is loaded. A candidate is staged "
                    + "into the project for a run; if it was deleted, the spec still names it.");
            }

            if (!typeof(IUiPreviewLayout).IsAssignableFrom(type))
            {
                throw new InvalidDataException(
                    shot.candidate + " does not implement " + nameof(IUiPreviewLayout) + ".");
            }

            ((IUiPreviewLayout)Activator.CreateInstance(type)).Build(root, loop);
        }

        private static IEnumerable<Type> Types(System.Reflection.Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (System.Reflection.ReflectionTypeLoadException loaded)
            {
                return loaded.Types.Where(type => type != null);
            }
        }

        /// <summary>
        /// Points every bar the run put up at the shared chrome texture.
        /// </summary>
        /// <remarks>
        /// <b>Every panel, and none of them clearing.</b> The bars are separate
        /// panels with separate settings by construction — see
        /// <see cref="RuntimePanel"/> — so they arrive at one texture one after
        /// another in sorting order, and a panel that cleared as it drew would
        /// leave a sheet containing only whichever bar happened to sort last.
        /// </remarks>
        private static void Redirect(MatchRoot root, RunLoop loop)
        {
            foreach (UIDocument document in Chrome(root, loop))
            {
                _bars.Add(document);

                PanelSettings settings = document.panelSettings;

                if (settings == null || _redirected.Contains(settings))
                {
                    continue;
                }

                settings.targetTexture = _sheet;
                settings.clearColor = false;
                _redirected.Add(settings);

                document.rootVisualElement?.MarkDirtyRepaint();
            }
        }

        /// <summary>
        /// Every panel on screen, the shipped bars and a candidate's own alike.
        /// </summary>
        /// <remarks>
        /// Found rather than listed, because a candidate layout puts up panels
        /// this class has never heard of and a panel nobody redirected draws to
        /// the screen instead of to the sheet — which is to say, nowhere, and
        /// silently.
        /// </remarks>
        private static IEnumerable<UIDocument> Chrome(MatchRoot root, RunLoop loop) =>
            UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None);

        private static void Tick()
        {
            _frames++;

            if (_frames < SettleFrames)
            {
                return;
            }

            ShotSpec shot = _spec.shots[_shot];

            try
            {
                Capture(shot);
            }
            catch (Exception error)
            {
                Debug.LogError("UiPreviewCapture: " + shot.id + " failed -- " + error);
                _failures.Add(shot.id + ": " + error.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(_host);
                _host = null;
            }

            _shot++;

            if (_shot < _spec.shots.Length)
            {
                try
                {
                    BeginShot();
                }
                catch (Exception error)
                {
                    Debug.LogError("UiPreviewCapture: could not stand up " + _spec.shots[_shot].id
                        + " -- " + error);
                    _failures.Add(_spec.shots[_shot].id + ": " + error.Message);
                    EditorApplication.update -= Tick;
                    Finish();
                }

                return;
            }

            EditorApplication.update -= Tick;
            Finish();
        }

        private static void Capture(ShotSpec shot)
        {
            var root = _host.GetComponent<MatchRoot>();

            // Nothing renders here. The camera and the bars have been drawing to
            // the sheet every frame since this shot was stood up, in that order,
            // and rendering the camera again by hand would clear the surface and
            // leave the board with no chrome on it.
            Empty(root, shot);


            Texture2D sheet = Read(_sheet);

            string png = shot.id + ".png";
            string path = Path.Combine(_spec.outDir, png);
            File.WriteAllBytes(path, sheet.EncodeToPNG());

            _manifest.shots.Add(new ManifestShot
            {
                id = shot.id,
                label = shot.label,
                state = shot.state,
                candidate = string.IsNullOrWhiteSpace(shot.candidate) ? "as-built" : shot.candidate,
                wave = shot.wave,
                png = png,
                notes = shot.notes,
            });

            Debug.Log("UiPreviewCapture: " + shot.id + " -> " + path);
        }

        /// <summary>
        /// Refuses a sheet whose chrome measured out as nothing.
        /// </summary>
        /// <remarks>
        /// The same assertion <c>ChromeLayoutTests</c> makes, and for the same
        /// reason: where the text engine cannot measure, every label resolves to
        /// zero by zero and the bar it sits in collapses. A collapsed bar and a
        /// bar somebody deliberately made empty look identical on a PNG, so this
        /// is refused rather than written.
        /// </remarks>
        private static void Empty(MatchRoot root, ShotSpec shot)
        {
            foreach (UIDocument bar in _bars)
            {
                VisualElement panel = bar.rootVisualElement;

                if (panel == null)
                {
                    continue;
                }

                // A bar that is up but not shown -- the results switch during a
                // build phase -- measures zero on every string it carries, and
                // is meant to. Only what is displayed is judged.
                if (!Displayed(panel))
                {
                    continue;
                }

                bool wanted = false;
                bool measured = false;

                foreach (TextElement text in panel.Query<TextElement>().Build())
                {
                    if (string.IsNullOrEmpty(text.text))
                    {
                        continue;
                    }

                    wanted = true;

                    if (text.resolvedStyle.width > 0f && text.resolvedStyle.height > 0f)
                    {
                        measured = true;

                        break;
                    }
                }

                if (wanted && !measured)
                {
                    throw new InvalidOperationException(
                        "Every string on " + bar.gameObject.name + " measured zero by zero, so the "
                        + "sheet would show a collapsed bar and nothing would say why.");
                }
            }
        }

        /// <summary>Whether anything on this panel is on screen at all.</summary>
        private static bool Displayed(VisualElement panel)
        {
            // The root as well as what is on it. A candidate layout takes the
            // shipped bars down by hiding the panel itself, and a check that
            // only looked at the children would then judge a bar nobody can see.
            if (panel.resolvedStyle.display == DisplayStyle.None)
            {
                return false;
            }

            for (int index = 0; index < panel.childCount; index++)
            {
                if (panel[index].resolvedStyle.display != DisplayStyle.None)
                {
                    return true;
                }
            }

            return false;
        }

        private static Texture2D Read(RenderTexture texture)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = texture;

            var read = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            read.Apply();

            RenderTexture.active = previous;
            return read;
        }

        private static void Finish()
        {
            int code = 0;

            try
            {
                string manifest = Path.Combine(_spec.outDir, "manifest.json");
                File.WriteAllText(manifest, JsonUtility.ToJson(_manifest, true));
                Debug.Log("UiPreviewCapture: wrote " + _manifest.shots.Count + " sheet(s) and " + manifest);

                // Loud, and last, for ArtPreviewCapture's reason: a sheet that
                // silently did not render is an option the developer never gets
                // offered, and a missing option is invisible in a way a broken
                // one is not.
                if (_failures.Count > 0)
                {
                    Debug.LogError(
                        "UiPreviewCapture could not render " + _failures.Count + " shot(s):\n  "
                        + string.Join("\n  ", _failures));
                    code = 1;
                }
            }
            catch (Exception error)
            {
                Debug.LogError("UiPreviewCapture: could not write the manifest -- " + error);
                code = 1;
            }
            finally
            {
                RestoreMotion();
            }

            EditorApplication.Exit(code);
        }

        private static void RestoreMotion()
        {
            _motion?.Dispose();
            _motion = null;
        }
    }
}
