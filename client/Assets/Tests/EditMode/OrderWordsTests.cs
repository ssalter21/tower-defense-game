using NUnit.Framework;
using Sim;
using View;

namespace Tests.EditMode
{
    public class OrderWordsTests
    {
        [Test]
        public void EachOrderIsNamedFromItsLabelAndDescribedFromItsOwnNumbers()
        {
            OrderTable orders = StreamingContent.ReadRunTypes().Orders;

            Assert.That(OrderWords.Name(orders.ById(1)), Is.EqualTo("Slow"));
            Assert.That(OrderWords.Line(orders.ById(1)), Is.EqualTo("Creeps within 2 hexes move 50% slower for 10 s"));
            Assert.That(OrderWords.Name(orders.ById(2)), Is.EqualTo("Strip"));
            Assert.That(OrderWords.Line(orders.ById(2)), Is.EqualTo("Creeps within 2 hexes lose 50% armour for 10 s"));
            Assert.That(OrderWords.Name(orders.ById(3)), Is.EqualTo("Strike"));
            Assert.That(OrderWords.Line(orders.ById(3)), Is.EqualTo("1000 damage to creeps within 1 hex"));
        }

        [Test]
        public void TimeIsShownInMinutesAndSecondsAndNeverInTicks()
        {
            Assert.That(OrderWords.Clock(0), Is.EqualTo("0:00"));
            Assert.That(OrderWords.Clock(735), Is.EqualTo("0:24.5"));
            Assert.That(OrderWords.Clock(1800), Is.EqualTo("1:00"));
            Assert.That(OrderWords.Clock(OrderWords.TimelineTicks), Is.EqualTo("5:00"));
            Assert.That(OrderWords.HoldOf(0), Is.EqualTo(OrderWords.NoHold));
            Assert.That(OrderWords.HoldOf(OrderWords.HoldStepTicks), Is.EqualTo("Hold 5 s"));
            Assert.That(OrdersChrome.TickAt(0.5f), Is.EqualTo(OrderWords.TimelineTicks / 2));
        }
    }
}
