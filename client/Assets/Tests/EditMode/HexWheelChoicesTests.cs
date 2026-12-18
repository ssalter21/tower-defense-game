using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sim;
using View;

namespace Tests.EditMode
{
    public class HexWheelChoicesTests
    {
        private const int ArcherId = 3;

        private const int RangerId = 14;

        private const int OverwatchId = 31;

        private const int RootCount = 9;

        private const int ShortPurse = 35;

        [Test]
        public void AnEmptyHexOffersEveryRootByItsRosterName()
        {
            ComposedRound round = Opening(ShortPurse);

            IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.EveryRoot(round);

            Assert.That(wedges.Select(wedge => wedge.Word), Is.EqualTo(round.Palette.Select(RosterNames.Of)));
            Assert.That(wedges, Has.Count.EqualTo(RootCount));
            Assert.That(wedges.Where(wedge => wedge.Refused).Select(wedge => wedge.Type),
                Is.EqualTo(round.Palette.Where(root => !round.CanAfford(root))));
        }

        [Test]
        public void AffordableRootsLeaveOutWhatThePurseCannotCover()
        {
            ComposedRound round = Opening(ShortPurse);

            IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.AffordableRoots(round);

            Assert.That(wedges.Count, Is.GreaterThan(0).And.LessThan(RootCount));
            Assert.That(wedges.Select(wedge => wedge.Type), Is.EqualTo(round.Palette.Where(round.CanAfford)));
            Assert.That(wedges.Any(wedge => wedge.Refused), Is.False);
        }

        [Test]
        public void EachRootCarriesTheLadderAboveItOutward()
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            ComposedRound round = Opening(ShortPurse, types);

            HexWheelWedge archer = HexWheelChoices
                .RootsWithLadders(round, StreamingContent.ReadUpgrades(types), types)
                .Single(wedge => wedge.Type.Id == ArcherId);

            Assert.That(archer.Outward.Select(rung => rung.Type.Id), Is.EqualTo(new[] { RangerId, OverwatchId }));
            Assert.That(archer.Outward.Last().Price, Is.EqualTo(RosterNames.CapstoneToken()));
        }

        [Test]
        public void AnArcherOnItsFirstRungOffersTheRangerAndAnUndesignedCapstonePlace()
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            UpgradeLadder ladder = StreamingContent.ReadUpgrades(types);
            ComposedRound round = Opening(100, types);
            PlaceAnArcher(round, out int column, out int row);

            IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.Upgrades(round, ladder, column, row);

            Assert.That(wedges, Has.Count.EqualTo(3));
            Assert.That(wedges[0].Type.Id, Is.EqualTo(RangerId));
            Assert.That(wedges[1].Undesigned, Is.True);
            Assert.That(wedges[1].Word, Is.Empty);
            Assert.That(wedges[1].Price, Is.Empty);
            Assert.That(wedges[2].Sells, Is.True, "The standing Archer can be sold for what it cost.");
            Assert.That(wedges[2].Refund, Is.EqualTo(round.PriceOf(wedges[2].Type)));
        }

        [Test]
        public void ATowerWedgeCarriesTheGoldItWouldStandOnAndAHitOnlyOnceACreepIsChosen()
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            UpgradeLadder ladder = StreamingContent.ReadUpgrades(types);
            ComposedRound round = Opening(100, types);
            UnitType minion = types.ById(1);

            HexWheelWedge archer = HexWheelChoices.EveryRoot(round).Single(wedge => wedge.Type.Id == ArcherId);

            Assert.That(archer.Gold, Is.EqualTo(round.PriceOf(archer.Type)));
            Assert.That(archer.Hit, Is.Empty, "No creep chosen, no hit.");

            round.Against = minion;
            archer = HexWheelChoices.EveryRoot(round).Single(wedge => wedge.Type.Id == ArcherId);

            Assert.That(archer.Against, Is.SameAs(minion));
            Assert.That(archer.Hit, Is.EqualTo(BuildFigures.HitOf(round.Rules, archer.Type, minion)));
            Assert.That(
                archer.Hit,
                Does.EndWith(DamageModel.OneShot(round.Rules, archer.Type, minion, archer.Type.DamageMax).ToString()));

            PlaceAnArcher(round, out int column, out int row);
            HexWheelWedge ranger = HexWheelChoices.Upgrades(round, ladder, column, row).First();

            Assert.That(ranger.Type.Id, Is.EqualTo(RangerId));
            Assert.That(ranger.Gold, Is.EqualTo(round.PriceOf(archer.Type) + round.PriceOf(ranger.Type)), "Everything the tower would have cost.");
            Assert.That(
                BuildFigures.PerSecond(archer.Type) * Rates.AttackPeriodTicks(archer.Type),
                Is.EqualTo((archer.Type.DamageMin + archer.Type.DamageMax) * 0.5f * Match.TicksPerSecond).Within(0.01f));
        }

        [Test]
        public void TheEntranceWheelOffersOnlyCreepsThePurseCanSend()
        {
            ComposedRound round = Opening(ShortPurse);

            IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.Creeps(round);

            Assert.That(wedges, Is.Not.Empty);
            Assert.That(wedges.All(wedge => wedge.Type.Role == UnitRole.Moving && round.PriceOf(wedge.Type) <= round.Gold), Is.True);
        }

        [Test]
        public void NineRootsWithTheirLaddersReachFurtherThanNineRootsAlone()
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            ComposedRound round = Opening(ShortPurse, types);

            float alone = HexWheel.OuterRadiusOf(HexWheelChoices.EveryRoot(round));
            float laddered = HexWheel.OuterRadiusOf(
                HexWheelChoices.RootsWithLadders(round, StreamingContent.ReadUpgrades(types), types));

            Assert.That(2f * UnityEngine.Mathf.PI * HexWheel.RootLabelRadius(RootCount) / RootCount,
                Is.GreaterThanOrEqualTo(HexWheel.LabelWidth - 0.01f));
            Assert.That(laddered, Is.EqualTo(alone + (2f * HexWheel.LadderRingDepth)));
        }

        [Test]
        public void ARootThePurseCannotCoverKeepsItsWedgeRedAndRefusesIt()
        {
            ComposedRound round = Opening(ShortPurse);
            PlaceAnArcher(Opening(1000), out int column, out int row);

            IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.At(round, column, row);

            Assert.That(wedges, Has.Count.EqualTo(RootCount));
            Assert.That(wedges.Where(wedge => wedge.Refused), Is.Not.Empty);
            Assert.That(wedges.Where(wedge => wedge.Refused).All(wedge => !wedge.Takeable), Is.True);
            Assert.That(wedges.Where(wedge => wedge.Takeable).All(wedge => round.CanAfford(wedge.Type)), Is.True);
            Assert.That(
                wedges.Where(wedge => wedge.Takeable).All(wedge =>
                    round.Allows(BuildAction.Of(ActionKind.Place, wedge.Type.Id, column, row))),
                Is.True);
        }

        [Test]
        public void ARungOffersEveryEdgeAboveItAndACapstoneWithNoTokenRefuses()
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            UpgradeLadder ladder = UpgradeLadder.Parse(
                "layout 2\nupgrade 3 14\nupgrade 3 26\ncapstone 14 31\n", types);
            ComposedRound round = Opening(1000, types, ladder);
            PlaceAnArcher(round, out int column, out int row);

            IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.At(round, column, row);

            IEnumerable<HexWheelWedge> rungs = wedges.Where(wedge => !wedge.Undesigned && !wedge.Sells).ToList();

            Assert.That(rungs.Select(wedge => wedge.Type.Id), Is.EqualTo(new[] { RangerId, 26 }));
            Assert.That(rungs.All(wedge => wedge.Takeable), Is.True);
            Assert.That(wedges.Count(wedge => wedge.Undesigned), Is.EqualTo(1), "The capstone above the Ranger keeps its place.");

            round.Do(BuildAction.Of(ActionKind.Upgrade, RangerId, column, row));
            IReadOnlyList<HexWheelWedge> capstone = HexWheelChoices.At(round, column, row);

            Assert.That(capstone, Has.Count.EqualTo(2));
            Assert.That(capstone[1].Sells, Is.True);
            Assert.That(capstone[0].Type.Id, Is.EqualTo(OverwatchId));
            Assert.That(capstone[0].Price, Is.EqualTo(RosterNames.CapstoneToken()));
            Assert.That(capstone[0].Refused, Is.True, "No token is banked on the opening round.");
            Assert.That(capstone[0].Takeable, Is.False);
        }

        private static ComposedRound Opening(int gold, UnitTypeTable types = null, UpgradeLadder ladder = null)
        {
            types ??= StreamingContent.ReadUnitTypes();
            Ruleset rules = StreamingContent.ReadRuleset();

            return new ComposedRound(
                wave: 1,
                WaveScript.Nothing,
                ladder ?? StreamingContent.ReadUpgrades(types),
                Purse.Holding(gold),
                0,
                CostTable.From(rules, types),
                types,
                StreamingContent.ReadMap(),
                Board.Empty);
        }

        private static void PlaceAnArcher(ComposedRound round, out int column, out int row)
        {
            for (row = 0; row < round.Map.Height; row++)
            {
                for (column = 0; column < round.Map.Width; column++)
                {
                    BuildAction place = BuildAction.Of(ActionKind.Place, ArcherId, column, row);

                    if (round.Allows(place))
                    {
                        round.Do(place);

                        return;
                    }
                }
            }

            column = 0;
            Assert.Fail("No cell on the shipped map takes an archer.");
        }
    }
}
