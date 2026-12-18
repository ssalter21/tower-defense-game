using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sim;
using UnityEngine.TestTools;
using View;

namespace Tests.PlayMode
{
    public sealed class TerrainPlayTests : ViewTest
    {
        private const ulong SomeSeed = 1;

        private const ulong OtherSeed = 3;

        private static readonly MapCell[] NewKinds =
        {
            MapCell.Water, MapCell.Forest, MapCell.Rock, MapCell.RangeBonus, MapCell.DamageBonus,
        };

        [Test]
        public void ARunFromTheMenuPlaysOnTheMapItsSeedDrawsWithNothingStanding()
        {
            MatchRoot root = GeneratedRun(SomeSeed, out _);

            Assert.That(root.PlaysGeneratedMap, Is.True);
            Assert.That(root.Map.ToText(), Is.EqualTo(StreamingContent.GeneratedMap(SomeSeed).ToText()));
            Assert.That(root.Run.Map.MapHash, Is.EqualTo(root.Map.MapHash), "The run and the board are one map.");
            Assert.That(root.Floor.Map, Is.SameAs(root.Map), "The floor was drawn from it.");
            Assert.That(root.Run.Board.Count, Is.Zero, "The defence starts empty.");
            Assert.That(root.Map.MapHash, Is.Not.EqualTo(StreamingContent.ReadMap().MapHash));
        }

        [Test]
        public void TheSameSeedDrawsTheSameBoardAndAnotherSeedAnother()
        {
            string[] first = Pieces(GeneratedRun(SomeSeed, out _));
            string[] again = Pieces(GeneratedRun(SomeSeed, out _));
            string[] other = Pieces(GeneratedRun(OtherSeed, out _));

            Assert.That(again, Is.EqualTo(first));
            Assert.That(other, Is.Not.EqualTo(first));
            Assert.That(
                StreamingContent.GeneratedMap(OtherSeed).ToText(),
                Is.Not.EqualTo(StreamingContent.GeneratedMap(SomeSeed).ToText()));
        }

        [Test]
        public void EveryNewKindOfGroundIsDrawnAndNoneOfItAsRoad()
        {
            MatchRoot root = GeneratedRun(SomeSeed, out _);
            HexMap map = root.Map;
            List<SceneryPlacement> scenery = BoardScenery.For(map, null, BoardDressing.Empty);
            var seen = new HashSet<MapCell>();
            int ranges = 0;
            int damages = 0;

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    MapCell cell = map.CellAt(column, row);
                    string at = cell + " at " + column + "," + row;
                    seen.Add(cell);

                    Assert.That(root.Floor.IsRoadTile(column, row), Is.EqualTo(MapCells.IsCorridor(cell)), at);

                    if (cell == MapCell.Water)
                    {
                        Assert.That(root.Floor.PieceAt(column, row), Is.EqualTo(TilePiece.Water), at);
                    }

                    if (cell == MapCell.Forest || cell == MapCell.Rock)
                    {
                        SceneryGroup group = cell == MapCell.Forest ? SceneryGroup.Grove : SceneryGroup.Peak;

                        Assert.That(
                            scenery.Any(placed => placed.Column == column && placed.Row == row && placed.Group == group),
                            Is.True,
                            at + " wears its own model.");
                    }

                    if (!MapCells.IsCorridor(cell) && !MapCells.IsBuildable(cell))
                    {
                        Assert.That(HexWheelChoices.Opens(root.Composing, column, row), Is.False, at + " takes no tower.");
                        Assert.That(HexWheelChoices.At(root.Composing, column, row), Is.Empty, at);
                    }

                    ranges += cell == MapCell.RangeBonus ? 1 : 0;
                    damages += cell == MapCell.DamageBonus ? 1 : 0;
                }
            }

            Assert.That(seen, Is.SupersetOf(NewKinds), "The seed was chosen to show every new kind.");
            Assert.That(root.Floor.BonusMarks.RangeCount, Is.EqualTo(ranges));
            Assert.That(root.Floor.BonusMarks.DamageCount, Is.EqualTo(damages));
            Assert.That(root.Floor.BonusMarks.Range, Is.Not.Null);
            Assert.That(root.Floor.BonusMarks.Damage, Is.Not.Null);
        }

        [Test]
        public void ScatteredGroveAndPeakStandOnlyOnForestAndRockWhereTheMapMarksThem()
        {
            HexMap map = StreamingContent.GeneratedMap(SomeSeed);

            foreach (SceneryPlacement placed in BoardScenery.For(map, null, BoardDressing.Empty))
            {
                if (placed.Group != SceneryGroup.Grove && placed.Group != SceneryGroup.Peak)
                {
                    continue;
                }

                MapCell cell = map.CellAt(placed.Column, placed.Row);

                Assert.That(
                    cell == MapCell.Forest || cell == MapCell.Rock,
                    Is.True,
                    placed.Group + " on " + cell + " at " + placed.Column + "," + placed.Row
                    + " would read as ground no tower stands on.");
            }
        }

        [UnityTest]
        public IEnumerator ABonusHexSaysWhatItGivesOnTheWheel()
        {
            MatchRoot root = GeneratedRun(SomeSeed, out _);
            yield return null;

            foreach (MapCell kind in new[] { MapCell.RangeBonus, MapCell.DamageBonus })
            {
                (int column, int row) = First(root.Map, kind);

                Assert.That(root.Pointer.Open(column, row), Is.True, kind + " is ground a tower stands on.");

                root.Wheel.Hover(0);

                string expected = GroundWords.Of(kind, root.Composing.Rules);

                Assert.That(root.Wheel.Card.Ground, Is.EqualTo(expected));
                Assert.That(expected, Does.StartWith(kind == MapCell.RangeBonus ? GroundWords.RangeHex : GroundWords.DamageHex));

                root.Pointer.Dismiss();
            }

            (int plainColumn, int plainRow) = FirstOpenable(root, MapCell.Ground);
            root.Pointer.Open(plainColumn, plainRow);
            root.Wheel.Hover(0);

            Assert.That(root.Wheel.Card.Ground, Is.Empty, "Plain ground says nothing about itself.");
        }

        [UnityTest]
        public IEnumerator PointingAtABonusHexNamesItBesideIt()
        {
            MatchRoot root = GeneratedRun(SomeSeed, out _);
            yield return null;

            foreach (MapCell kind in new[] { MapCell.RangeBonus, MapCell.DamageBonus })
            {
                (int column, int row) = First(root.Map, kind);
                UnityEngine.Vector3 world = HexGeometry.ToWorld(column, row, root.Map.LevelAt(column, row));
                UnityEngine.Vector2 point = root.CameraRig.Camera.WorldToScreenPoint(world);

                root.Pointer.Point(point);

                BonusHover hover = root.Pointer.Bonus;

                Assert.That(hover.IsShown, Is.True, kind + " says nothing under the pointer.");
                Assert.That((hover.Column, hover.Row), Is.EqualTo((column, row)));
                Assert.That(hover.Title.text, Is.EqualTo(ChromeTheme.Caps(GroundWords.NameOf(kind))));
                Assert.That(hover.Amount.text, Is.EqualTo(GroundWords.AmountOf(kind, root.Composing.Rules)));

                Assert.That(root.Pointer.Open(column, row), Is.True);
                Assert.That(hover.IsShown, Is.False, "The wheel says it once it is open.");
                root.Pointer.Dismiss();
            }

            (int plainColumn, int plainRow) = FirstOpenable(root, MapCell.Ground);

            Assert.That(root.Pointer.Bonus.Show(plainColumn, plainRow), Is.False, "Plain ground has nothing to say.");
        }

        [UnityTest]
        public IEnumerator PointingAtAStandingTowerShowsItsRange()
        {
            MatchRoot root = GeneratedRun(SomeSeed, out _);
            yield return null;

            (int column, int row, int index) = Placeable(root);

            Assert.That(root.Pointer.Range.Show(column, row), Is.False, "Nothing stands there yet.");

            root.Pointer.Open(column, row);
            root.Wheel.Hover(index);

            Hex[] previewed = root.Wheel.Reach.ToArray();

            root.Pointer.Choose(index);

            UnityEngine.Camera camera = root.CameraRig.Camera;
            UnityEngine.Vector3 foot = HexGeometry.ToWorld(column, row, root.Map.LevelAt(column, row));

            foreach (float height in new[] { 0f, RangeHover.BodyHeight })
            {
                root.Pointer.Range.Hide();
                root.Pointer.Point(camera.WorldToScreenPoint(foot + (UnityEngine.Vector3.up * height)));

                Assert.That(root.Pointer.Range.IsShown, Is.True, "Nothing shown pointing " + height + " up the tower.");
                Assert.That((root.Pointer.Range.Column, root.Pointer.Range.Row), Is.EqualTo((column, row)));
                Assert.That(root.Pointer.Range.Marks.Covered, Is.EquivalentTo(previewed));
            }

            root.Pointer.Open(column, row);

            Assert.That(root.Pointer.Range.IsShown, Is.False, "The wheel draws its own.");
        }

        [Test]
        public void NoGeneratedRoadStepsWithoutARamp()
        {
            foreach (ulong seed in new ulong[] { 1, 2, 3, 4, 5, 6, 7, 8 })
            {
                HexMap map = StreamingContent.GeneratedMap(seed);

                for (int step = 1; step < map.Route.Count; step++)
                {
                    int before = map.LevelAt(map.Route[step - 1]);
                    int after = map.LevelAt(map.Route[step]);

                    if (before == after)
                    {
                        continue;
                    }

                    Hex lower = before < after ? map.Route[step - 1] : map.Route[step];
                    Hex higher = before < after ? map.Route[step] : map.Route[step - 1];
                    Hex.ToOddRowOffset(lower, out int column, out int row);
                    TileChoice tile = RoadTiling.For(map, column, row);

                    Assert.That(tile.Piece, Is.EqualTo(TilePiece.StraightHalfRamp), "Seed " + seed + " step " + step);
                    Assert.That(
                        lower.Neighbour((RoadTiling.RampHighEdge + tile.Rotation) % Hex.DirectionCount),
                        Is.EqualTo(higher),
                        "Seed " + seed + " step " + step + " ramps the wrong way.");
                }
            }
        }

        [Test]
        public void SellingOnTheWheelRefundsEverythingAndTakesTheTowerOff()
        {
            MatchRoot root = GeneratedRun(SomeSeed, out _);
            ComposedRound round = root.Composing;
            int opening = round.Gold;

            (int column, int row, int index) = Placeable(root);

            Assert.That(root.Pointer.Open(column, row), Is.True);
            Assert.That(root.Pointer.Choose(index), Is.True);
            Assert.That(round.StandingOn(column, row), Is.Not.Null);

            int paid = opening - round.Gold;

            Assert.That(root.Pointer.Open(column, row), Is.True, "A click on the tower opens its wheel.");

            int sell = SellIndex(root.Wheel.Wedges);
            HexWheelWedge wedge = root.Wheel.Wedges[sell];

            Assert.That(wedge.Takeable, Is.True);
            Assert.That(wedge.Refund, Is.EqualTo(paid));
            Assert.That(wedge.Word, Is.EqualTo(SellWords.Sell));
            Assert.That(wedge.Price, Is.EqualTo(SellWords.Refund(paid)));

            root.Wheel.Hover(sell);

            Assert.That(root.Wheel.Card.Effect, Is.EqualTo(SellWords.Line(paid)));
            Assert.That(root.Wheel.Reach, Is.Empty, "Selling previews no range.");

            Assert.That(root.Pointer.Choose(sell), Is.True);
            Assert.That(round.StandingOn(column, row), Is.Null);
            Assert.That(round.Gold, Is.EqualTo(opening));
            Assert.That(round.Phase.Actions.Last().Kind, Is.EqualTo(ActionKind.Sell));
        }

        [UnityTest]
        public IEnumerator ATowerSoldLaterStillAppearsInTheWaveItStoodIn()
        {
            MatchRoot root = GeneratedRun(SomeSeed, out RunLoop loop);
            yield return null;

            (int column, int row, int index) = Placeable(root);
            UnitType placed = HexWheelChoices.At(root.Composing, column, row)[index].Type;
            root.Composing.Do(BuildAction.Of(ActionKind.Place, placed.Id, column, row));

            yield return PlayRound(root, loop);

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building));
            Assert.That(root.Composing.StandingOn(column, row), Is.Not.Null);

            root.Composing.Do(BuildAction.Of(ActionKind.Sell, placed.Id, column, row));

            yield return PlayRound(root, loop);

            Assert.That(root.Run.Board.TypeOn(column, row), Is.Null);
            Assert.That(
                RoundReview.Of(root.Run, 0).Towers.Any(tower => tower.Column == column && tower.Row == row),
                Is.True,
                "The wave it stood in still lists it.");
            Assert.That(
                RoundReview.Of(root.Run, 1).Towers.Any(tower => tower.Column == column && tower.Row == row),
                Is.False,
                "The wave after it was sold does not.");
        }

        [UnityTest]
        public IEnumerator ARangePreviewLeavesOutWhatAHillHides()
        {
            ulong seed = 0;
            int column = 0;
            int row = 0;
            Hex hidden = default;
            UnitType type = null;

            for (ulong candidate = 1; candidate <= 20 && type == null; candidate++)
            {
                if (HiddenRoad(StreamingContent.GeneratedMap(candidate), out column, out row, out hidden, out type))
                {
                    seed = candidate;
                }
            }

            Assert.That(type, Is.Not.Null, "Some early seed has a hill between a buildable hex and the road.");

            MatchRoot root = GeneratedRun(seed, out _);
            yield return null;

            Assert.That(root.Pointer.Open(column, row), Is.True);

            int index = root.Wheel.Wedges.ToList().FindIndex(wedge => !wedge.Sells && wedge.Type.Id == type.Id);

            Assert.That(index, Is.GreaterThanOrEqualTo(0));

            root.Wheel.Hover(index);

            Assert.That(root.Wheel.Reach, Is.Not.Empty);
            Assert.That(root.Wheel.Reach, Has.No.Member(hidden), "The hex behind the hill is not shown as covered.");

            foreach (Hex cell in root.Wheel.Reach)
            {
                Assert.That(Sight.Clear(root.Map, Hex.FromOddRowOffset(column, row), cell), Is.True);
            }
        }

        [Test]
        public void EveryRunStartedFromTheMenuDrawsAFreshSeedAndBoardAndThePauseMenuNamesIt()
        {
            MatchRoot first = MenuRun();
            MatchRoot second = MenuRun();

            Assert.That(second.Run.Seed, Is.Not.EqualTo(first.Run.Seed));
            Assert.That(second.Map.ToText(), Is.Not.EqualTo(first.Map.ToText()));
            Assert.That(first.Map.ToText(), Is.EqualTo(StreamingContent.GeneratedMap(first.Run.Seed).ToText()));

            first.Menu.Pause();

            Assert.That(first.Menu.BoardText.text, Is.EqualTo(RunSeeds.Shown(first.Run.Seed)));
            Assert.That(first.Menu.BoardText.style.display.value, Is.EqualTo(UnityEngine.UIElements.DisplayStyle.Flex));
        }

        [UnityTest]
        public IEnumerator ARunReplayedFromItsRecordGetsItsOwnBoardBack()
        {
            MatchRoot root = MenuRun();
            RunLoop loop = root.Loop;
            yield return null;

            (int column, int row, int index) = Placeable(root);
            UnitType placed = HexWheelChoices.At(root.Composing, column, row)[index].Type;
            root.Composing.Do(BuildAction.Of(ActionKind.Place, placed.Id, column, row));

            yield return PlayRound(root, loop);

            byte[] record = WrittenRun.Record(root.Run, PlayedScript.Of(loop.Decisions));
            CommandStream stream = CommandStream.FromBytes(WrittenRun.RecordName, record);

            Assert.That(stream.Seed, Is.EqualTo(root.Run.Seed), "The record carries the run's own seed.");

            MatchRoot again = GeneratedRun(stream.Seed, out _);

            Assert.That(again.Map.ToText(), Is.EqualTo(root.Map.ToText()), "The seed in the record draws the board the run was played on.");

            Run replayed = again.RunOn(stream.Seed);
            stream.Replay(replayed);

            Assert.That(replayed.Round, Is.EqualTo(root.Run.Round));
            Assert.That(RunSummary.Outcome(replayed), Is.EqualTo(RunSummary.Outcome(root.Run)));
            Assert.That(replayed.Board.TypeOn(column, row).Id, Is.EqualTo(placed.Id));
        }

        [Test]
        public void EverySeatInALobbyFolderTakesTheSeedTheFirstOneWrote()
        {
            string folder = Scratch();
            System.IO.Directory.CreateDirectory(folder);

            Assert.That(new LobbyDirectory(folder).Seed(() => 11), Is.EqualTo(11UL));
            Assert.That(new LobbyDirectory(folder).Seed(() => 22), Is.EqualTo(11UL), "A later seat plays the board the first one drew.");
            Assert.That(new LobbyDirectory(System.IO.Path.Combine(folder, "missing")).Seed(() => 33), Is.Null);
        }

        [UnityTest]
        public IEnumerator TheWheelMarksTheRoadItCoversAndTheRoadAHillHides()
        {
            ulong seed = 0;
            int column = 0;
            int row = 0;
            Hex hidden = default;
            UnitType type = null;

            for (ulong candidate = 1; candidate <= 20 && type == null; candidate++)
            {
                if (HiddenRoad(StreamingContent.GeneratedMap(candidate), out column, out row, out hidden, out type))
                {
                    seed = candidate;
                }
            }

            MatchRoot root = GeneratedRun(seed, out _);
            yield return null;

            root.Pointer.Open(column, row);
            root.Wheel.Hover(root.Wheel.Wedges.ToList().FindIndex(wedge => !wedge.Sells && wedge.Type.Id == type.Id));

            Assert.That(root.Wheel.Hidden, Has.Member(hidden), "The road behind the hill is marked as hidden.");
            Assert.That(root.Wheel.Hidden, Has.None.Matches<Hex>(cell => root.Wheel.Reach.Contains(cell)));
            Assert.That(root.Wheel.HiddenRoadPips, Is.EqualTo(root.Wheel.Hidden.Count));

            var route = new HashSet<Hex>(root.Map.Route);

            Assert.That(root.Wheel.CoveredRoadPips, Is.EqualTo(root.Wheel.Reach.Count(route.Contains)));
            Assert.That(root.Wheel.Hidden.All(route.Contains), Is.True, "Only road is marked hidden.");
        }

        [Test]
        public void ABonusRingIsNeverUnderTheGroundOnAnySlope()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                MatchRoot root = GeneratedRun(seed, out _);
                var heights = new GroundHeights(root.Floor.Skin.GetComponent<UnityEngine.MeshFilter>().sharedMesh);

                foreach (UnityEngine.MeshRenderer ring in new[] { root.Floor.BonusMarks.Range, root.Floor.BonusMarks.Damage })
                {
                    foreach (UnityEngine.Vector3 vertex in ring.GetComponent<UnityEngine.MeshFilter>().sharedMesh.vertices)
                    {
                        float ground = heights.Highest(vertex, float.NegativeInfinity);

                        Assert.That(ground, Is.GreaterThan(float.NegativeInfinity), "Every point of a ring is over the skin.");
                        Assert.That(vertex.y - ground, Is.GreaterThanOrEqualTo(BonusMarks.Lift - 1e-4f), "Seed " + seed + ": no point of a ring is under the ground.");
                    }
                }
            }
        }

        private MatchRoot MenuRun()
        {
            MatchRoot root = Playfield();
            MainMenu menu = root.OpenMenu(RunSeeds.Fresh, TheMatchOnScreen.Art(), new LaunchSettings { LobbyFolder = Scratch() });
            menu.StartRun();

            return root;
        }

        private MatchRoot GeneratedRun(ulong seed, out RunLoop loop)
        {
            MatchRoot root = Playfield();
            loop = root.BeginRun(seed, Scratch(), TheMatchOnScreen.Art(), generatedMap: true);

            return root;
        }

        private static IEnumerator PlayRound(MatchRoot root, RunLoop loop)
        {
            int wave = loop.Wave;

            loop.Press();

            for (int frame = 0; frame < 600 && root.Playback != null && root.Playback.Tick == 0; frame++)
            {
                yield return null;
            }

            loop.Press();
            loop.Press();
            yield return null;

            Assert.That(loop.Wave, Is.EqualTo(wave + 1));
        }

        private static string[] Pieces(MatchRoot root)
        {
            var pieces = new List<string>();

            for (int row = 0; row < root.Map.Height; row++)
            {
                for (int column = 0; column < root.Map.Width; column++)
                {
                    pieces.Add(root.Map.CellAt(column, row) + "/" + root.Floor.PieceAt(column, row) + "/" + root.Map.LevelAt(column, row));
                }
            }

            return pieces.ToArray();
        }

        private static (int Column, int Row) First(HexMap map, MapCell kind)
        {
            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    if (map.CellAt(column, row) == kind)
                    {
                        return (column, row);
                    }
                }
            }

            Assert.Fail("No " + kind + " on the map.");

            return (0, 0);
        }

        private static (int Column, int Row) FirstOpenable(MatchRoot root, MapCell kind)
        {
            for (int row = 0; row < root.Map.Height; row++)
            {
                for (int column = 0; column < root.Map.Width; column++)
                {
                    if (root.Map.CellAt(column, row) == kind && HexWheelChoices.At(root.Composing, column, row).Count > 0)
                    {
                        return (column, row);
                    }
                }
            }

            Assert.Fail("Nothing openable on " + kind + ".");

            return (0, 0);
        }

        private static (int Column, int Row, int Index) Placeable(MatchRoot root)
        {
            for (int row = 0; row < root.Map.Height; row++)
            {
                for (int column = 0; column < root.Map.Width; column++)
                {
                    IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.At(root.Composing, column, row);

                    for (int index = 0; index < wedges.Count; index++)
                    {
                        if (wedges[index].Takeable && !wedges[index].Sells)
                        {
                            return (column, row, index);
                        }
                    }
                }
            }

            Assert.Fail("Nothing on the board can be built.");

            return (0, 0, -1);
        }

        private static int SellIndex(IReadOnlyList<HexWheelWedge> wedges)
        {
            for (int index = 0; index < wedges.Count; index++)
            {
                if (wedges[index].Sells)
                {
                    return index;
                }
            }

            Assert.Fail("The wheel on a standing tower offers no sale.");

            return -1;
        }

        private static bool HiddenRoad(HexMap map, out int column, out int row, out Hex hidden, out UnitType type)
        {
            Ruleset rules = StreamingContent.ReadRuleset();
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            UpgradeLadder ladder = StreamingContent.ReadUpgrades(types);

            foreach (UnitType candidate in types.Types.Where(unit => unit.Role == UnitRole.Placed && unit.RangeMilliHex > 0 && !ladder.IsTargetOfAnEdge(unit.Id)))
            {
                for (row = 0; row < map.Height; row++)
                {
                    for (column = 0; column < map.Width; column++)
                    {
                        if (!Footing.Of(map, rules, candidate, column, row).Sound)
                        {
                            continue;
                        }

                        Hex from = Hex.FromOddRowOffset(column, row);
                        int range = Footing.RangeOf(map, rules, candidate, column, row);

                        foreach (Hex step in map.Route)
                        {
                            if (Reach.Shoots(from, map.LevelAt(from), range, step, map.LevelAt(step)) && !Sight.Clear(map, from, step))
                            {
                                hidden = step;
                                type = candidate;

                                return true;
                            }
                        }
                    }
                }
            }

            column = 0;
            row = 0;
            hidden = default;
            type = null;

            return false;
        }
    }
}
