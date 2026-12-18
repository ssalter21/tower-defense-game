using System.Linq;
using NUnit.Framework;
using Sim;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public sealed class PicksPlayTests : ViewTest
    {
        private const int ArcherId = 3;

        private const int PierceDamage = 1;

        private const int Forecast = 7;

        [Test]
        public void TheOfferOpensTheBuildPhaseOfWavesTwoFiveAndEightAndNoOther()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());

            for (int wave = 1; wave <= ModifierTable.OfferRounds.Last() + 1; wave++)
            {
                loop.Picks.Follow();
                bool offered = ModifierTable.IsOfferRound(wave);

                Assert.That(root.Composing.Wave, Is.EqualTo(wave));
                Assert.That(root.Composing.HasOffer, Is.EqualTo(offered), "Wave " + wave);
                Assert.That(loop.Picks.Offer.style.display.value, Is.EqualTo(offered ? DisplayStyle.Flex : DisplayStyle.None), "Wave " + wave);
                Assert.That(loop.Picks.Cards, Has.Count.EqualTo(offered ? ModifierTable.OfferSize : 0), "Wave " + wave);
                Assert.That(loop.Picks.Strip.style.display.value, Is.Not.EqualTo(DisplayStyle.None));
                Assert.That(loop.Picks.NextHint.text, Is.EqualTo(offered ? string.Empty : ModifierWords.NextOffer(wave)));

                foreach (BuildAction action in CoverThenUpgradeBot.Decide(loop.Run))
                {
                    root.Composing.Do(action);
                }

                NextRound(loop);
            }
        }

        [Test]
        public void PickingChangingAndTakingNoneComposeThePhaseThatIsCommitted()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(TheMatchOnScreen.Seed, Scratch(), TheMatchOnScreen.Art());
            NextRound(loop);

            ComposedRound round = root.Composing;
            Modifier[] offer = round.Offer.ToArray();

            Assert.That(round.Phase.Picks, Is.Empty, "Nothing is picked until somebody picks.");

            loop.Picks.Choose(offer[0].Id);
            loop.Picks.Follow();

            Assert.That(round.Phase.Picks, Is.EqualTo(new[] { offer[0].Id }));
            Assert.That(loop.Picks.Badges.Select(badge => badge.text), Is.EqualTo(new[] { ModifierWords.Name(offer[0]) }));

            loop.Picks.Choose(offer[1].Id);
            loop.Picks.Follow();

            Assert.That(round.Phase.Picks, Is.EqualTo(new[] { offer[1].Id }), "A second click changes the pick rather than adding one.");
            Assert.That(loop.Picks.Badges, Has.Count.EqualTo(1));

            loop.Picks.TakeNone();
            loop.Picks.Follow();

            Assert.That(round.Phase.Picks, Is.Empty);
            Assert.That(round.Declined, Is.True);
            Assert.That(loop.Picks.Badges, Is.Empty);
            Assert.That(loop.Picks.OfferTitle.text, Is.EqualTo(ModifierWords.TookNone));

            loop.Picks.Choose(offer[2].Id);
            loop.Press();

            Assert.That(loop.Run.Picks, Is.EqualTo(new[] { offer[2].Id }));

            loop.Press();
            loop.Press();
            loop.Picks.Follow();

            Assert.That(root.Composing.HasOffer, Is.False);
            Assert.That(loop.Picks.Badges.Select(badge => badge.text), Is.EqualTo(new[] { ModifierWords.Name(offer[2]) }), "A pick stays on show for the rest of the run.");
        }

        [Test]
        public void ATowerCardShowsTheFigureAPickChangedTintedBesideWhatItWas()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(SeedOffering(2, PierceDamage), Scratch(), TheMatchOnScreen.Art());
            NextRound(loop);

            ComposedRound round = root.Composing;
            (int column, int row) = Buildable(round, ArcherId);
            UnitType bare = round.TypeOf(ArcherId);

            VisualElement before = DamageRow(root, column, row);

            Assert.That(before.Q<Label>("Figure").text, Is.EqualTo(HexWheelReadout.DamageOf(bare)));
            Assert.That(before.Q<Label>("Was"), Is.Null);

            loop.Picks.Choose(PierceDamage);

            UnitType picked = round.TypeOf(ArcherId);
            VisualElement after = DamageRow(root, column, row);

            Assert.That(picked.DamageMax, Is.GreaterThan(bare.DamageMax));
            Assert.That(after.Q<Label>("Figure").text, Is.EqualTo(HexWheelReadout.DamageOf(picked)));
            Assert.That(after.Q<Label>("Figure").style.color.value, Is.EqualTo(ChromeTheme.Palette.Pick));
            Assert.That(after.Q<Label>("Was").text, Is.EqualTo(HexWheelReadout.WasPrefix + HexWheelReadout.DamageOf(bare) + HexWheelReadout.BeforeYourPick));
        }

        [Test]
        public void AForecastIsTheRoundThatIsThenPlayedAndIsSpentAfterOneUse()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(SeedOffering(2, Forecast), Scratch(), TheMatchOnScreen.Art());
            ComposedRound first = root.Composing;
            (int column, int row) = Buildable(first, ArcherId);
            first.Do(BuildAction.Of(ActionKind.Place, ArcherId, column, row));
            first.Send(0, first.Sendable(0)[0]);
            NextRound(loop);

            ComposedRound round = root.Composing;
            loop.Picks.Follow();

            Assert.That(loop.Picks.ForecastButton.style.display.value, Is.EqualTo(DisplayStyle.None), "No forecast is held before one is picked.");

            loop.Picks.Choose(Forecast);
            loop.Picks.Follow();

            Assert.That(loop.CanForecast, Is.True);
            Assert.That(loop.Picks.ForecastButton.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(loop.Picks.ForecastButton.text, Is.EqualTo(ForecastWords.Button));

            loop.Picks.AskForecast();

            Assert.That(loop.Picks.Confirm.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(loop.LastForecast, Is.Null, "Asking is not using: the confirm comes first.");

            loop.Picks.ConfirmForecast();
            loop.Picks.Follow();

            RoundForecast forecast = loop.LastForecast;

            Assert.That(forecast, Is.Not.Null);
            Assert.That(loop.Picks.ForecastPanel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(loop.Picks.ForecastBasis.text, Is.EqualTo(ForecastWords.AgainstTheField));
            Assert.That(loop.Picks.ForecastChanged.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(loop.Picks.ForecastRows, Has.Count.EqualTo(forecast.Pairings.Count));
            Assert.That(loop.Picks.ForecastHealth.text, Is.EqualTo(ForecastWords.HealthTotal(forecast.Outcome, forecast.Pairings.Count)));
            Assert.That(loop.Picks.ForecastDealt.text, Is.EqualTo(ForecastWords.DealtTotal(forecast.Outcome, forecast.Pairings.Count)));
            Assert.That(loop.CanForecast, Is.False);
            Assert.That(loop.Picks.ForecastButton.text, Is.EqualTo(ForecastWords.Used));
            Assert.That(loop.Picks.ForecastButton.enabledSelf, Is.False);

            loop.Picks.CloseForecast();
            loop.Picks.Follow();
            loop.Picks.Follow();

            Assert.That(loop.Picks.ForecastPanel.style.display.value, Is.EqualTo(DisplayStyle.None), "Close stays closed.");
            Assert.That(loop.Picks.ForecastButton.text, Is.EqualTo(ForecastWords.ShowAgain));

            loop.Picks.AskForecast();
            loop.Picks.Follow();

            Assert.That(loop.Picks.ForecastPanel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(loop.Picks.Confirm.style.display.value, Is.EqualTo(DisplayStyle.None), "Showing it again spends nothing.");
            Assert.That(loop.LastForecast, Is.SameAs(forecast));

            loop.Picks.Choose(round.Offer.First(row => row.Id != Forecast).Id);

            Assert.That(round.Picked, Is.EqualTo(Forecast), "The pick the forecast was bought with stays.");

            loop.Press();

            RoundReport played = loop.Rounds.Last();

            Assert.That(forecast.Outcome.LeakCostTaken, Is.EqualTo(played.Outcome.LeakCostTaken));
            Assert.That(forecast.Outcome.LeakCostDealt, Is.EqualTo(played.Outcome.LeakCostDealt));
            Assert.That(forecast.Outcome.BountyEarned, Is.EqualTo(played.Outcome.BountyEarned));

            loop.Press();
            loop.Press();
            loop.Picks.Follow();

            Assert.That(loop.ForecastsHeld, Is.EqualTo(1));
            Assert.That(loop.ForecastsSpent, Is.EqualTo(1));
            Assert.That(loop.CanForecast, Is.False);
            Assert.That(loop.Picks.ForecastButton.text, Is.EqualTo(ForecastWords.Used));
            Assert.That(loop.Picks.ForecastPanel.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void AForecastSaysSoWhenTheBoardHasChangedSinceAndDoesNotRedoItself()
        {
            MatchRoot root = Playfield();
            RunLoop loop = root.BeginRun(SeedOffering(2, Forecast), Scratch(), TheMatchOnScreen.Art());
            NextRound(loop);

            ComposedRound round = root.Composing;
            loop.Picks.Choose(Forecast);
            loop.Picks.ConfirmForecast();
            RoundForecast forecast = loop.LastForecast;
            (int column, int row) = Buildable(round, ArcherId);
            round.Do(BuildAction.Of(ActionKind.Place, ArcherId, column, row));
            loop.Picks.Follow();

            Assert.That(loop.ForecastIsStale, Is.True);
            Assert.That(loop.LastForecast, Is.SameAs(forecast));
            Assert.That(loop.Picks.ForecastChanged.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        private static VisualElement DamageRow(MatchRoot root, int column, int row)
        {
            root.Wheel.Close();

            Assert.That(root.Pointer.Open(column, row), Is.True);

            int index = Enumerable.Range(0, root.Wheel.Wedges.Count).First(i => root.Wheel.Wedges[i].Type?.Id == ArcherId);
            root.Wheel.Hover(index);

            return root.Wheel.Card.Card.Q<VisualElement>(HexWheelReadout.DamageLabel);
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

        private static (int Column, int Row) Buildable(ComposedRound round, int typeId)
        {
            for (int row = 0; row < round.Map.Height; row++)
            {
                for (int column = 0; column < round.Map.Width; column++)
                {
                    if (round.Allows(BuildAction.Of(ActionKind.Place, typeId, column, row)))
                    {
                        return (column, row);
                    }
                }
            }

            Assert.Fail("No cell on the shipped map takes unit " + typeId + ".");

            return (-1, -1);
        }
    }
}
