using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sim;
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

        private static (int Column, int Row, int OtherColumn, int OtherRow) RangerBesideBishop(ComposedRound round)
        {
            (int column, int row) = Place(round, ArcherId, null);
            (int otherColumn, int otherRow) = Place(round, ClericId, (column, row));

            round.Do(BuildAction.Of(ActionKind.Upgrade, RangerId, column, row));
            round.Do(BuildAction.Of(ActionKind.Upgrade, BishopId, otherColumn, otherRow));

            return (column, row, otherColumn, otherRow);
        }

        private static (int Column, int Row) Place(ComposedRound round, int typeId, (int Column, int Row)? beside)
        {
            for (int row = 0; row < round.Map.Height; row++)
            {
                for (int column = 0; column < round.Map.Width; column++)
                {
                    if (beside.HasValue && !Board.AreAdjacent(beside.Value.Column, beside.Value.Row, column, row))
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
