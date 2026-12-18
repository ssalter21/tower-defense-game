using System.Linq;
using NUnit.Framework;
using Sim;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public sealed class OrdersPlayTests : ViewTest
    {
        private const int Slow = 1;

        private const int Strip = 2;

        private const int Strike = 3;

        private const int Forecast = 7;

        private const int FiresAt = 150;

        [Test]
        public void PlacingRetimingMovingAndRemovingAnOrderComposeTheBuildPhase()
        {
            (MatchRoot root, RunLoop loop) = Building(TheMatchOnScreen.Seed);
            ComposedRound round = root.Composing;
            (int column, int row) = RoadHex(round, 6);
            (int otherColumn, int otherRow) = RoadHex(round, 9);

            Assert.That(loop.Orders.Chips.Count, Is.EqualTo(3));
            Assert.That(loop.Orders.CountCaption.text, Does.Contain(ChromeTheme.Caps(OrderWords.Count(0))));

            loop.Orders.Choose(Slow);

            Assert.That(round.Aiming?.Id, Is.EqualTo(Slow));

            root.Pointer.Orders.ShowAim(column, row);

            Assert.That(root.Pointer.Orders.AimMarks.Covered, Is.Not.Empty, "The radius is drawn on the ground under the aim.");
            Assert.That(root.Pointer.PlaceOrder(column, row), Is.True);
            Assert.That(round.Aiming, Is.Null);
            Assert.That(round.Phase.Orders.Count, Is.EqualTo(1));
            Assert.That(round.Phase.Orders[0], Is.EqualTo(TimedOrder.Of(Slow, column, row, round.DefaultTickAt(column, row))));

            loop.Orders.SetTime(600);

            Assert.That(round.Phase.Orders[0].Tick, Is.EqualTo(600));

            loop.Orders.Nudge(OrderWords.SecondTicks);

            Assert.That(round.Phase.Orders[0].Tick, Is.EqualTo(630));

            loop.Orders.Move();

            Assert.That(round.Aiming?.Id, Is.EqualTo(Slow));
            Assert.That(root.Pointer.PlaceOrder(otherColumn, otherRow), Is.True);
            Assert.That(round.Phase.Orders, Is.EqualTo(new[] { TimedOrder.Of(Slow, otherColumn, otherRow, 630) }));

            root.Pointer.Orders.Follow();

            Assert.That(root.Pointer.Orders.Pins.Count, Is.EqualTo(1));
            Assert.That(root.Pointer.Orders.Pins[0].text, Is.EqualTo(OrderWords.Name(round.OrderTypes.ById(Slow)) + " " + OrderWords.Clock(630)));

            loop.Orders.Remove();

            Assert.That(round.Phase.Orders, Is.Empty);
        }

        [Test]
        public void TwoOrdersARoundAreShownAndAThirdIsRefused()
        {
            (MatchRoot root, RunLoop loop) = Building(TheMatchOnScreen.Seed);
            ComposedRound round = root.Composing;
            (int column, int row) = RoadHex(round, 6);

            loop.Orders.Choose(Strike);
            root.Pointer.PlaceOrder(column, row);
            loop.Orders.Choose(Strip);
            root.Pointer.PlaceOrder(column, row);
            loop.Orders.Follow();

            Assert.That(round.Phase.Orders.Count, Is.EqualTo(OrderTable.MostARound));
            Assert.That(round.CanOrderMore, Is.False);
            Assert.That(loop.Orders.Hint.text, Is.EqualTo(OrderWords.Full));
            Assert.That(loop.Orders.Chips.All(chip => !chip.enabledSelf), Is.True);

            int refusals = round.Refusals;
            loop.Orders.Choose(Slow);

            Assert.That(round.Aiming, Is.Null);
            Assert.That(round.Refusals, Is.EqualTo(refusals + 1));
            Assert.That(round.Allows(TimedOrder.Of(Slow, column, row, 900)), Is.False, "The simulation refuses a third as well.");
        }

        [Test]
        public void TheWalkingTimesShowTheChosenCreepUntilTheFullTableIsAskedFor()
        {
            (MatchRoot root, RunLoop loop) = Building(TheMatchOnScreen.Seed);
            ComposedRound round = root.Composing;
            (int column, int row) = RoadHex(round, 8);

            loop.Orders.Choose(Strike);
            root.Pointer.PlaceOrder(column, row);
            round.Point(column, row);
            loop.Orders.Follow();

            var shown = loop.Orders.KindChips.Where(chip => chip.style.display.value == DisplayStyle.Flex).ToList();

            Assert.That(loop.Orders.WalkingOpen, Is.False);
            Assert.That(shown, Has.Count.EqualTo(1));
            Assert.That(shown[0].text, Does.EndWith(RosterNames.Of(round.Timing)));
            Assert.That(loop.Orders.WalkingToggle.text, Is.EqualTo(OrderWords.AllCreeps(round.Roster.Count)));
            Assert.That(loop.Orders.WalkingToggle.style.display.value, Is.EqualTo(DisplayStyle.Flex));

            loop.Orders.ToggleWalking();

            Assert.That(loop.Orders.KindChips.Count(chip => chip.style.display.value == DisplayStyle.Flex), Is.EqualTo(round.Roster.Count));
            Assert.That(loop.Orders.WalkingToggle.text, Is.EqualTo(OrderWords.OnlyChosen));
            Assert.That(loop.Orders.KindChips.Select(chip => chip.style.overflow.value), Is.All.Not.EqualTo(Overflow.Hidden));
            Assert.That(loop.Orders.KindChips.Select(chip => chip.style.textOverflow.value), Is.All.Not.EqualTo(TextOverflow.Ellipsis));

            loop.Orders.ToggleWalking();

            Assert.That(loop.Orders.KindChips.Count(chip => chip.style.display.value == DisplayStyle.Flex), Is.EqualTo(1));
        }

        [Test]
        public void TheTimingHelpIsArrivalsOwnArithmetic()
        {
            (MatchRoot root, RunLoop loop) = Building(TheMatchOnScreen.Seed);
            ComposedRound round = root.Composing;
            (int column, int row) = RoadHex(round, 8);

            round.Send(0, round.Sendable(0)[0]);
            round.Send(1, round.Sendable(1)[0]);
            loop.Orders.Choose(Strike);
            root.Pointer.PlaceOrder(column, row);
            round.Point(column, row);
            loop.Orders.Follow();

            UnitType timing = round.Timing;
            int expected = Arrival.TickReaching(round.Map, loop.Run.TypesInForce.ById(timing.Id), 0, column, row);

            Assert.That(loop.Orders.ArrivalTick, Is.EqualTo(expected));
            Assert.That(loop.Orders.ArrivalLabel.text, Is.EqualTo(RosterNames.Of(timing) + OrderWords.Arrives + OrderWords.Clock(expected)));
            Assert.That(loop.Orders.WalkingRows.Count, Is.EqualTo(round.Roster.Count));

            for (int index = 0; index < round.Roster.Count; index++)
            {
                UnitType creep = round.Roster[index];
                int walking = Arrival.TickReaching(round.Map, loop.Run.TypesInForce.ById(creep.Id), 0, column, row);

                Assert.That(loop.Orders.WalkingRows[index], Is.EqualTo(OrderWords.Clock(walking) + " " + RosterNames.Of(creep)));
            }

            var slots = Arrival.OfSlots(round.Map, round.Phase, loop.Run.TypesInForce, column, row);

            Assert.That(slots.Count, Is.EqualTo(2));
            Assert.That(loop.Orders.YourWave.text, Does.Contain(OrderWords.Clock(slots[0].First)));
            Assert.That(loop.Orders.YourWave.text, Does.Contain(OrderWords.Clock(slots[1].Last)));

            loop.Orders.SetTime(0);
            loop.Orders.FireOnArrival();

            Assert.That(round.Phase.Orders[0].Tick, Is.EqualTo(expected));
        }

        [Test]
        public void AHoldMovesItsSlotsReleaseAndSurvivesACountChange()
        {
            (MatchRoot root, RunLoop loop) = Building(TheMatchOnScreen.Seed);
            ComposedRound round = root.Composing;

            round.Send(0, round.Sendable(0)[0]);
            round.Send(1, round.Sendable(1)[0]);
            root.Wave.HoldLonger(0);
            root.Wave.HoldLonger(0);

            Assert.That(round.Phase.Slots[0].Delay, Is.EqualTo(2 * OrderWords.HoldStepTicks));
            Assert.That(round.FirstReleaseOf(0), Is.EqualTo(round.Phase.FirstReleaseOf(0)));
            Assert.That(round.FirstReleaseOf(0), Is.EqualTo(2 * OrderWords.HoldStepTicks));
            Assert.That(round.ReleasePosition(0), Is.EqualTo(1));
            Assert.That(round.ReleasePosition(1), Is.EqualTo(0));

            Label[] starts = root.Wave.Document.rootVisualElement.Query<Label>("Starts").ToList().ToArray();

            Assert.That(starts[0].text, Is.EqualTo(OrderWords.Clock(2 * OrderWords.HoldStepTicks)));

            Label[] holds = root.Wave.Document.rootVisualElement.Query<Label>("HoldTime").ToList().ToArray();

            Assert.That(holds[0].text, Is.EqualTo(OrderWords.HoldOf(2 * OrderWords.HoldStepTicks)));
            Assert.That(holds[1].text, Is.EqualTo(OrderWords.NoHold));

            if (round.CanSendMore(0))
            {
                root.Wave.Increase(0);

                Assert.That(round.Phase.Slots[0].Delay, Is.EqualTo(2 * OrderWords.HoldStepTicks), "A count change keeps the hold.");
            }

            root.Wave.HoldShorter(0);
            root.Wave.HoldShorter(0);
            root.Wave.HoldShorter(0);

            Assert.That(round.Phase.Slots[0].Delay, Is.EqualTo(0));
        }

        [Test]
        public void AnOrderCountsDownAndFiresOnItsTickAndAgainAfterASeek()
        {
            (MatchRoot root, RunLoop loop) = Building(TheMatchOnScreen.Seed);
            ComposedRound round = root.Composing;
            (int column, int row) = RoadHex(round, 6);

            round.Order(TimedOrder.Of(Strike, column, row, FiresAt));
            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Watching));

            MatchView view = root.MatchView;
            OrderMarks marks = view.OrderMarks;

            Assert.That(marks.Count, Is.EqualTo(1));
            Assert.That(root.Playback.Plan.OrderTicks, Is.EqualTo(new[] { FiresAt }));
            Assert.That(root.Playback.Plan.SpeedAt(FiresAt), Is.LessThanOrEqualTo(WatchPlan.FightSpeed));
            Assert.That(root.Playback.Plan.SpeedAt(FiresAt - OrderMarks.CountdownTicks + 5), Is.LessThanOrEqualTo(WatchPlan.FightSpeed));
            Assert.That(root.Controls.OrderMarks.Count, Is.EqualTo(1));

            SeekAndDraw(root, FiresAt - OrderMarks.CountdownTicks - 5);

            Assert.That(marks.CountingDown(0), Is.False);
            Assert.That(marks.Firing(0), Is.False);

            SeekAndDraw(root, FiresAt - 30);

            Assert.That(marks.CountingDown(0), Is.True);
            Assert.That(marks.Firing(0), Is.False);
            Assert.That(marks.DrawnOverTerrain(0), Is.True, "The countdown is drawn over hills rather than behind them.");

            SeekAndDraw(root, FiresAt + 1);

            Assert.That(marks.CountingDown(0), Is.False);
            Assert.That(marks.Firing(0), Is.True);

            SeekAndDraw(root, FiresAt + OrderMarks.StrikeTicks + 5);

            Assert.That(marks.Firing(0), Is.False);

            SeekAndDraw(root, FiresAt + 1);

            Assert.That(marks.Firing(0), Is.True, "A seek back draws it again from the tick, not from a heard event.");

            SeekAndDraw(root, FiresAt - 5);
            int heard = view.Decorations.OrdersHeard;

            for (int step = 0; step < 10; step++)
            {
                view.StepOneTick();
            }

            Assert.That(view.Decorations.OrdersHeard, Is.EqualTo(heard + 1));
        }

        [Test]
        public void TheSheetListsYourOrdersSummedOverTheDefenses()
        {
            (MatchRoot root, RunLoop loop) = Building(TheMatchOnScreen.Seed);
            ComposedRound round = root.Composing;
            (int column, int row) = RoadHex(round, 6);

            round.Order(TimedOrder.Of(Strike, column, row, FiresAt));
            round.Order(TimedOrder.Of(Slow, column, row, 2 * FiresAt));
            loop.Press();
            loop.Press();
            loop.Sheet.Follow();

            RoundReview review = RoundReview.Of(loop.Run, 0);

            Assert.That(review.Orders.Count, Is.EqualTo(2));
            Assert.That(loop.Sheet.Orders.Rows.Count, Is.EqualTo(2));

            for (int index = 0; index < review.Orders.Count; index++)
            {
                VisualElement drawn = loop.Sheet.Orders.Rows[index];

                Assert.That(drawn.Q<Label>(OrderReviewSection.NameName).text, Is.EqualTo(OrderWords.Name(review.Orders[index].Type)));
                Assert.That(drawn.Q<Label>(OrderReviewSection.CaughtName).text, Is.EqualTo(ScoreSheet.Value(review.Orders[index].Effects)));
                Assert.That(drawn.Q<Label>(OrderReviewSection.DamageName).text, Is.EqualTo(ScoreSheet.Value(review.Orders[index].Damage)));
                Assert.That(drawn.Q<Label>(OrderReviewSection.KillsName).text, Is.EqualTo(ScoreSheet.Value(review.Orders[index].Kills)));
            }
        }

        [Test]
        public void TheForecastPlaysTheOrdersGivenAndEqualsTheRoundThen()
        {
            (MatchRoot root, RunLoop loop) = Building(SeedOffering(2, Forecast));
            NextRound(loop);

            ComposedRound round = root.Composing;
            (int column, int row) = RoadHex(round, 6);
            loop.Picks.Choose(Forecast);
            round.Order(TimedOrder.Of(Strike, column, row, round.DefaultTickAt(column, row)));
            round.Order(TimedOrder.Of(Slow, column, row, FiresAt));
            loop.Picks.ConfirmForecast();

            RoundForecast forecast = loop.LastForecast;

            Assert.That(forecast, Is.Not.Null);

            loop.Press();

            RoundReport played = loop.Rounds.Last();

            Assert.That(RoundReview.Of(loop.Run, loop.Run.Round - 1).Orders.Count, Is.EqualTo(2));
            Assert.That(forecast.Outcome.LeakCostTaken, Is.EqualTo(played.Outcome.LeakCostTaken));
            Assert.That(forecast.Outcome.LeakCostDealt, Is.EqualTo(played.Outcome.LeakCostDealt));
            Assert.That(forecast.Outcome.BountyEarned, Is.EqualTo(played.Outcome.BountyEarned));
        }

        private (MatchRoot Root, RunLoop Loop) Building(ulong seed)
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(seed, Scratch(), TheMatchOnScreen.Art());
            loop.Orders.Follow();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building));

            return (root, loop);
        }

        private static void SeekAndDraw(MatchRoot root, int tick)
        {
            root.Playback.SeekTo(tick);
            root.MatchView.Draw(0f);
        }

        private static (int Column, int Row) RoadHex(ComposedRound round, int index)
        {
            Hex.ToOddRowOffset(round.Map.Route[index], out int column, out int row);

            return (column, row);
        }

        private static void NextRound(RunLoop loop)
        {
            loop.Press();
            loop.Press();
            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Building));
        }

        private static ulong SeedOffering(int round, int modifierId)
        {
            ModifierTable table = StreamingContent.ReadRunTypes().Modifiers;

            for (ulong seed = TheMatchOnScreen.Seed; ; seed++)
            {
                if (table.OfferAt(seed, round).Contains(modifierId))
                {
                    return seed;
                }
            }
        }
    }
}
