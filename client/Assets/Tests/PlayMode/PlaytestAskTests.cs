using System.Collections;
using System.Text;
using NUnit.Framework;
using Sim;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public class PlaytestAskTests : ViewTest
    {
        private const int NoCapstoneTokens = 0;

        private const int MinionId = 1;

        private const int ArcherId = 3;

        private const int MageId = 4;

        private const int SkeletonMageId = 7;

        private const int SkeletonWarriorId = 13;

        private const int ShieldWallId = 16;

        private const int BoneGolemId = 39;

        private const int AbominationId = 42;

        private const int FreeColumn = 7;

        private const int FreeRow = 0;

        [UnityTest]
        public IEnumerator HoveringACreepOnTheBarShowsItsCardWithItsStats()
        {
            MatchRoot root = Building(Opening());

            Send(root, 0, SkeletonMageId);

            yield return null;
            yield return null;

            root.Wave.Inspect(0);

            CreepCard card = root.Wave.Card;
            UnitType mage = Types().ById(SkeletonMageId);

            Assert.That(card.IsShown, Is.True);
            Assert.That(card.Showing.Id, Is.EqualTo(SkeletonMageId));
            Assert.That(Wording(card.Card), Does.Contain("Skeleton Mage"));
            Assert.That(card.Card.Q<Label>("Price").text, Is.EqualTo("19 gold"));
            Assert.That(Figure(card, CreepCard.HealthLabel), Is.EqualTo("2400"));
            Assert.That(Figure(card, CreepCard.SpeedLabel), Is.EqualTo(CreepCard.SpeedOf(mage)));
            Assert.That(Figure(card, CreepCard.ArmourLabel), Is.EqualTo("25"));
            Assert.That(Figure(card, CreepCard.LeakLabel), Is.EqualTo("19"));
            Assert.That(card.Card.Q<Label>("ArmourType").text, Is.EqualTo("ARCANE"));
            Assert.That(card.Effect, Is.EqualTo("Hastens nearby allied creeps"));
            Assert.That(card.Card.Q("Tile"), Is.Not.Null, "It carries the creep's portrait.");

            root.Wave.StopInspecting();

            Assert.That(card.IsShown, Is.False);
        }

        [UnityTest]
        public IEnumerator EveryRowOfTheCreepListHasAPortraitFitsItsWordsAndShowsACardOnHover()
        {
            MatchRoot root = Building(Opening(gold: 400));

            root.Wave.Open(0);

            yield return null;
            yield return null;

            Assert.That(root.Wave.Choices.Count, Is.GreaterThan(10));

            int warrior = -1;

            for (int index = 0; index < root.Wave.Choices.Count; index++)
            {
                Button row = root.Wave.Choices[index];
                Vector2 needed = row.MeasureTextSize(row.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);

                Assert.That(row.Q("Tile"), Is.Not.Null, row.text + " has no portrait.");
                Assert.That(needed.x, Is.LessThanOrEqualTo(row.contentRect.width + 0.5f), row.text + " is clipped.");

                Rect list = ListOf(row).worldBound;

                Assert.That(row.worldBound.xMax, Is.LessThanOrEqualTo(list.xMax + 0.5f), row.text + " falls off the list's right edge.");
                Assert.That(row.worldBound.yMax, Is.LessThanOrEqualTo(list.yMax + 0.5f), row.text + " falls off the list's bottom edge.");
                Assert.That(row.worldBound.xMax, Is.LessThanOrEqualTo(row.panel.visualTree.worldBound.xMax + 0.5f), row.text + " is off the screen.");

                if (row.text.StartsWith("Skeleton Warrior", System.StringComparison.Ordinal))
                {
                    warrior = index;
                }
            }

            Assert.That(warrior, Is.GreaterThanOrEqualTo(0));
            Assert.That(Offered(root, AbominationId), Is.True, "A purse that covers it is offered the Abomination.");
            Assert.That(Offered(root, BoneGolemId), Is.True, "And the Bone Golem.");

            root.Wave.InspectChoice(warrior);

            Assert.That(root.Wave.Card.IsShown, Is.True);
            Assert.That(root.Wave.Card.Showing.Id, Is.EqualTo(SkeletonWarriorId));
            Assert.That(Figure(root.Wave.Card, CreepCard.HealthLabel), Is.EqualTo("3400"));
        }

        [Test]
        public void PlusAndMinusOnABoxChangeTheCountAndTheCost()
        {
            MatchRoot root = Building(Opening());

            Send(root, 0, MinionId);

            Assert.That(root.Wave.Boxes[0].Q<Button>("More"), Is.Not.Null);
            Assert.That(root.Wave.Boxes[0].Q<Button>("Fewer"), Is.Not.Null);
            Assert.That(root.Wave.Boxes[0].Q<Label>("SlotCost").text, Is.EqualTo("10 gold"));

            root.Wave.Increase(0);
            root.Wave.Increase(0);

            Assert.That(root.Composing.Slots[0].Count, Is.EqualTo(3));
            Assert.That(root.Composing.Gold, Is.EqualTo(70));
            Assert.That(root.Wave.Boxes[0].Q<Label>("Sending").text, Is.EqualTo("x3"));
            Assert.That(root.Wave.Boxes[0].Q<Label>("SlotCost").text, Is.EqualTo("30 gold"));
            Assert.That(root.Wave.IsListing, Is.False, "No menu was opened to do it.");

            root.Wave.Decrease(0);

            Assert.That(root.Composing.Slots[0].Count, Is.EqualTo(2));
            Assert.That(root.Composing.Gold, Is.EqualTo(80));
            Assert.That(root.Wave.Boxes[0].Q<Label>("SlotCost").text, Is.EqualTo("20 gold"));
        }

        [Test]
        public void APlusThePurseCannotCoverIsRefusedAndCounted()
        {
            MatchRoot root = Building(Opening(gold: 10));

            Send(root, 0, MinionId);

            int refusals = root.Composing.Refusals;

            root.Wave.Increase(0);

            Assert.That(root.Composing.Slots[0].Count, Is.EqualTo(1), "Nothing was bought.");
            Assert.That(root.Composing.Gold, Is.EqualTo(0));
            Assert.That(
                root.Composing.Refusals,
                Is.EqualTo(refusals + 1),
                "The refusal is counted where the header's red flash and refusal sound read it.");
        }

        [UnityTest]
        public IEnumerator AGrantedCapstoneIsCelebratedAndTheCelebrationGoesAway()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());
            RunHeader header = loop.Header;

            Assert.That(header.IsCelebrating, Is.False, "Nothing is granted at wave one.");

            loop.Press();
            loop.Press();
            loop.Press();
            header.Follow();

            Assert.That(header.IsCelebrating, Is.False, "Nor at wave two.");

            loop.Press();
            loop.Press();
            loop.Press();
            header.Follow();

            Assert.That(loop.CapstoneTokensHeld, Is.EqualTo(1));
            Assert.That(header.IsCelebrating, Is.True, "Wave three grants the first capstone.");
            Assert.That(header.Celebration.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(Wording(header.Celebration), Does.Contain(RunHeader.CelebrationTitle));
            Assert.That(header.Celebration.Q("CapstoneIcon"), Is.Not.Null, "It carries the star.");

            using (PointerDownEvent press = PointerDownEvent.GetPooled())
            {
                press.target = header.Celebration;
                header.Celebration.SendEvent(press);
            }

            Assert.That(header.IsCelebrating, Is.False, "A click dismisses it.");

            yield return new WaitForSecondsRealtime(0.5f);

            Assert.That(header.Celebration.style.display.value, Is.EqualTo(DisplayStyle.None));

            header.Follow();

            Assert.That(header.IsCelebrating, Is.False, "The same grant is not celebrated twice.");

            header.Celebrate();

            Assert.That(header.IsCelebrating, Is.True);

            yield return new WaitForSecondsRealtime(RunHeader.CelebrationSeconds + 0.75f);

            Assert.That(header.IsCelebrating, Is.False, "Left alone it goes by itself.");
            Assert.That(header.Celebration.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void ASlowingTowerSaysSoOnItsCardAndAPureDamageOneSaysNothing()
        {
            UnitTypeTable types = Types();
            var readout = new HexWheelReadout();

            readout.Show(new HexWheelWedge(types.ById(ShieldWallId), "41 gold", false, null));

            Assert.That(readout.Effect, Is.EqualTo("Slows nearby enemies"));
            Assert.That(readout.Card.Q<Label>("Effect").text, Is.EqualTo("Slows nearby enemies"));

            readout.Show(new HexWheelWedge(types.ById(ArcherId), "40 gold", false, null));

            Assert.That(readout.Effect, Is.Empty);
            Assert.That(readout.Card.Q<Label>("Effect"), Is.Null);
        }

        [Test]
        public void TheWheelShowsTheEffectLineOnHover()
        {
            MatchRoot root = Building(Opening(gold: 200));

            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));

            Assert.That(root.Wheel.IsOpen, Is.True);

            root.Wheel.Settle();
            root.Wheel.Hover(WedgeOf(root, MageId));

            Assert.That(root.Wheel.Readout.Q<Label>("Effect").text, Is.EqualTo("Blasts the enemies around its target"));

            root.Wheel.Hover(WedgeOf(root, ArcherId));

            Assert.That(root.Wheel.Readout.Q<Label>("Effect"), Is.Null);
        }

        [Test]
        public void EveryRowThatDoesMoreThanDamageHasALineAndNoOtherRowDoes()
        {
            foreach (UnitType type in Types().Types)
            {
                bool more = type.Bubble.Present || type.Targets > 1 || !(type.Raises is null) || !(type.Becomes is null)
                    || type.ImmuneToSlow || type.SightingPercent < UnitTypeTable.OrdinarySightingPercent;

                Assert.That(EffectWords.Of(type).Count > 0, Is.EqualTo(more), type.Label);
            }
        }

        [Test]
        public void EveryUnitRowHasAFlavourLineShortEnoughForACard()
        {
            foreach (UnitType type in Types().Types)
            {
                string line = FlavourWords.Of(type);

                Assert.That(line, Is.Not.Empty, type.Label + " has no flavour line.");
                Assert.That(line.Length, Is.LessThanOrEqualTo(FlavourWords.MostCharacters), type.Label + "'s flavour line is too long.");
            }
        }

        [UnityTest]
        public IEnumerator TheCreepCardAndTheWheelCardCarryTheFlavourLineAboveTheEffectLine()
        {
            MatchRoot root = Building(Opening(gold: 200));

            Send(root, 0, SkeletonMageId);

            yield return null;
            yield return null;

            root.Wave.Inspect(0);

            CreepCard card = root.Wave.Card;

            Assert.That(card.Flavour, Is.EqualTo("Caster that keeps the pack moving"));
            Assert.That(card.Card.Q<Label>("Flavour").text, Is.EqualTo(card.Flavour));
            Assert.That(Above(card.Card, "Flavour", "Effect"), Is.True, "The flavour line sits above the effect line.");

            root.Wave.StopInspecting();
            root.Pointer.Click(ScreenPointOf(root, FreeColumn, FreeRow));
            root.Wheel.Settle();
            root.Wheel.Hover(WedgeOf(root, MageId));

            Assert.That(root.Wheel.Readout.Q<Label>("Flavour").text, Is.EqualTo("Slow, costly caster for crowded roads"));
            Assert.That(Above(root.Wheel.Readout, "Flavour", "Effect"), Is.True);

            root.Wheel.Hover(WedgeOf(root, ArcherId));

            Assert.That(root.Wheel.Readout.Q<Label>("Flavour").text, Is.EqualTo("Steady bowman with a decent reach"));
            Assert.That(root.Wheel.Readout.Q<Label>("Effect"), Is.Null);
        }

        [UnityTest]
        public IEnumerator EachReplayKeepsItsPlaceWhenTheTabsAreFlipped()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());

            root.Wave.Open(0);
            root.Wave.Choose(root.Composing.Sendable(0)[0]);
            loop.Press();

            yield return null;

            root.Playback.SeekTo(root.Playback.FinalTick / 2);
            root.Playback.IsPaused = true;
            int defence = root.Playback.Tick;

            Assert.That(defence, Is.GreaterThan(0));

            loop.Watch(attacking: true);

            Assert.That(root.Playback.Tick, Is.EqualTo(0), "Offence has not been watched yet.");

            root.Playback.SeekTo(root.Playback.FinalTick / 3);
            root.Playback.Speed = 4f;
            root.Playback.IsPaused = true;
            int offence = root.Playback.Tick;

            loop.Watch(attacking: false);

            Assert.That(root.Playback.Tick, Is.EqualTo(defence), "Defence is back where it was left.");
            Assert.That(root.Playback.IsPaused, Is.True);
            Assert.That(root.Playback.Speed, Is.EqualTo(1f));

            root.Controls.Follow();

            Assert.That(root.Controls.Readout.text, Does.StartWith("tick " + defence + " /"));

            loop.Watch(attacking: true);

            Assert.That(root.Playback.Tick, Is.EqualTo(offence), "And so is Offence.");
            Assert.That(root.Playback.Speed, Is.EqualTo(4f));

            loop.Press();
            loop.Press();
            loop.Press();

            Assert.That(root.Playback.Tick, Is.EqualTo(0), "A new wave resolved starts its replays from the top.");
            Assert.That(loop.Remembers(attacking: true), Is.False);
        }

        private MatchRoot Building(ComposedRound round)
        {
            MatchRoot root = Playfield();

            root.BeginBuilding(round, TheMatchOnScreen.Art());

            return root;
        }

        private static ComposedRound Opening(int gold = 100)
        {
            UnitTypeTable types = Types();
            Ruleset rules = StreamingContent.ReadRuleset();

            return new ComposedRound(
                wave: 1,
                WaveScript.Nothing,
                StreamingContent.ReadUpgrades(types),
                Purse.Holding(gold),
                NoCapstoneTokens,
                CostTable.From(rules, types),
                types,
                StreamingContent.ReadMap(),
                Board.Empty);
        }

        private static UnitTypeTable Types() => StreamingContent.ReadUnitTypes();

        private static void Send(MatchRoot root, int index, int typeId)
        {
            root.Wave.Open(index);

            foreach (UnitType creep in root.Composing.Sendable(index))
            {
                if (creep.Id == typeId)
                {
                    root.Wave.Choose(creep);

                    return;
                }
            }

            Assert.Fail("Box " + index + " does not offer type id " + typeId);
        }

        private static bool Offered(MatchRoot root, int typeId)
        {
            foreach (UnitType creep in root.Composing.Sendable(0))
            {
                if (creep.Id == typeId)
                {
                    return true;
                }
            }

            return false;
        }

        private static VisualElement ListOf(VisualElement row)
        {
            VisualElement element = row;

            while (element.name != "List")
            {
                element = element.parent;
            }

            return element;
        }

        private static bool Above(VisualElement card, string upper, string lower)
        {
            VisualElement first = card.Q(upper);
            VisualElement second = card.Q(lower);

            return first.parent == second.parent && first.parent.IndexOf(first) < second.parent.IndexOf(second);
        }

        private static string Figure(CreepCard card, string caption) =>
            card.Card.Q(caption).Q<Label>("Figure").text;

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

        private static Vector2 ScreenPointOf(MatchRoot root, int column, int row) =>
            root.CameraRig.Camera.WorldToScreenPoint(
                HexGeometry.ToWorld(column, row, root.Map.LevelAt(column, row)));

        private static string Wording(VisualElement element)
        {
            var words = new StringBuilder();

            foreach (Label label in element.Query<Label>().ToList())
            {
                words.Append(label.text).Append(' ');
            }

            return words.ToString();
        }
    }
}
