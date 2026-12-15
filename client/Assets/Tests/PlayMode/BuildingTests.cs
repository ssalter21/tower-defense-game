using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sim;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    /// <summary>
    /// The board is clickable: a click on a hex opens the wheel there, a root
    /// chosen out of it stands on that hex, a standing tower's wheel carries
    /// its ladder, and nothing any of them does reaches the run.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Every legality assertion here is really an assertion about who
    /// decided.</b> The tests do not check that a corridor cell is refused —
    /// <c>sim</c> has tests for that. They check that the screen's answer is the
    /// same answer, because it came from the same call: prevention that drifted
    /// from refusal is the failure ADR-0051 is built to make impossible, and it
    /// would be invisible from either side alone.
    /// </para>
    /// <para>
    /// <b>Driven through the screen and not around it.</b> A placement is a
    /// world point projected to a screen point and clicked, so the picking, the
    /// wheel's choices and the composed phase are all in the path. The one
    /// thing simulated by hand is the device: <see cref="BuildInput.Click"/>
    /// takes the coordinate a mouse would have reported, which is the same split
    /// the camera rig's tests use.
    /// </para>
    /// </remarks>
    public class BuildingTests : ViewTest
    {
        /// <summary>Rows in <c>content/units.txt</c>, named so the tests read.</summary>
        private const int SoldierId = 11;

        private const int ArcherId = 3;

        private const int MageId = 4;

        private const int RangerId = 14;

        /// <summary>The sergeant: the soldier's first rung, forty-one gold.</summary>
        private const int SergeantId = 15;

        /// <summary>The overwatch: the archer line's capstone, bought with a token and no gold.</summary>
        private const int OverwatchId = 31;

        /// <summary>
        /// What a round-one run holds of the second currency. The first grant is
        /// at round three, so every test here that is about gold opens on none.
        /// </summary>
        private const int NoCapstoneTokens = 0;

        /// <summary>One capstone token: what a capstone edge costs, and all a grant round hands out.</summary>
        private const int OneCapstoneToken = 1;

        /// <summary>The druid: thirty gold and three and a half hexes, the cheapest reach on the roster.</summary>
        private const int DruidId = 28;

        /// <summary>The engineer: thirty gold and four hexes, lobbed slowly.</summary>
        private const int EngineerId = 35;

        /// <summary>The cleric: thirty-two gold and three hexes.</summary>
        private const int ClericId = 23;

        /// <summary>The barbarian: thirty-three gold and one hex, slow and heavy.</summary>
        private const int BarbarianId = 17;

        /// <summary>The rogue: thirty-three gold and two hexes, thrown fast.</summary>
        private const int RogueId = 32;

        /// <summary>The paladin: thirty-seven gold and one hex, holy.</summary>
        private const int PaladinId = 20;

        /// <summary>
        /// The roots, in the order the wheel lists them: one per tower line,
        /// cheapest first and then by id. The eighteen rungs above them are
        /// absent because each is some edge's target, so offering one would be
        /// offering a refusal.
        /// </summary>
        private static readonly int[] ThePalette =
        {
            PaladinId, SoldierId, DruidId, EngineerId, ClericId, BarbarianId, RogueId, ArcherId, MageId,
        };

        /// <summary>
        /// A cell of ground with nothing on it, well away from the corridor and
        /// high enough on the default screen to be nowhere near the chrome.
        /// </summary>
        private const int FreeColumn = 7;

        private const int FreeRow = 0;

        /// <summary>A second one, for the tests that build twice.</summary>
        private const int SecondColumn = 5;

        private const int SecondRow = 0;

        /// <summary>A cell the corridor runs through. Nothing may stand here.</summary>
        private const int CorridorColumn = 4;

        private const int CorridorRow = 1;

        [Test]
        public void TheWheelOnAnEmptyHexListsWhatMayBeBuilt()
        {
            MatchRoot root = Building(Opening());

            IReadOnlyList<UnitType> palette = root.Composing.Palette;

            Assert.That(
                Ids(palette),
                Is.EqualTo(ThePalette),
                "One root per tower line, cheapest first and then by id. No second or third rung is on "
                + "the wheel: each of the eighteen is some edge's target, so it is reached by upgrading "
                + "and never placed — offering one would be offering a refusal.");

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Wheel.IsOpen, Is.True);
            Assert.That(WedgeIds(root), Is.EqualTo(ThePalette), "The wheel lists the roots in the round's order.");
        }

        /// <summary>
        /// The wedge says a name and a price and nothing else. No type ids on
        /// screen, and none of the record's vocabulary — see ADR-0051 and #196.
        /// </summary>
        [Test]
        public void AWedgeIsANameAndAPrice()
        {
            MatchRoot root = Building(Opening());

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            IReadOnlyList<HexWheelWedge> wedges = root.Wheel.Wedges;

            Assert.That(Wording(wedges[0]), Does.Contain("Paladin"));
            Assert.That(Wording(wedges[0]), Does.Contain("25 gold"));
            Assert.That(Wording(wedges[1]), Does.Contain("Soldier"));
            Assert.That(Wording(wedges[7]), Does.Contain("Archer"));
            Assert.That(Wording(wedges[8]), Does.Contain("Mage"));

            foreach (HexWheelWedge wedge in wedges)
            {
                Assert.That(Wording(wedge).ToLowerInvariant(), Does.Not.Contain("ordinary"));
                Assert.That(Wording(wedge).ToLowerInvariant(), Does.Not.Contain("game changer"));
                Assert.That(Wording(wedge).ToLowerInvariant(), Does.Not.Contain("type"));
            }
        }

        [Test]
        public void AClickOpensTheWheelAndAWedgeStandsItsTowerOnTheHex()
        {
            MatchRoot root = Building(Opening());

            Assert.That(
                root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow)),
                Is.False,
                "Opening the wheel does not change the round.");
            Assert.That(root.Wheel.IsOpen, Is.True);
            Assert.That((root.Wheel.Column, root.Wheel.Row), Is.EqualTo((FreeColumn, FreeRow)));
            Assert.That(root.Composing.Phase.Actions.Count, Is.EqualTo(0));

            Assert.That(root.Pointer.Choose(IndexInPalette(root, ArcherId)), Is.True);
            Assert.That(root.Wheel.IsOpen, Is.False, "The wheel goes away once a tower is chosen.");

            UnitType standing = root.Composing.StandingOn(FreeColumn, FreeRow);

            Assert.That(standing, Is.Not.Null, "The tower is on the composed board.");
            Assert.That(standing.Id, Is.EqualTo(ArcherId));
            Assert.That(root.Composing.Phase.Actions.Count, Is.EqualTo(1));
            Assert.That(root.Composing.Phase.Actions[0].Kind, Is.EqualTo(ActionKind.Place));
            Assert.That(root.Composing.Phase.Actions[0].Column, Is.EqualTo(FreeColumn));
            Assert.That(root.Composing.Phase.Actions[0].Row, Is.EqualTo(FreeRow));
            Assert.That(root.Composing.Gold, Is.EqualTo(60), "A hundred, less what an Archer costs.");
        }

        /// <summary>
        /// The tower turns up on screen, at the cell it was clicked on, drawn
        /// with the model that unit type is drawn with everywhere else.
        /// </summary>
        [Test]
        public void ThePlacedTowerIsDrawnWhereItStands()
        {
            MatchRoot root = Building(Opening());

            Place(root, ArcherId, FreeColumn, FreeRow);

            Assert.That(root.Building.Towers.Count, Is.EqualTo(1));

            foreach (KeyValuePair<int, TowerView> drawn in root.Building.Towers)
            {
                Assert.That(drawn.Value.Type.Id, Is.EqualTo(ArcherId));
                Assert.That(drawn.Value.Model, Is.Not.Null);
                // At the cell's own level, and not at ground. The two-argument
                // overload was right for as long as the free cell happened to
                // stand on the bottom tier, and the regraded board put it half
                // a block up -- which is a fact about the map rather than about
                // the placement, so the expectation reads the map.
                Assert.That(
                    drawn.Value.transform.position,
                    Is.EqualTo(
                        HexGeometry.ToWorld(
                            FreeColumn, FreeRow, root.Map.LevelAt(FreeColumn, FreeRow)))
                        .Using(Near));
            }
        }

        /// <summary>
        /// The whole point of ray-plane picking rather than a fixed projection:
        /// the same click works after the camera has been turned, tilted past
        /// the top and flown off the middle of the board.
        /// </summary>
        [Test]
        public void ItPlacesFromARotatedCamera()
        {
            MatchRoot root = Building(Opening());
            OrbitCameraRig rig = root.CameraRig;

            rig.PointAt(137f, 62f, rig.FramedDistance * 0.8f);
            rig.Fly(new Vector3(0.1f, 0f, -0.05f));

            Assert.That(TryBuildableCellOnScreen(root, SoldierId, out int column, out int row), Is.True);

            root.Pointer.Click(ScreenPointOf(root, column, row));

            Assert.That((root.Wheel.Column, root.Wheel.Row), Is.EqualTo((column, row)));
            Assert.That(root.Pointer.Choose(IndexInPalette(root, SoldierId)), Is.True);
            Assert.That(root.Composing.StandingOn(column, row).Id, Is.EqualTo(SoldierId));
        }

        /// <summary>
        /// Prevention, not refusal: a hex lights where the wheel would open,
        /// and the wheel opens where <c>BuildPhase.Resolve</c> has something to
        /// accept — ground some root could stand on, or a tower with a rung
        /// above it.
        /// </summary>
        [Test]
        public void AHexLightsOnlyWhereTheWheelWouldOpen()
        {
            MatchRoot root = Building(Opening(gold: 1000, tokens: OneCapstoneToken));

            root.Pointer.Point(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Building.IsLit, Is.True);
            Assert.That((root.Building.LitColumn, root.Building.LitRow), Is.EqualTo((FreeColumn, FreeRow)));

            root.Pointer.Point(ScreenPointOf(root, CorridorColumn, CorridorRow));

            Assert.That(root.Building.IsLit, Is.False, "The corridor is not somewhere a tower may stand.");

            root.Pointer.Click(ScreenPointOf(root, CorridorColumn, CorridorRow));

            Assert.That(root.Wheel.IsOpen, Is.False, "And no wheel opens there.");

            Place(root, ArcherId, FreeColumn, FreeRow);
            root.Pointer.Point(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Building.IsLit, Is.True, "An Archer has a Ranger above it.");

            Climb(root, RangerId, FreeColumn, FreeRow);
            Climb(root, OverwatchId, FreeColumn, FreeRow);
            root.Pointer.Point(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Building.IsLit, Is.True, "An Overwatch is the top of its line, and it can still be sold.");

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Wheel.IsOpen, Is.True);
            Assert.That(root.Wheel.Wedges.Count, Is.EqualTo(1));
            Assert.That(root.Wheel.Wedges[0].Sells, Is.True, "Its wheel offers the sale and nothing else.");
        }

        /// <summary>
        /// An empty purse does not hide the ground: the hex lights and the
        /// wheel opens, every price in red, because the price is the
        /// explanation.
        /// </summary>
        [Test]
        public void AnEmptyHexLightsEvenWithAnEmptyPurse()
        {
            MatchRoot root = Building(Opening(gold: 0));

            root.Pointer.Point(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Building.IsLit, Is.True);

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Wheel.IsOpen, Is.True);
            Assert.That(root.Wheel.Wedges.Count, Is.EqualTo(ThePalette.Length));

            foreach (HexWheelWedge wedge in root.Wheel.Wedges)
            {
                Assert.That(wedge.Refused, Is.True, wedge.Word + " reads as affordable out of nothing.");
                Assert.That(wedge.Takeable, Is.False, wedge.Word + " may be taken out of nothing.");
            }
        }

        /// <summary>
        /// An unaffordable tower stays on the wheel, reads its price in red, and
        /// cannot be chosen. The price is the explanation, so the price is what
        /// changes.
        /// </summary>
        [Test]
        public void AnUnaffordableTowerReadsRedAndCannotBeChosen()
        {
            MatchRoot root = Building(Opening(gold: 35));

            Assert.That(
                Ids(root.Composing.Palette),
                Is.EqualTo(ThePalette),
                "The wheel does not shrink when the purse does.");

            Assert.That(root.Composing.CanAfford(root.Composing.Palette[0]), Is.True, "A Paladin is 25.");
            Assert.That(root.Composing.CanAfford(root.Composing.Palette[7]), Is.False, "An Archer is 40.");

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(WedgeIds(root), Is.EqualTo(ThePalette));
            Assert.That(root.Wheel.Wedges[0].Refused, Is.False);
            Assert.That(root.Wheel.Wedges[7].Refused, Is.True);
            Assert.That(root.Wheel.Wedges[7].Takeable, Is.False);
            Assert.That(PriceColour(root, 7), Is.Not.EqualTo(PriceColour(root, 0)));

            Assert.That(root.Pointer.Choose(7), Is.False);
            Assert.That(root.Wheel.IsOpen, Is.True, "A refused wedge leaves the wheel where it is.");
            Assert.That(root.Composing.Phase.Actions.Count, Is.EqualTo(0));
        }

        /// <summary>
        /// The price goes red as the round is composed, not only when it opens
        /// poor: spending is what makes the next thing unaffordable.
        /// </summary>
        [Test]
        public void PricesGoRedAsThePurseIsSpent()
        {
            MatchRoot root = Building(Opening());

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Color before = PriceColour(root, 8);

            Assert.That(root.Composing.CanAfford(root.Composing.Palette[8]), Is.True, "A Mage is 92 of 100.");
            Assert.That(root.Wheel.Wedges[8].Refused, Is.False);

            root.Pointer.Choose(IndexInPalette(root, SoldierId));
            root.Pointer.Click(ScreenPointOf(root, SecondColumn, SecondRow));

            Assert.That(root.Composing.Gold, Is.EqualTo(70));
            Assert.That(root.Composing.CanAfford(root.Composing.Palette[8]), Is.False);
            Assert.That(root.Wheel.Wedges[8].Refused, Is.True);
            Assert.That(PriceColour(root, 8), Is.Not.EqualTo(before));
        }

        [Test]
        public void ANumberKeyChoosesAWedgeOfTheOpenWheel()
        {
            MatchRoot root = Building(Opening(gold: 1000));

            Assert.That(root.Pointer.Shortcut(1), Is.False, "No wheel is open, so a key chooses nothing.");
            Assert.That(root.Composing.Phase.Actions.Count, Is.EqualTo(0));

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Pointer.Shortcut(HexWheel.ShortcutCount), Is.False, "There is no tenth key.");
            Assert.That(root.Wheel.IsOpen, Is.True);
            Assert.That(root.Composing.Phase.Actions.Count, Is.EqualTo(0));

            Assert.That(root.Pointer.Shortcut(1), Is.True);
            Assert.That(root.Composing.StandingOn(FreeColumn, FreeRow).Id, Is.EqualTo(SoldierId), "The second wedge.");

            root.Pointer.Click(ScreenPointOf(root, SecondColumn, SecondRow));

            Assert.That(root.Pointer.Shortcut(HexWheel.ShortcutCount - 1), Is.True);
            Assert.That(
                root.Composing.StandingOn(SecondColumn, SecondRow).Id,
                Is.EqualTo(MageId),
                "The ninth wedge. Nine lines and nine shortcuts, so the last key reaches the last root.");
        }

        /// <summary>
        /// An upgrade names its target by hex, so it is offered at the hex: the
        /// tower standing there is what decides which rungs exist.
        /// </summary>
        [Test]
        public void ClickingAPlacedTowerOffersItsLadderThere()
        {
            MatchRoot root = Building(Opening());

            Place(root, ArcherId, FreeColumn, FreeRow);

            Assert.That(root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow)), Is.False);
            Assert.That(root.Wheel.IsOpen, Is.True);
            Assert.That((root.Wheel.Column, root.Wheel.Row), Is.EqualTo((FreeColumn, FreeRow)));

            List<HexWheelWedge> rungs = Designed(root);

            Assert.That(rungs.Count, Is.EqualTo(1));
            Assert.That(rungs[0].Word, Is.EqualTo("Ranger"));
            Assert.That(rungs[0].Price, Is.EqualTo("40 gold"));
            Assert.That(rungs[0].Takeable, Is.True);
            Assert.That(
                root.Wheel.Wedges.Count(wedge => wedge.Undesigned),
                Is.EqualTo(1),
                "The capstone above the Ranger is held for by one wordless wedge.");
            Assert.That(root.Wheel.Wedges.Last().Sells, Is.True, "And the Archer can be sold.");
        }

        [Test]
        public void TakingARungClimbsTheLadderInPlace()
        {
            MatchRoot root = Building(Opening());

            Place(root, ArcherId, FreeColumn, FreeRow);
            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            int ordinal = root.Composing.Board.Placements[0].Id;

            Assert.That(root.Pointer.Choose(WedgeOf(root, RangerId)), Is.True);

            Assert.That(root.Composing.StandingOn(FreeColumn, FreeRow).Id, Is.EqualTo(RangerId));
            Assert.That(root.Composing.Board.Count, Is.EqualTo(1), "An upgrade replaces, it does not add.");
            Assert.That(
                root.Composing.Board.Placements[0].Id,
                Is.EqualTo(ordinal),
                "A placement keeps its ordinal across an upgrade.");

            Assert.That(root.Composing.Gold, Is.EqualTo(20), "A hundred, less an Archer and a Ranger.");
            Assert.That(root.Wheel.IsOpen, Is.False, "The wheel goes away once a rung is taken.");
            Assert.That(root.Building.Towers[ordinal].Type.Id, Is.EqualTo(RangerId), "And it is redrawn.");
        }

        /// <summary>
        /// A capstone can be taken only where the round holds a token, and the
        /// wedge says what it costs in the currency that buys it.
        /// </summary>
        /// <remarks>
        /// Prevention at a hex again, in the second currency: whether a wedge
        /// can be taken is decided by resolving the candidate, so a rung nobody
        /// can pay for is refused through exactly the call that would refuse it.
        /// What is new is that the price on the wedge is read off the ladder
        /// rather than off the target's cost column — the overwatch has one,
        /// sixty gold, and nothing charges it.
        /// </remarks>
        [Test]
        public void ACapstoneIsTakeableOnlyWithATokenAndSaysWhatItCosts()
        {
            MatchRoot root = Building(Opening(gold: 1000, tokens: NoCapstoneTokens));

            Place(root, ArcherId, FreeColumn, FreeRow);
            Climb(root, RangerId, FreeColumn, FreeRow);

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(
                root.Composing.UpgradesOn(FreeColumn, FreeRow),
                Is.Empty,
                "A capstone was offered to a round holding no token, out of a purse holding a thousand.");
            Assert.That(root.Wheel.IsOpen, Is.True, "The wheel opens on the capstone it cannot buy.");

            HexWheelWedge refused = root.Wheel.Wedges[WedgeOf(root, OverwatchId)];

            Assert.That(refused.Refused, Is.True, "A ranger with no token reads its capstone in red.");
            Assert.That(refused.Takeable, Is.False);

            int goldBefore = root.Composing.Gold;

            Assert.That(root.Pointer.Choose(WedgeOf(root, OverwatchId)), Is.False);
            Assert.That(root.Composing.StandingOn(FreeColumn, FreeRow).Id, Is.EqualTo(RangerId));
            Assert.That(root.Composing.Gold, Is.EqualTo(goldBefore));

            MatchRoot held = Building(Opening(gold: 1000, tokens: OneCapstoneToken));

            Place(held, ArcherId, FreeColumn, FreeRow);
            Climb(held, RangerId, FreeColumn, FreeRow);

            held.Pointer.Click(ScreenPointOf(held, FreeColumn, FreeRow));

            List<HexWheelWedge> rungs = Designed(held);

            Assert.That(rungs.Count, Is.EqualTo(1));
            Assert.That(Wording(rungs[0]), Does.Contain("Overwatch"));
            Assert.That(Wording(rungs[0]), Does.Contain("1 capstone"));
            Assert.That(
                Wording(rungs[0]),
                Does.Not.Contain("token"),
                "The currency is a capstone, signed 13 September 2026; 'token' is the code's word, not the player's.");
            Assert.That(
                Wording(rungs[0]),
                Does.Not.Contain("gold"),
                "A capstone carries no gold price, so the wedge must not name one.");
            Assert.That(rungs[0].Takeable, Is.True);

            int gold = held.Composing.Gold;

            Assert.That(held.Pointer.Choose(WedgeOf(held, OverwatchId)), Is.True);

            Assert.That(held.Composing.StandingOn(FreeColumn, FreeRow).Id, Is.EqualTo(OverwatchId));
            Assert.That(held.Composing.Gold, Is.EqualTo(gold), "A capstone took gold out of the purse.");
        }

        /// <summary>
        /// A tower whose rung the purse cannot cover still opens its wheel, and
        /// the rung on it is red and cannot be taken. Prevention at a hex.
        /// </summary>
        [Test]
        public void ATowerWithNoAffordableUpgradeShowsItsRungRefused()
        {
            MatchRoot root = Building(Opening(gold: 105));

            Place(root, SoldierId, FreeColumn, FreeRow);
            Place(root, ArcherId, SecondColumn, SecondRow);

            Assert.That(root.Composing.Gold, Is.EqualTo(35), "A hundred and five, less 30 and 40.");

            Assert.That(root.Composing.UpgradesOn(FreeColumn, FreeRow), Is.Empty, "A Sergeant is 41.");

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Wheel.IsOpen, Is.True, "A Soldier with a rung above it opens its wheel.");
            Assert.That(root.Wheel.Wedges[WedgeOf(root, SergeantId)].Refused, Is.True);
            Assert.That(root.Pointer.Choose(WedgeOf(root, SergeantId)), Is.False);
            Assert.That(root.Composing.StandingOn(FreeColumn, FreeRow).Id, Is.EqualTo(SoldierId));

            root.Pointer.Dismiss();

            Assert.That(root.Composing.UpgradesOn(SecondColumn, SecondRow), Is.Empty, "A Ranger is 40.");

            root.Pointer.Click(ScreenPointOf(root, SecondColumn, SecondRow));

            Assert.That(root.Wheel.IsOpen, Is.True, "An Archer with a rung above it opens its wheel.");
            Assert.That(root.Wheel.Wedges[WedgeOf(root, RangerId)].Refused, Is.True);
            Assert.That(root.Pointer.Choose(WedgeOf(root, RangerId)), Is.False);
            Assert.That(root.Composing.StandingOn(SecondColumn, SecondRow).Id, Is.EqualTo(ArcherId));
            Assert.That(root.Composing.Phase.Actions.Count, Is.EqualTo(2), "Neither refusal reached the phase.");
            Assert.That(root.Composing.Gold, Is.EqualTo(35));
        }

        /// <summary>
        /// <b>No input reaches the simulation.</b> Everything above composes a
        /// phase in a local; the run is untouched until somebody commits, which
        /// is a thing nothing on this screen can do yet.
        /// </summary>
        [Test]
        public void NothingClickedReachesTheRun()
        {
            MatchRoot root = Playfield();
            UnitTypeTable types = Types();

            Ruleset rules = StreamingContent.ReadRuleset();
            UpgradeLadder ladder = StreamingContent.ReadUpgrades(types);

            var run = new Run(
                root.Map,
                rules,
                types,
                ladder,
                FieldPool.Canned(
                    root.Map,
                    rules,
                    types,
                    ladder,
                    StreamingContent.ReadDefense(types),
                    StreamingContent.ReadWave(types)),
                TheMatchOnScreen.Seed);

            root.BeginBuilding(ComposedRound.For(run), TheMatchOnScreen.Art());

            Place(root, ArcherId, FreeColumn, FreeRow);

            Assert.That(root.Composing.Board.Count, Is.EqualTo(1));
            Assert.That(run.Board.Count, Is.EqualTo(0), "The run's board has not moved.");
            Assert.That(run.Purse.Gold, Is.EqualTo(100), "Nor has its purse.");
            Assert.That(run.Round, Is.EqualTo(0), "Nor has its round.");
        }

        /// <summary>
        /// A click on the wheel stops at the wheel. Which way up a screen point
        /// is read is the one thing here a reasonable person could get
        /// backwards, and getting it backwards is invisible: the wedge would
        /// still choose and the tower would <i>also</i> land on whatever hex was
        /// behind it.
        /// </summary>
        /// <remarks>
        /// A frame has to pass first. A runtime panel lays out when it is
        /// updated, and asking an unlaid-out panel what is under a point gets
        /// nothing under anything — which would pass an assertion that a far
        /// corner is clear while proving nothing about the wheel. So both are
        /// asserted, and the pair is what pins the orientation.
        /// </remarks>
        [UnityTest]
        public IEnumerator TheWheelSwallowsTheClicksThatLandOnIt()
        {
            MatchRoot root = Building(Opening());

            yield return null;

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));
            root.Wheel.Settle();

            yield return null;
            yield return null;

            int archer = IndexInPalette(root, ArcherId);
            Vector2 onAWedge = root.Wheel.ScreenPointOf(archer);
            Vector2 centre = root.Wheel.ToScreen(root.Wheel.Centre);
            var farCorner = new Vector2(
                centre.x < Screen.width * 0.5f ? Screen.width - 2f : 2f,
                centre.y < Screen.height * 0.5f ? Screen.height - 2f : 2f);

            Assert.That(root.Wheel.Covers(onAWedge), Is.True, "A point on a wedge.");
            Assert.That(root.Wheel.WedgeAt(onAWedge), Is.EqualTo(archer), "The wedge it was taken from.");
            Assert.That(root.Wheel.Covers(farCorner), Is.False, "A point well outside the wheel.");

            root.Pointer.Point(onAWedge);

            Assert.That(root.Wheel.Hovered, Is.EqualTo(archer));
            Assert.That(
                (root.Building.LitColumn, root.Building.LitRow),
                Is.EqualTo((FreeColumn, FreeRow)),
                "While the wheel is open its own hex stays lit, whatever is under the pointer.");

            bool behind = root.Pointer.TryPick(onAWedge, out int column, out int row);

            Assert.That(root.Pointer.Click(onAWedge), Is.True);
            Assert.That(root.Composing.StandingOn(FreeColumn, FreeRow).Id, Is.EqualTo(ArcherId));
            Assert.That(
                root.Composing.Phase.Actions.Count,
                Is.EqualTo(1),
                "A click on a wedge must not also land on the board behind it.");

            if (behind && (column, row) != (FreeColumn, FreeRow))
            {
                Assert.That(root.Composing.StandingOn(column, row), Is.Null);
            }
        }

        /// <summary>
        /// The build chrome reaches the bottom edge of the screen. The wave row
        /// is drawn down there, so a gap under it is a strip of board the player
        /// can see, cannot reach past the panels above it, and has no reason to
        /// expect to be dead.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>The point is a literal, on purpose.</b> The defect this pins was a
        /// bar anchored to <c>PlaybackControls</c>'s height — watch mode's
        /// chrome, which <see cref="RunLoop.Commit"/> only puts up after it has
        /// taken this chrome down — and every assertion in this file computed
        /// its click point from that same expression, so all of them moved with
        /// it. An assertion written in the layout's own arithmetic cannot see a
        /// layout mistake.
        /// </para>
        /// <para>
        /// Two reference units up rather than zero: the bottom row of pixels is
        /// where a rounding disagreement between the panel's scale and the
        /// screen's height would land, and this test is about a bar being off
        /// the floor rather than about a pixel.
        /// </para>
        /// </remarks>
        [UnityTest]
        public IEnumerator TheBuildChromeReachesTheBottomEdge()
        {
            MatchRoot root = Building(Opening());

            yield return null;
            yield return null;

            float scale = Screen.height / 1080f;
            var onTheEdge = new Vector2(Screen.width * 0.5f, 2f * scale);

            Assert.That(
                root.Wave.Covers(onTheEdge),
                Is.True,
                "The bottom edge of the screen in build mode is the wave row.");

            Assert.That(root.Pointer.Click(onTheEdge), Is.False);
            Assert.That(root.Wheel.IsOpen, Is.False, "And a click there is the row's, not the board's.");
            Assert.That(root.Composing.Phase.Actions.Count, Is.EqualTo(0));
        }

        /// <summary>
        /// The wheel at a hex hangs on the same premise the chrome guard does:
        /// that a panel's <c>y</c> runs down from the top while a screen point's
        /// runs up from the bottom. Pinned here, because the two use different
        /// engine calls to cross that boundary and only one of them is exercised
        /// by the guard.
        /// </summary>
        [UnityTest]
        public IEnumerator AHexProjectsIntoThePanelTheSameWayUp()
        {
            MatchRoot root = Building(Opening());

            yield return null;

            IPanel panel = root.Wheel.Document.rootVisualElement.panel;
            Camera camera = root.CameraRig.Camera;
            Vector3 world = HexGeometry.ToWorld(FreeColumn, FreeRow);

            Vector3 screen = camera.WorldToScreenPoint(world);
            Vector2 expected = RuntimePanelUtils.ScreenToPanel(panel, RuntimePanel.Downwards(screen));
            Vector2 projected = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, camera);

            Assert.That(projected.x, Is.EqualTo(expected.x).Within(1f));
            Assert.That(projected.y, Is.EqualTo(expected.y).Within(1f));
        }

        // ---------------------------------------------------------------
        // Scaffolding
        // ---------------------------------------------------------------

        private static readonly IEqualityComparer<Vector3> Near = new Nearly();

        private MatchRoot Building(ComposedRound round)
        {
            MatchRoot root = Playfield();

            root.BeginBuilding(round, TheMatchOnScreen.Art());

            return root;
        }

        /// <summary>
        /// A round opening on an empty board with as much gold as the caller
        /// says, priced and laddered out of the shipped content.
        /// </summary>
        private static ComposedRound Opening(
            int gold = 100, WaveScript carried = null, int tokens = NoCapstoneTokens)
        {
            UnitTypeTable types = Types();
            Ruleset rules = StreamingContent.ReadRuleset();

            return new ComposedRound(
                wave: 1,
                carried ?? WaveScript.Nothing,
                StreamingContent.ReadUpgrades(types),
                Purse.Holding(gold),
                tokens,
                CostTable.From(rules, types),
                types,
                StreamingContent.ReadMap(),
                Board.Empty);
        }

        private static UnitTypeTable Types() => StreamingContent.ReadUnitTypes();

        /// <summary>
        /// Stands a root on a cell the way a hand does: click the hex to open
        /// the wheel, then choose the root out of it.
        /// </summary>
        private static void Place(MatchRoot root, int typeId, int column, int row)
        {
            root.Pointer.Click(ScreenPointOf(root, column, row));

            Assert.That(
                root.Pointer.Choose(IndexInPalette(root, typeId)),
                Is.True,
                "The wheel did not stand type id " + typeId + " at " + column + ", " + row);
        }

        /// <summary>
        /// Climbs the tower on a cell into a rung: click the hex to open its
        /// wheel, then choose the rung out of it.
        /// </summary>
        private static void Climb(MatchRoot root, int typeId, int column, int row)
        {
            root.Pointer.Click(ScreenPointOf(root, column, row));

            Assert.That(
                root.Pointer.Choose(WedgeOf(root, typeId)),
                Is.True,
                "The wheel did not climb " + column + ", " + row + " into type id " + typeId);
        }

        private static int IndexInPalette(MatchRoot root, int typeId)
        {
            for (int index = 0; index < root.Composing.Palette.Count; index++)
            {
                if (root.Composing.Palette[index].Id == typeId)
                {
                    return index;
                }
            }

            Assert.Fail("No root on the wheel for type id " + typeId);

            return -1;
        }

        private static int WedgeOf(MatchRoot root, int typeId)
        {
            for (int index = 0; index < root.Wheel.Wedges.Count; index++)
            {
                HexWheelWedge wedge = root.Wheel.Wedges[index];

                if (!wedge.Undesigned && wedge.Type.Id == typeId)
                {
                    return index;
                }
            }

            Assert.Fail("The wheel does not carry type id " + typeId);

            return -1;
        }

        private static List<HexWheelWedge> Designed(MatchRoot root)
        {
            var designed = new List<HexWheelWedge>();

            foreach (HexWheelWedge wedge in root.Wheel.Wedges)
            {
                if (!wedge.Undesigned && !wedge.Sells)
                {
                    designed.Add(wedge);
                }
            }

            return designed;
        }

        private static int[] WedgeIds(MatchRoot root)
        {
            List<HexWheelWedge> designed = Designed(root);
            var ids = new int[designed.Count];

            for (int index = 0; index < ids.Length; index++)
            {
                ids[index] = designed[index].Type.Id;
            }

            return ids;
        }

        private static Vector2 ScreenPointOf(MatchRoot root, int column, int row) =>
            root.CameraRig.Camera.WorldToScreenPoint(
                HexGeometry.ToWorld(column, row, root.Map.LevelAt(column, row)));

        /// <summary>
        /// A cell that could take the named tower and is high enough on the
        /// screen to be clear of the chrome along the bottom.
        /// </summary>
        private static bool TryBuildableCellOnScreen(MatchRoot root, int typeId, out int column, out int row)
        {
            Camera camera = root.CameraRig.Camera;

            for (row = 0; row < root.Map.Height; row++)
            {
                for (column = 0; column < root.Map.Width; column++)
                {
                    Vector3 screen = camera.WorldToScreenPoint(
                        HexGeometry.ToWorld(column, row, root.Map.LevelAt(column, row)));

                    if (screen.z > 0f
                        && screen.y > Screen.height * 0.4f
                        && root.Composing.Allows(BuildAction.Of(ActionKind.Place, typeId, column, row)))
                    {
                        return true;
                    }
                }
            }

            column = 0;
            row = 0;

            return false;
        }

        private static int[] Ids(IReadOnlyList<UnitType> types)
        {
            var ids = new int[types.Count];

            for (int index = 0; index < ids.Length; index++)
            {
                ids[index] = types[index].Id;
            }

            return ids;
        }

        private static string Wording(HexWheelWedge wedge) => wedge.Word + " " + wedge.Price;

        /// <summary>
        /// The colour a wedge's price is written in. Read off the inline style
        /// rather than the resolved one, because a panel in a headless run has
        /// never been laid out and resolves nothing.
        /// </summary>
        private static Color PriceColour(MatchRoot root, int index)
        {
            string name = "Wedge " + root.Wheel.Wedges[index].Word;

            foreach (VisualElement label in root.Wheel.Labels)
            {
                if (label.name == name)
                {
                    return label.Q<Label>("Price").style.color.value;
                }
            }

            Assert.Fail("No label on the wheel called " + name);

            return default;
        }

        /// <summary>Vector equality to a tenth of a millimetre.</summary>
        private sealed class Nearly : IEqualityComparer<Vector3>
        {
            public bool Equals(Vector3 left, Vector3 right) => (left - right).sqrMagnitude < 1e-8f;

            public int GetHashCode(Vector3 vector) => vector.GetHashCode();
        }
    }
}
