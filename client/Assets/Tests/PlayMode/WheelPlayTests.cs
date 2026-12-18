using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Sim;
using UnityEngine;
using UnityEngine.TestTools;
using View;

namespace Tests.PlayMode
{
    public sealed class WheelPlayTests : ViewTest
    {
        private const float ClearOfTheBars = 24f;

        [UnityTest]
        public IEnumerator ARoundIsPlayedWithTheWheelOnly()
        {
            MatchRoot root = Playfield();
            MainMenu menu = OpenMenu(root);
            menu.StartRun();
            yield return null;

            RunLoop loop = root.Loop;
            ComposedRound round = root.Composing;

            Assert.That(
                PlaceAndUpgradeCandidate(root, out int column, out int row, out int rootIndex),
                Is.True,
                "Some cell on screen takes a root whose next rung the opening purse can also cover.");

            Vector2 hex = ScreenPointOf(root, column, row);

            Assert.That(root.Pointer.Click(hex), Is.False, "Opening the wheel changes nothing yet.");
            Assert.That(root.Wheel.IsOpen, Is.True);
            yield return null;

            Vector2 onTheRoot = root.Wheel.ScreenPointOf(rootIndex);
            root.Pointer.Point(onTheRoot);

            Assert.That(root.Wheel.Hovered, Is.EqualTo(rootIndex), "The wedge under the pointer lights.");
            Assert.That(root.Building.IsLit && root.Building.LitColumn == column && root.Building.LitRow == row, Is.True);

            UnitType placed = root.Wheel.Wedges[rootIndex].Type;

            Assert.That(root.Pointer.Click(onTheRoot), Is.True, "A click on a takeable wedge places.");
            Assert.That(root.Wheel.IsOpen, Is.False);
            Assert.That(round.StandingOn(column, row).Id, Is.EqualTo(placed.Id));

            root.Pointer.Click(hex);
            yield return null;

            Assert.That(root.Wheel.IsOpen, Is.True, "A click on the tower opens its ladder.");

            int rungIndex = FirstTakeable(root.Wheel.Wedges);
            Assert.That(rungIndex, Is.GreaterThanOrEqualTo(0));
            UnitType rung = root.Wheel.Wedges[rungIndex].Type;

            Assert.That(root.Pointer.Click(root.Wheel.ScreenPointOf(rungIndex)), Is.True, "A click on a rung upgrades.");
            Assert.That(round.StandingOn(column, row).Id, Is.EqualTo(rung.Id));
            Assert.That(round.Phase.Actions.Count, Is.EqualTo(2), "One place and one upgrade, both through the wheel.");

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Watching));
            Assert.That(root.Wheel, Is.Null, "The build chrome comes down with the commit.");

            for (int frame = 0; frame < 600 && root.Playback.Tick == 0; frame++)
            {
                yield return null;
            }

            Assert.That(root.Playback.Tick, Is.GreaterThan(0), "The committed round plays.");

            loop.Press();
            loop.Press();
            yield return null;

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building), "And the run moves on to the next build phase.");
            Assert.That(loop.Wave, Is.EqualTo(2));
            Assert.That(root.Composing.StandingOn(column, row).Id, Is.EqualTo(rung.Id), "The upgraded tower stands.");
        }

        [UnityTest]
        public IEnumerator EscapeClosesTheWheelBeforeItPauses()
        {
            MatchRoot root = Playfield();
            MainMenu menu = OpenMenu(root);
            menu.StartRun();
            yield return null;

            Assert.That(OpenableOnScreen(root, out int column, out int row), Is.True);
            root.Pointer.Click(ScreenPointOf(root, column, row));

            Assert.That(root.Wheel.IsOpen, Is.True);

            menu.Escape();

            Assert.That(root.Wheel.IsOpen, Is.False, "The first Escape closes the wheel.");
            Assert.That(menu.IsShown, Is.False, "And does not pause.");

            menu.Escape();

            Assert.That(menu.IsShown, Is.True, "The second pauses.");

            menu.Resume();
            yield return null;
            root.Pointer.Click(ScreenPointOf(root, column, row));
            menu.Pause();
            yield return null;

            Assert.That(root.Wheel.IsOpen, Is.False, "Pausing takes an open wheel down with the pointer.");
        }

        [UnityTest]
        public IEnumerator AClickOutsideTheWheelClosesItAndBuildsNothing()
        {
            MatchRoot root = Playfield();
            MainMenu menu = OpenMenu(root);
            menu.StartRun();
            yield return null;

            Assert.That(OpenableOnScreen(root, out int column, out int row), Is.True);
            root.Pointer.Click(ScreenPointOf(root, column, row));
            yield return null;

            Assert.That(root.Pointer.Click(ToScreen(root.Wheel, root.Wheel.Centre)), Is.False, "The hub is not a wedge.");
            Assert.That(root.Wheel.IsOpen, Is.False);

            root.Pointer.Click(ScreenPointOf(root, column, row));
            yield return null;

            Vector2 outside = ToScreen(root.Wheel, root.Wheel.Centre + new Vector2(root.Wheel.OuterRadius + 40f, 0f));

            Assert.That(root.Wheel.WedgeAt(outside), Is.EqualTo(HexWheel.Outside));
            Assert.That(root.Pointer.Click(outside), Is.False);
            Assert.That(root.Wheel.IsOpen, Is.False);
            Assert.That(root.Composing.Phase.Actions.Count, Is.EqualTo(0));
            Assert.That(root.Pointer.Dismiss(), Is.False, "Nothing is left to dismiss.");
        }

        [UnityTest]
        public IEnumerator TheWheelStaysOnScreenAndClearOfTheBarsAndFollowsItsHex()
        {
            MatchRoot root = Playfield();
            MainMenu menu = OpenMenu(root);
            menu.StartRun();
            yield return null;

            Assert.That(LowestOpenableOnScreen(root, out int column, out int row), Is.True);
            root.Pointer.Click(ScreenPointOf(root, column, row));
            yield return null;

            HexWheel wheel = root.Wheel;
            Rect area = wheel.Document.rootVisualElement.panel.visualTree.layout;
            float reach = wheel.OuterRadius;

            Assert.That(wheel.IsOpen, Is.True);
            Assert.That(wheel.Centre.x - reach, Is.GreaterThanOrEqualTo(0f));
            Assert.That(wheel.Centre.x + reach, Is.LessThanOrEqualTo(area.width));
            Assert.That(wheel.Centre.y - reach, Is.GreaterThanOrEqualTo(RunHeader.BarHeight), "Never under the header.");
            Assert.That(wheel.Centre.y + reach, Is.LessThanOrEqualTo(area.height - WaveBar.BarHeight), "Never under the wave bar.");

            Vector2 before = wheel.Anchor;

            root.CameraRig.PointAt(
                SceneFraming.CameraDefaultYawDegrees + 20f,
                SceneFraming.CameraDefaultPitchDegrees,
                root.CameraRig.FramedDistance);
            yield return null;

            Assert.That(wheel.IsOpen, Is.True, "Orbiting leaves the wheel open.");
            Assert.That((wheel.Column, wheel.Row), Is.EqualTo((column, row)));
            Assert.That(Vector2.Distance(wheel.Anchor, before), Is.GreaterThan(1f), "It follows its hex across the screen.");
        }

        private MainMenu OpenMenu(MatchRoot root) =>
            root.OpenMenu(
                TheMatchOnScreen.Seed,
                TheMatchOnScreen.Art(),
                new LaunchSettings { LobbyFolder = Scratch() });

        private static int FirstTakeable(IReadOnlyList<HexWheelWedge> wedges)
        {
            for (int index = 0; index < wedges.Count; index++)
            {
                if (wedges[index].Takeable)
                {
                    return index;
                }
            }

            return -1;
        }

        private static bool PlaceAndUpgradeCandidate(MatchRoot root, out int column, out int row, out int rootIndex)
        {
            ComposedRound round = root.Composing;

            for (int index = 0; index < round.Palette.Count; index++)
            {
                UnitType tower = round.Palette[index];

                if (!AffordsARungAbove(round, tower))
                {
                    continue;
                }

                foreach (Vector2Int cell in CellsClearOfTheBars(root))
                {
                    IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.At(round, cell.x, cell.y);

                    if (round.StandingOn(cell.x, cell.y) is null && wedges.Count > index && wedges[index].Takeable)
                    {
                        column = cell.x;
                        row = cell.y;
                        rootIndex = index;

                        return true;
                    }
                }
            }

            column = 0;
            row = 0;
            rootIndex = -1;

            return false;
        }

        private static bool AffordsARungAbove(ComposedRound round, UnitType tower)
        {
            foreach (UpgradeEdge edge in round.Ladder.Edges)
            {
                if (edge.From == tower.Id
                    && !round.Ladder.IsCapstoneEdge(edge.From, edge.To)
                    && round.PriceOf(tower) + round.PriceOf(round.TypeOf(edge.To)) <= round.Gold)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool OpenableOnScreen(MatchRoot root, out int column, out int row)
        {
            foreach (Vector2Int cell in CellsClearOfTheBars(root))
            {
                if (HexWheelChoices.At(root.Composing, cell.x, cell.y).Count > 0)
                {
                    column = cell.x;
                    row = cell.y;

                    return true;
                }
            }

            column = 0;
            row = 0;

            return false;
        }

        private static bool LowestOpenableOnScreen(MatchRoot root, out int column, out int row)
        {
            column = 0;
            row = 0;

            bool any = false;
            float lowest = float.MaxValue;

            foreach (Vector2Int cell in CellsClearOfTheBars(root))
            {
                float y = ScreenPointOf(root, cell.x, cell.y).y;

                if (y < lowest && HexWheelChoices.At(root.Composing, cell.x, cell.y).Count > 0)
                {
                    lowest = y;
                    column = cell.x;
                    row = cell.y;
                    any = true;
                }
            }

            return any;
        }

        private static IEnumerable<Vector2Int> CellsClearOfTheBars(MatchRoot root)
        {
            float scale = Screen.height / (float)RuntimePanel.ReferenceResolution.y;
            float bottom = (WaveBar.BarHeight + ClearOfTheBars) * scale;
            float top = Screen.height - ((RunHeader.BarHeight + ClearOfTheBars) * scale);

            for (int row = 0; row < root.Map.Height; row++)
            {
                for (int column = 0; column < root.Map.Width; column++)
                {
                    Vector3 point = root.CameraRig.Camera.WorldToScreenPoint(
                        HexGeometry.ToWorld(column, row, root.Map.LevelAt(column, row)));

                    if (point.z > 0f
                        && point.x > ClearOfTheBars * scale
                        && point.x < Screen.width - (ClearOfTheBars * scale)
                        && point.y > bottom
                        && point.y < top)
                    {
                        yield return new Vector2Int(column, row);
                    }
                }
            }
        }

        private static Vector2 ToScreen(HexWheel wheel, Vector2 panelPoint) => wheel.ToScreen(panelPoint);

        private static Vector2 ScreenPointOf(MatchRoot root, int column, int row) =>
            root.CameraRig.Camera.WorldToScreenPoint(
                HexGeometry.ToWorld(column, row, root.Map.LevelAt(column, row)));
    }
}
