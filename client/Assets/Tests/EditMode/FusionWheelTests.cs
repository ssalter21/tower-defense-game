using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sim;
using View;

namespace Tests.EditMode
{
    public class FusionWheelTests
    {
        private const int ArcherId = 3;

        private const int RangerId = 14;

        private const int ClericId = 23;

        private const int BishopId = 24;

        private const int VolleyId = 51;

        private static readonly int[] FusionIds = { 50, 51, 52 };

        [Test]
        public void NoFusionIsEverOfferedToPlace()
        {
            ComposedRound round = Composed(100000, 0);

            Assert.That(round.Palette.Select(type => type.Id).Intersect(FusionIds), Is.Empty);
            Assert.That(HexWheelChoices.EveryRoot(round).Select(wedge => wedge.Type.Id).Intersect(FusionIds), Is.Empty);
            Assert.That(HexWheelChoices.AffordableRoots(round).Select(wedge => wedge.Type.Id).Intersect(FusionIds), Is.Empty);
        }

        [Test]
        public void AWedgeClimbingToAMiddleRungThatFusesSaysWhatItFusesWith()
        {
            ComposedRound round = Composed(100000, 0);
            (int column, int row) = Place(round, ArcherId, null);

            HexWheelWedge ranger = HexWheelChoices.Upgrades(round, round.Ladder, column, row)
                .Single(wedge => wedge.Type != null && wedge.Type.Id == RangerId);

            Assert.That(ranger.Fuses, Does.Contain("Bishop").And.Contain("Volley"));
            Assert.That(ranger.Merges, Is.False);
        }

        [Test]
        public void AFusionLineNamesThePartnerAndTheResultWithTheirArticles()
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            UpgradeLadder ladder = StreamingContent.ReadUpgrades(types);

            Assert.That(
                FusionWords.Of(ladder, types.ById, types.ById(15)),
                Is.EqualTo("Beside an Elder, fuses into a Snare for a capstone."));
            Assert.That(FusionWords.Of(ladder, types.ById, types.ById(ArcherId)), Is.Empty);
        }

        [Test]
        public void TwoTouchingMiddleRungsOfferTheirFusionWithTheCapstoneMarkAndThePartnerCell()
        {
            ComposedRound round = Composed(100000, 0);
            (int column, int row, int otherColumn, int otherRow) = RangerBesideBishop(round);

            HexWheelWedge merge = HexWheelChoices.Upgrades(round, round.Ladder, column, row)
                .Single(wedge => wedge.Merges);

            Assert.That(merge.Type.Id, Is.EqualTo(VolleyId));
            Assert.That(merge.Capstone, Is.True);
            Assert.That(merge.Price, Is.EqualTo(RosterNames.CapstoneToken()));
            Assert.That(merge.Joins.Id, Is.EqualTo(BishopId));
            Assert.That((merge.PartnerColumn, merge.PartnerRow), Is.EqualTo((otherColumn, otherRow)));
            Assert.That(merge.Refused, Is.True, "No capstone is held.");
            Assert.That(merge.Takeable, Is.False);
            Assert.That(merge.Gold, Is.EqualTo(round.RefundOn(column, row) + round.RefundOn(otherColumn, otherRow)));

            HexWheelWedge fromTheOtherSide = HexWheelChoices.Upgrades(round, round.Ladder, otherColumn, otherRow)
                .Single(wedge => wedge.Merges);

            Assert.That((fromTheOtherSide.PartnerColumn, fromTheOtherSide.PartnerRow), Is.EqualTo((column, row)));
        }

        [Test]
        public void AMergeTakenFromTheWheelFreesThePartnerAndSellsForBothTowers()
        {
            ComposedRound round = Composed(100000, 1);
            (int column, int row, int otherColumn, int otherRow) = RangerBesideBishop(round);
            int both = round.RefundOn(column, row) + round.RefundOn(otherColumn, otherRow);

            HexWheelWedge merge = HexWheelChoices.Upgrades(round, round.Ladder, column, row)
                .Single(wedge => wedge.Merges);

            Assert.That(merge.Takeable, Is.True);

            round.Do(BuildAction.Merge(merge.Type.Id, column, row, merge.PartnerColumn, merge.PartnerRow));

            Assert.That(round.StandingOn(column, row).Id, Is.EqualTo(VolleyId));
            Assert.That(round.StandingOn(otherColumn, otherRow), Is.Null);
            Assert.That(round.CapstoneTokens, Is.EqualTo(0));

            IReadOnlyList<HexWheelWedge> wheel = HexWheelChoices.Upgrades(round, round.Ladder, column, row);
            HexWheelWedge sell = wheel.Single(wedge => wedge.Sells);

            Assert.That(sell.Refund, Is.EqualTo(both));
            Assert.That(sell.Price, Is.EqualTo(SellWords.Refund(both)));
            Assert.That(wheel.Where(wedge => !wedge.Sells), Is.Empty, "A fusion climbs no further.");
        }

        [Test]
        public void ATargetCentredBubbleWithAReachSaysItLandsAroundTheTarget()
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();

            Assert.That(EffectWords.Of(types.ById(50)), Has.Some.EqualTo("Slows enemies around its target"));
            Assert.That(
                EffectWords.Of(types.ById(52)),
                Has.Some.EqualTo("Enhances the attack speed of allied towers around its target"));
            Assert.That(EffectWords.Of(types.ById(51)), Has.Some.EqualTo("Strikes 3 enemies at once"));
            Assert.That(EffectWords.Of(types.ById(51)), Has.Some.EqualTo("Weakens the armour of enemies it hits"));
        }

        private static (int Column, int Row, int OtherColumn, int OtherRow) RangerBesideBishop(ComposedRound round)
        {
            (int column, int row) = Place(round, ArcherId, null);
            (int otherColumn, int otherRow) = Place(round, ClericId, (column, row));

            round.Do(BuildAction.Of(ActionKind.Upgrade, RangerId, column, row));
            round.Do(BuildAction.Of(ActionKind.Upgrade, BishopId, otherColumn, otherRow));

            Assert.That(round.StandingOn(column, row).Id, Is.EqualTo(RangerId));
            Assert.That(round.StandingOn(otherColumn, otherRow).Id, Is.EqualTo(BishopId));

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

        private static ComposedRound Composed(int gold, int tokens)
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
