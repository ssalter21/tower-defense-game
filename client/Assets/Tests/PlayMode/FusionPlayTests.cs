using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sim;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public sealed class FusionPlayTests : ViewTest
    {
        private const int ArcherId = 3;

        private const int RangerId = 14;

        private const int ClericId = 23;

        private const int BishopId = 24;

        private const int VolleyId = 51;

        [Test]
        public void HoveringAFusionMarksThePartnerHexAndChoosingItMergesTheTwoTowersOnTheBoard()
        {
            ComposedRound round = Opening(100000, 1);
            MatchRoot root = Playfield();
            root.BeginBuilding(round, TheMatchOnScreen.Art());
            (int column, int row, int otherColumn, int otherRow) = RangerBesideBishop(round);
            root.Building.Follow();
            int both = round.RefundOn(column, row) + round.RefundOn(otherColumn, otherRow);

            Assert.That(root.Building.Towers, Has.Count.EqualTo(2));
            Assert.That(root.Pointer.Open(column, row), Is.True);

            int index = Enumerable.Range(0, root.Wheel.Wedges.Count).Single(i => root.Wheel.Wedges[i].Merges);

            root.Wheel.Hover(index);

            Assert.That(root.Wheel.MarksPartner, Is.True);
            Assert.That(
                (root.Wheel.Partner.PartnerColumn, root.Wheel.Partner.PartnerRow),
                Is.EqualTo((otherColumn, otherRow)));
            Assert.That(root.Wheel.Card.Showing.Id, Is.EqualTo(VolleyId));
            Assert.That(root.Wheel.Card.Fusion, Is.EqualTo(FusionWords.Joining(round.TypeOf(BishopId))));

            root.Wheel.Hover(Enumerable.Range(0, root.Wheel.Wedges.Count).First(i => root.Wheel.Wedges[i].Sells));

            Assert.That(root.Wheel.MarksPartner, Is.False, "Only a fusion marks a second hex.");

            Assert.That(root.Pointer.Choose(index), Is.True);
            Assert.That(round.Phase.Actions.Last().Kind, Is.EqualTo(ActionKind.Merge));
            Assert.That(round.StandingOn(column, row).Id, Is.EqualTo(VolleyId));
            Assert.That(round.StandingOn(otherColumn, otherRow), Is.Null);
            Assert.That(root.Building.Towers, Has.Count.EqualTo(1), "The freed hex keeps no body.");

            Assert.That(root.Pointer.Open(column, row), Is.True);

            HexWheelWedge sell = root.Wheel.Wedges.Single(wedge => wedge.Sells);

            Assert.That(sell.Refund, Is.EqualTo(both));
        }

        [Test]
        public void WithNoCapstoneHeldTheFusionIsGreyAndSaysWhy()
        {
            ComposedRound round = Opening(100000, 0);
            MatchRoot root = Playfield();
            root.BeginBuilding(round, TheMatchOnScreen.Art());
            (int column, int row, _, _) = RangerBesideBishop(round);
            root.Building.Follow();

            Assert.That(root.Pointer.Open(column, row), Is.True);

            int index = Enumerable.Range(0, root.Wheel.Wedges.Count).Single(i => root.Wheel.Wedges[i].Merges);

            root.Wheel.Hover(index);

            Assert.That(root.Wheel.Wedges[index].Takeable, Is.False);
            Assert.That(root.Wheel.Card.Fusion, Does.EndWith(FusionWords.NoCapstone));
            Assert.That(root.Pointer.Choose(index), Is.False);
            Assert.That(round.StandingOn(column, row).Id, Is.EqualTo(RangerId));
        }

        [Test]
        public void TheLastWaveCardOfATowerMergedThisRoundAddsUpBothHalves()
        {
            MatchRoot root = Playfield();
            Run run = Wealthy(root);
            ComposedRound building = ComposedRound.For(run);
            (int column, int row, int otherColumn, int otherRow) = RangerBesideBishop(building);

            run.Advance(building.Phase);

            while (run.CapstoneTokens < 1)
            {
                run.Advance(BuildPhase.Of());
            }

            RoundReview last = RoundReview.Of(run, run.Round - 1);
            TowerTally kept = last.Towers.Single(tower => tower.Column == column && tower.Row == row);
            TowerTally joined = last.Towers.Single(tower => tower.Column == otherColumn && tower.Row == otherRow);
            ComposedRound round = ComposedRound.For(run);

            Assert.That(round.LastRoundAt(column, row).Damage, Is.EqualTo(kept.Damage));

            round.Do(BuildAction.Merge(VolleyId, column, row, otherColumn, otherRow));

            TowerTally merged = round.LastRoundAt(column, row);

            Assert.That(merged.Damage, Is.EqualTo(kept.Damage + joined.Damage));
            Assert.That(merged.Kills, Is.EqualTo(kept.Kills + joined.Kills));
            Assert.That(merged.GoldSpent, Is.EqualTo(kept.GoldSpent + joined.GoldSpent));
            Assert.That(round.LastRoundAt(otherColumn, otherRow), Is.Null);
        }

        [Test]
        public void AMergedTowerIsOneRowOnTheDamageMeterAndOnTheSheetAndBothReadItsWork()
        {
            MatchRoot root = Playfield();
            RunLoop loop = RunLoop.Build(root, TheMatchOnScreen.Art(), () => Wealthy(root), Scratch());

            while (loop.Composing.CapstoneTokens < 1)
            {
                loop.Press();
                loop.Press();
                loop.Press();
            }

            ComposedRound round = loop.Composing;
            (int column, int row, int otherColumn, int otherRow) = RangerBesideBishop(round, byTheRoute: true);
            round.Do(BuildAction.Merge(VolleyId, column, row, otherColumn, otherRow));

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Watching));

            Sim.Match match = root.MatchView.Match;
            int volley = Enumerable.Range(0, match.Layout.Towers.Count).Single(i => match.Layout.Towers[i].Type.Id == VolleyId);

            Assert.That(match.Layout.Towers.Count, Is.EqualTo(1), "The two halves stand as one tower.");

            root.Playback.SeekToEnd();
            root.Meter.Follow();

            long dealt = root.MatchView.Match.DamageByTower[volley];
            TowerTally tally = RoundReview.Of(loop.Run, loop.Run.Round - 1).Towers.Single(tower => tower.Type.Id == VolleyId);

            Assert.That(dealt, Is.GreaterThan(0L));
            Assert.That(root.Meter.RowAt(0).Q<Label>(DamageMeter.NameName).text, Is.EqualTo(RosterNames.Of(round.TypeOf(VolleyId))));
            Assert.That(root.Meter.RowAt(0).Q<Label>(DamageMeter.FigureName).text, Is.EqualTo(ScoreSheet.Value(dealt)));
            Assert.That(root.Meter.RowAt(1).style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(tally.Damage, Is.EqualTo(dealt), "One opponent, so the sheet's figure is the meter's at the end.");

            loop.Press();

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Scoring));

            TowerReviewSection towers = loop.Sheet.Towers;

            Assert.That(towers.Rows, Has.Count.EqualTo(1));
            Assert.That(towers.Rows[0].Q<Label>(TowerReviewSection.NameName).text, Is.EqualTo(RosterNames.Of(round.TypeOf(VolleyId))));
            Assert.That(towers.Rows[0].Q<Label>(TowerReviewSection.DamageName).text, Is.EqualTo(ScoreSheet.Value(tally.Damage)));
            Assert.That(towers.Rows[0].Q<Label>(TowerReviewSection.KillsName).text, Is.EqualTo(ScoreSheet.Value(tally.Kills)));
            Assert.That(towers.Rows[0].Q<Label>(TowerReviewSection.SpentName).text, Is.EqualTo(RosterNames.Gold(tally.GoldSpent)));
        }

        private static Run Wealthy(MatchRoot root)
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            UpgradeLadder ladder = StreamingContent.ReadUpgrades(types);
            string text = Encoding.UTF8.GetString(StreamingContent.Read(StreamingContent.RulesetFileName));
            Ruleset rules = Ruleset.Parse(Regex.Replace(text, @"^purse(\s+)\d+", "purse${1}1000000", RegexOptions.Multiline));
            FieldPool pool = FieldPool.Canned(
                root.Map, rules, types, ladder, StreamingContent.ReadDefense(types), StreamingContent.ReadField(types));

            return new Run(root.Map, rules, types, ladder, pool, TheMatchOnScreen.Seed, fieldSize: 1, deathEndsTheRun: false);
        }

        private static (int Column, int Row, int OtherColumn, int OtherRow) RangerBesideBishop(ComposedRound round, bool byTheRoute = false)
        {
            (int column, int row) = Place(round, ArcherId, null, byTheRoute);
            (int otherColumn, int otherRow) = Place(round, ClericId, (column, row));

            round.Do(BuildAction.Of(ActionKind.Upgrade, RangerId, column, row));
            round.Do(BuildAction.Of(ActionKind.Upgrade, BishopId, otherColumn, otherRow));

            return (column, row, otherColumn, otherRow);
        }

        private static (int Column, int Row) Place(ComposedRound round, int typeId, (int Column, int Row)? beside, bool byTheRoute = false)
        {
            for (int row = 0; row < round.Map.Height; row++)
            {
                for (int column = 0; column < round.Map.Width; column++)
                {
                    if (beside.HasValue && !Board.AreAdjacent(beside.Value.Column, beside.Value.Row, column, row))
                    {
                        continue;
                    }

                    if (byTheRoute && !ByTheRoute(round.Map, column, row))
                    {
                        continue;
                    }

                    BuildAction place = BuildAction.Of(ActionKind.Place, typeId, column, row);

                    if (round.Allows(place))
                    {
                        round.Do(place);

                        return (column, row);
                    }
                }
            }

            Assert.Fail("No cell on the shipped map takes unit " + typeId + ".");

            return (-1, -1);
        }

        private static bool ByTheRoute(HexMap map, int column, int row)
        {
            for (int other = 0; other < map.Height; other++)
            {
                for (int across = 0; across < map.Width; across++)
                {
                    if (map.CellAt(across, other) == MapCell.Route && Board.AreAdjacent(column, row, across, other))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static ComposedRound Opening(int gold, int tokens)
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            Ruleset rules = StreamingContent.ReadRuleset();

            return new ComposedRound(
                wave: 1,
                WaveScript.Nothing,
                StreamingContent.ReadUpgrades(types),
                Purse.Holding(gold),
                tokens,
                CostTable.From(rules, types),
                types,
                StreamingContent.ReadMap(),
                Board.Empty);
        }
    }
}
