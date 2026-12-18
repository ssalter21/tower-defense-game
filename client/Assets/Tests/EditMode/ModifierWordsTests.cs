using System.Linq;
using NUnit.Framework;
using Sim;
using View;

namespace Tests.EditMode
{
    public class ModifierWordsTests
    {
        [Test]
        public void EachOfTheSevenRowsHasAPlainNameALineWithItsNumberAndWhoItHelps()
        {
            ModifierTable table = StreamingContent.ReadRunTypes().Modifiers;
            Ruleset rules = StreamingContent.ReadRuleset();

            string[] names = table.Rows.Select(ModifierWords.Name).ToArray();
            string[] lines = table.Rows.Select(row => ModifierWords.Line(row, table, rules)).ToArray();
            string[] helps = table.Rows.Select(ModifierWords.Helps).ToArray();

            Assert.That(names, Is.EqualTo(new[]
            {
                "Pierce Damage", "Magic Range", "Impact Speed", "Armoured Health", "Swift Speed", "Leak Bonus", "Forecast",
            }));
            Assert.That(lines, Is.EqualTo(new[]
            {
                "Your pierce towers hit 20% harder",
                "Your magic towers reach 20% further",
                "Your impact towers wait 15% less between shots",
                "Your armoured creeps have 20% more health",
                "Your swift creeps move 15% faster",
                "Creeps of yours that get through pay you "
                    + table.Under(rules, new[] { 6 }).BonusPercentOfLeakCost + "% of their cost, not "
                    + rules.BonusPercentOfLeakCost + "%",
                "Once in the run, see how this round would go before you press Done",
            }));
            Assert.That(helps, Is.EqualTo(new[]
            {
                ModifierWords.HelpsTowers, ModifierWords.HelpsTowers, ModifierWords.HelpsTowers,
                ModifierWords.HelpsWave, ModifierWords.HelpsWave, ModifierWords.HelpsGold, ModifierWords.HelpsChoices,
            }));

            foreach (string words in names.Concat(lines))
            {
                Assert.That(words.ToLowerInvariant(), Does.Not.Contain("ordinary").And.Not.Contain("game changer"));
            }
        }

        [Test]
        public void TheNextOfferIsNamedUntilTheLastHasPassed()
        {
            Assert.That(ModifierWords.NextOffer(1), Is.EqualTo("Next choice: wave 2"));
            Assert.That(ModifierWords.NextOffer(2), Is.EqualTo("Next choice: wave 5"));
            Assert.That(ModifierWords.NextOffer(6), Is.EqualTo("Next choice: wave 8"));
            Assert.That(ModifierWords.NextOffer(8), Is.Empty);
        }

        [Test]
        public void ARangeAPickChangedIsMarkedInThePickColourOnTheBoard()
        {
            UnitTypeTable types = StreamingContent.ReadRunTypes();
            UnitTypeTable picked = PickedRows.Under(types, new[] { 2 });
            UnitType magic = types.Types.First(type => type.Role == UnitRole.Placed && type.AttackType == AttackType.Magic && type.RangeMilliHex > 0);
            UnitType pierce = types.Types.First(type => type.Role == UnitRole.Placed && type.AttackType == AttackType.Pierce && type.RangeMilliHex > 0);
            HexMap map = StreamingContent.ReadMap();
            Ruleset rules = StreamingContent.ReadRuleset();
            var marks = new ReachMarks(map);

            marks.Find(picked.ById(magic.Id), rules, map.Width / 2, map.Height / 2);

            Assert.That(marks.Picked, Is.True);
            Assert.That(marks.EdgeTint, Is.EqualTo(ChromeTheme.Palette.Pick));

            marks.Find(picked.ById(pierce.Id), rules, map.Width / 2, map.Height / 2);

            Assert.That(marks.Picked, Is.False);
            Assert.That(marks.EdgeTint, Is.EqualTo(marks.Tint));
        }

        [Test]
        public void AFigureAPickChangedSaysWhatItWasAndAnUnchangedOneSaysNothing()
        {
            UnitTypeTable types = StreamingContent.ReadRunTypes();
            UnitTypeTable picked = PickedRows.Under(types, new[] { 1 });
            UnitType pierce = types.Types.First(type => type.Role == UnitRole.Placed && type.AttackType == AttackType.Pierce && type.DamageMax > 0);
            UnitType magic = types.Types.First(type => type.Role == UnitRole.Placed && type.AttackType == AttackType.Magic && type.DamageMax > 0);
            UnitType mine = picked.ById(pierce.Id);

            Assert.That(PickedRows.BaseOf(mine), Is.SameAs(pierce));
            Assert.That(PickedRows.Was(mine, HexWheelReadout.DamageOf), Is.EqualTo(HexWheelReadout.DamageOf(pierce)));
            Assert.That(HexWheelReadout.DamageOf(mine), Is.Not.EqualTo(HexWheelReadout.DamageOf(pierce)));
            Assert.That(PickedRows.Was(mine, HexWheelReadout.RangeOf), Is.Empty);
            Assert.That(PickedRows.Was(picked.ById(magic.Id), HexWheelReadout.DamageOf), Is.Empty);
            Assert.That(PickedRows.Was(pierce, HexWheelReadout.DamageOf), Is.Empty, "A base row has nothing to compare with.");
            Assert.That(PickedRows.Under(types, new int[0]), Is.SameAs(types));
        }
    }
}
