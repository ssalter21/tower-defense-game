using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sim;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public sealed class BuildStatsPlayTests : ViewTest
    {
        [UnityTest]
        public IEnumerator ASoloRoundEndsOnTheSheetWithItsTowersAndItsWave()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());
            (int column, int row) = BuildAndSend(root);

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Watching));
            Assert.That(loop.Header.Action.text, Is.EqualTo(RunLoop.ScoresLabel));

            loop.Press();
            yield return null;

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Scoring), "A solo round goes to the sheet before the next build.");
            Assert.That(loop.Sheet.IsShown, Is.True);

            TowerReviewSection towers = loop.Sheet.Towers;
            WaveReviewSection wave = loop.Sheet.Wave;
            RoundReview review = RoundReview.Of(loop.Run, 0);

            Assert.That(towers.Root.panel, Is.Not.Null);
            Assert.That(wave.Root.panel, Is.Not.Null, "The wave section is on the sheet beside the towers.");
            Assert.That(towers.Rows, Has.Count.EqualTo(1));
            Assert.That(towers.Faced.text, Is.EqualTo(ScoreSheet.Value(loop.Run.FieldSize)), "A solo round faced its field.");
            Assert.That(wave.Faced.text, Is.EqualTo(ScoreSheet.Value(review.Waves)));
            Assert.That(wave.Cost.text, Is.EqualTo(ScoreSheet.Value(review.LeakCost)));
            Assert.That(wave.Rows, Has.Count.EqualTo(review.Creeps.Count));
            Assert.That(review.Creeps.Count, Is.GreaterThan(0));

            IReadOnlyList<CreepTally> ranked = WaveReviewSection.Ranked(review);

            for (int index = 0; index < ranked.Count; index++)
            {
                VisualElement drawn = wave.Rows[index];

                Assert.That(drawn.Q<Label>(WaveReviewSection.NameName).text, Is.EqualTo(RosterNames.Of(ranked[index].Type)));
                Assert.That(drawn.Q<Label>(WaveReviewSection.SentName).text, Is.EqualTo(ScoreSheet.Value(ranked[index].Sent)));
                Assert.That(drawn.Q<Label>(WaveReviewSection.FurthestName).text, Is.EqualTo(WaveReviewSection.Share(ranked[index].FurthestThousandths)));
                Assert.That(drawn.Q<Label>(WaveReviewSection.AverageName).text, Is.EqualTo(WaveReviewSection.Share(ranked[index].AverageThousandths)));
                Assert.That(drawn.Q<Label>(WaveReviewSection.LeakedName).text, Is.EqualTo(ScoreSheet.Value(ranked[index].Leaked)));
                Assert.That(drawn.Q<Label>(WaveReviewSection.CostName).text, Is.EqualTo(ScoreSheet.Value(ranked[index].LeakCost)));
            }

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building));
            Assert.That(loop.Sheet.IsShown, Is.False, "And the sheet goes down for the build.");
            Assert.That(root.Composing.StandingOn(column, row), Is.Not.Null);
        }

        [Test]
        public void PointingAtATowerThatPlayedShowsWhatItDidLastWave()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());
            (int column, int row) = BuildAndSend(root);

            Assert.That(root.Pointer.Range.Show(column, row), Is.True);
            Assert.That(root.Pointer.Range.Tally, Is.Null, "Nothing to say before the tower has played a round.");
            Assert.That(root.Pointer.Range.Card.style.display.value, Is.EqualTo(DisplayStyle.None));

            loop.Press();
            loop.Press();
            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building));

            var first = System.Diagnostics.Stopwatch.StartNew();
            Assert.That(root.Pointer.Range.Show(column, row), Is.True);
            first.Stop();
            TestContext.WriteLine("The first point at a standing tower took " + first.Elapsed.TotalMilliseconds.ToString("0.00") + " ms.");

            Assert.That(root.Composing.LastRound, Is.SameAs(RoundReview.Of(loop.Run, 0)), "The review was worked out before the build phase opened, and once.");

            TowerTally tally = root.Pointer.Range.Tally;
            TowerTally expected = RoundReview.Of(loop.Run, 0).Towers.Single();
            VisualElement card = root.Pointer.Range.Card;

            Assert.That(tally, Is.Not.Null);
            Assert.That(tally.Damage, Is.EqualTo(expected.Damage));
            Assert.That(card.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(Figure(card, TowerReviewSection.DamageHeading), Is.EqualTo(ScoreSheet.Value(expected.Damage)));
            Assert.That(Figure(card, TowerReviewSection.KillsHeading), Is.EqualTo(ScoreSheet.Value(expected.Kills)));
            Assert.That(Figure(card, TowerReviewSection.SpentHeading), Is.EqualTo(RosterNames.Gold(expected.GoldSpent)));
            Assert.That(Figure(card, TowerReviewSection.PerGoldHeading), Is.EqualTo(TowerReviewSection.PerGold(expected)));

            root.Pointer.Range.Hide();

            Assert.That(card.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void TheTowerCardSaysWhatASecondAndAGoldBuy()
        {
            MatchRoot root = Playfield();
            root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());
            (int column, int row, int index) = Placeable(root);

            Assert.That(root.Pointer.Open(column, row), Is.True);
            root.Wheel.Hover(index);

            HexWheelWedge wedge = root.Wheel.Wedges[index];
            VisualElement card = root.Wheel.Readout;

            Assert.That(wedge.Gold, Is.EqualTo(root.Composing.PriceOf(wedge.Type)));
            Assert.That(Figure(card, BuildFigures.PerSecondLabel), Is.EqualTo(BuildFigures.PerSecondOf(wedge.Type)));
            Assert.That(Figure(card, BuildFigures.PerGoldLabel), Is.EqualTo(BuildFigures.PerGoldOf(wedge.Type, wedge.Gold)));
            Assert.That(BuildFigures.PerSecond(wedge.Type), Is.GreaterThan(0f));
            Assert.That(
                BuildFigures.PerSecond(wedge.Type),
                Is.EqualTo((wedge.Type.DamageMin + wedge.Type.DamageMax) * 0.5f * wedge.Type.Targets * Match.TicksPerSecond
                    / (wedge.Type.WindupTicks + wedge.Type.BackswingTicks + wedge.Type.CooldownTicks + 1)).Within(0.001f),
                "A period is the windup, the backswing, the cooldown and the tick a target is found on.");
            Assert.That(
                card.Query<VisualElement>().ToList().Where(element => element.name != null && element.name.StartsWith(BuildFigures.HitPrefix)),
                Is.Empty,
                "No creep has been chosen, so no hit is shown.");
        }

        [Test]
        public void ChoosingACreepPutsOneHitOnEveryTowerOfTheWheel()
        {
            MatchRoot root = Playfield();
            root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());
            ComposedRound round = root.Composing;

            root.Wave.Open(0);
            root.Wave.Choose(round.Sendable(0)[0]);
            root.Wave.Inspect(0);

            UnitType creep = round.CreepIn(0);

            Assert.That(round.Against, Is.SameAs(creep), "Pointing at a creep in the tray chooses it.");

            root.Wave.StopInspecting();
            (int column, int row, int index) = Placeable(root);

            Assert.That(root.Pointer.Open(column, row), Is.True);

            int hits = 0;

            foreach (HexWheelWedge wedge in root.Wheel.Wedges.Where(wedge => !wedge.Sells && !wedge.Undesigned))
            {
                if (!BuildFigures.CanHit(wedge.Type, creep))
                {
                    continue;
                }

                int low = DamageModel.OneShot(round.Rules, wedge.Type, creep, wedge.Type.DamageMin);
                int high = DamageModel.OneShot(round.Rules, wedge.Type, creep, wedge.Type.DamageMax);

                Assert.That(wedge.Hit, Does.StartWith(low.ToString()).And.EndWith(high.ToString()));
                Assert.That(
                    high,
                    Is.EqualTo(DamageModel.Dealt(round.Rules, wedge.Type.DamageMax, 0, wedge.Type.AttackType, creep.ArmourType, creep.Armour)),
                    "One shot is the simulation's own expression against the creep's armour.");
                hits++;
            }

            Assert.That(hits, Is.GreaterThan(0));
            Assert.That(root.Wheel.Document.rootVisualElement.Query<Label>(HexWheel.HitName).ToList(), Has.Count.EqualTo(hits));

            root.Wheel.Hover(index);

            Assert.That(
                Figure(root.Wheel.Readout, BuildFigures.HitPrefix + RosterNames.Of(creep)),
                Is.EqualTo(root.Wheel.Wedges[index].Hit));
        }

        [Test]
        public void ChoosingACreepWhileTheWheelIsOpenRedrawsItsHits()
        {
            MatchRoot root = Playfield();
            root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());
            ComposedRound round = root.Composing;

            root.Wave.Open(0);
            root.Wave.Choose(round.Sendable(0)[0]);
            (int column, int row, int index) = Placeable(root);

            Assert.That(root.Pointer.Open(column, row), Is.True);
            root.Wheel.Hover(index);

            Assert.That(root.Wheel.Document.rootVisualElement.Query<Label>(HexWheel.HitName).ToList(), Is.Empty);
            Assert.That(root.Pointer.FollowAgainst(), Is.False, "Nothing has been chosen yet.");

            root.Wave.Inspect(0);
            UnitType creep = round.CreepIn(0);

            Assert.That(root.Pointer.FollowAgainst(), Is.True, "The open wheel notices the choice.");
            Assert.That(root.Wheel.IsOpen, Is.True, "And stays open.");
            Assert.That(root.Wheel.Hovered, Is.EqualTo(index), "On the same wedge.");
            Assert.That(root.Wheel.Document.rootVisualElement.Query<Label>(HexWheel.HitName).ToList(), Is.Not.Empty);
            Assert.That(
                Figure(root.Wheel.Readout, BuildFigures.HitPrefix + RosterNames.Of(creep)),
                Is.EqualTo(root.Wheel.Wedges[index].Hit));
            Assert.That(root.Pointer.FollowAgainst(), Is.False, "Once.");
        }

        [Test]
        public void TheCreepCardSaysHealthPerGoldAndHowLongItTakesToCross()
        {
            MatchRoot root = Playfield();
            root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());
            ComposedRound round = root.Composing;

            root.Wave.Open(0);
            root.Wave.Choose(round.Sendable(0)[0]);
            root.Wave.Inspect(0);

            UnitType creep = round.CreepIn(0);
            VisualElement card = root.Wave.Card.Card;
            float seconds = Rates.CrossingTicks(round.Map, creep) / (float)Match.TicksPerSecond;

            Assert.That(seconds, Is.GreaterThan(0f));
            Assert.That(Figure(card, BuildFigures.HealthPerGoldLabel), Is.EqualTo(BuildFigures.HealthPerGoldOf(creep, round.PriceOf(creep))));
            Assert.That(Figure(card, BuildFigures.CrossingLabel), Is.EqualTo(BuildFigures.SecondsOf(seconds)));
        }

        private static string Figure(VisualElement card, string caption)
        {
            VisualElement row = card.Q(caption);

            Assert.That(row, Is.Not.Null, "No " + caption + " on the card.");

            return row.Q<Label>("Figure").text;
        }

        private static (int Column, int Row) BuildAndSend(MatchRoot root)
        {
            ComposedRound round = root.Composing;
            (int column, int row, int index) = Placeable(root);
            UnitType tower = HexWheelChoices.At(round, column, row)[index].Type;

            round.Do(BuildAction.Of(ActionKind.Place, tower.Id, column, row));
            root.Wave.Open(round.Slots.Count);
            root.Wave.Choose(round.Sendable(round.Slots.Count)[0]);

            return (column, row);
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
                        if (wedges[index].Takeable && !wedges[index].Sells && wedges[index].Type.DamageMax > 0)
                        {
                            return (column, row, index);
                        }
                    }
                }
            }

            Assert.Fail("Nothing on the board can be built.");

            return (0, 0, -1);
        }
    }
}
