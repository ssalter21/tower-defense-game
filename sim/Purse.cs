using System;
using System.Globalization;

namespace Sim
{
    /// <summary>
    /// What one wave paid a purse, itemised, and the purse it left behind.
    /// </summary>
    /// <remarks>
    /// Itemised rather than summed, because the four lines answer different
    /// questions: the interest is what banking was worth, the base is what the
    /// wave was worth for happening, the bonus is what the wave's own damage was
    /// worth, and the bounty is what the round's defense was paid for the bodies
    /// it killed. A run's retrospective is a fold over these.
    /// </remarks>
    public sealed class WavePayment
    {
        internal WavePayment(int opening, int interest, int incomeBase, int bonus, int bounty, Purse purse)
        {
            Opening = opening;
            Interest = interest;
            IncomeBase = incomeBase;
            Bonus = bonus;
            Bounty = bounty;
            Purse = purse;
        }

        /// <summary>What the purse carried into the wave, and what earned the interest.</summary>
        public int Opening { get; }

        /// <summary>What the bank paid, rounded up and capped where the ruleset caps it.</summary>
        public int Interest { get; }

        /// <summary>The flat base, paid whether or not there was a field.</summary>
        public int IncomeBase { get; }

        /// <summary>
        /// The performance bonus: the ruleset's share of what this wave got
        /// past the field, priced in gold. Proportional and uncapped, so twice
        /// the damage is twice the bonus, and zero only for a wave that got
        /// nothing past.
        /// </summary>
        public int Bonus { get; }

        /// <summary>
        /// The bounties this round's defense collected: what every body it
        /// killed pays, averaged over the field it met. The one line paid for
        /// what stood rather than for what walked, and the one earned during a
        /// match rather than at the end of one. See
        /// <c>docs/adr/0061-a-kill-pays-the-defender.md</c>.
        /// </summary>
        public int Bounty { get; }

        /// <summary>Everything the wave paid.</summary>
        public int Total => Interest + IncomeBase + Bonus + Bounty;

        /// <summary>The purse afterwards, holding what it opened with plus what it was paid.</summary>
        public Purse Purse { get; }

        public override string ToString() =>
            Opening.ToString(CultureInfo.InvariantCulture)
            + " + "
            + Interest.ToString(CultureInfo.InvariantCulture)
            + " interest + "
            + IncomeBase.ToString(CultureInfo.InvariantCulture)
            + " base + "
            + Bonus.ToString(CultureInfo.InvariantCulture)
            + " bonus + "
            + Bounty.ToString(CultureInfo.InvariantCulture)
            + " bounty = "
            + Purse.Gold.ToString(CultureInfo.InvariantCulture)
            + " gold";
    }

    /// <summary>
    /// The purse: one currency called gold, buying defense and offense alike.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>There is one wallet and this is it.</b> A tower and a creep and a
    /// scouting snapshot are all priced by the same <see cref="CostTable"/> and
    /// all paid for out of the same gold, so a build phase is one decision
    /// rather than two small independent ones.
    /// </para>
    /// <para>
    /// <b>A purse is a value.</b> Spending and being paid return a new one, so
    /// a run's economy is a fold over its rounds and a test can assert on any
    /// intermediate without replaying anything.
    /// </para>
    /// <para>
    /// <b>Unspent gold compounds.</b> What the purse carried through a wave
    /// earns interest at the ruleset's rate, rounded up -- one gold banked
    /// earns one, never nothing -- so an empty wave slot is an investment and
    /// every purchase is measured against what not making it would have grown
    /// to. Compounding is bounded by the run's round cap and by nothing else,
    /// which is what <see cref="RequireBoundedCompounding"/> exists to announce.
    /// </para>
    /// </remarks>
    public sealed class Purse
    {
        /// <summary>
        /// The round count that says the cap has been lifted: a run with no last
        /// wave. A run of no rounds at all is not a run and has no spelling
        /// here. See <see cref="RequireBoundedCompounding"/>.
        /// </summary>
        public const int RoundCapLifted = 0;

        /// <summary>What a percentage is out of. Not a lever: it is what the word means.</summary>
        private const int Percent = 100;

        private static readonly Purse Nothing = new Purse(0);

        private Purse(int gold)
        {
            Gold = gold;
        }

        /// <summary>A purse holding nothing.</summary>
        public static Purse Empty => Nothing;

        /// <summary>A purse holding this much gold.</summary>
        public static Purse Holding(int gold)
        {
            if (gold < 0)
            {
                throw new SimulationException(
                    "A purse was asked to hold "
                    + gold.ToString(CultureInfo.InvariantCulture)
                    + " gold. There is no credit in this economy: a purchase that cannot be afforded is "
                    + "refused rather than borrowed against.");
            }

            return gold == 0 ? Nothing : new Purse(gold);
        }

        /// <summary>What this purse holds.</summary>
        public int Gold { get; }

        /// <summary>
        /// Refuses a run whose bank would compound with nothing to stop it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Interest is a share of the bank paid every wave, so the bank grows
        /// geometrically and the only thing bounding it is the number of waves.
        /// Lifting the round cap therefore forces a ceiling on the interest, and
        /// a run configured with neither is a run whose gold goes to infinity.
        /// This is where that announces itself, rather than turning up later as
        /// an exploding number in a sweep nobody was watching.
        /// </para>
        /// <para>
        /// <b>Call this where a run is constructed</b>, before a wave is
        /// resolved. Refusing at the first overflow would be refusing after the
        /// run had already produced numbers.
        /// </para>
        /// </remarks>
        /// <param name="rules">Where the interest rate and its ceiling are authored.</param>
        /// <param name="rounds">
        /// How many rounds the run lasts, or <see cref="RoundCapLifted"/> for a
        /// run with no last wave.
        /// </param>
        public static void RequireBoundedCompounding(Ruleset rules, int rounds)
        {
            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            if (rounds < 0)
            {
                throw new SimulationException(
                    "A run was constructed to last "
                    + rounds.ToString(CultureInfo.InvariantCulture)
                    + " rounds. A run lasts a whole number of them, and the cap being lifted is written "
                    + "as "
                    + RoundCapLifted.ToString(CultureInfo.InvariantCulture)
                    + " rather than as a negative length.");
            }

            if (rounds != RoundCapLifted || rules.InterestCapGold != Ruleset.NoInterestCeiling)
            {
                return;
            }

            throw new SimulationException(
                "This run has no round cap and its ruleset has no interest cap, so the bank compounds at "
                + rules.InterestPercentPerWave.ToString(CultureInfo.InvariantCulture)
                + "% a wave with nothing to stop it. Compounding is bounded by the round cap and by "
                + "nothing else, so lifting the cap forces a ceiling on the interest -- the cap column "
                + "of the ruleset's 'interest' row. Refused before the run starts rather than discovered "
                + "later as an exploding number.");
        }

        /// <summary>The purse after buying this many of one thing.</summary>
        public Purse Spend(CostTable costs, Purchase what, int count)
        {
            if (costs is null)
            {
                throw new ArgumentNullException(nameof(costs));
            }

            int price = costs.PriceOf(what, count);

            if (price > Gold)
            {
                throw new SimulationException(
                    "A purse holding "
                    + Gold.ToString(CultureInfo.InvariantCulture)
                    + " gold was spent "
                    + price.ToString(CultureInfo.InvariantCulture)
                    + " on "
                    + count.ToString(CultureInfo.InvariantCulture)
                    + " of "
                    + what.ToString()
                    + ". A purchase nobody can afford is refused where the command is read, so reaching "
                    + "here means an unaffordable command was let through.");
            }

            return Holding(Gold - price);
        }

        public Purse Refund(int gold)
        {
            if (gold < 0)
            {
                throw new SimulationException(
                    "A purse holding "
                    + Gold.ToString(CultureInfo.InvariantCulture)
                    + " gold was refunded "
                    + gold.ToString(CultureInfo.InvariantCulture)
                    + ". A refund gives back gold a purchase took, so one below zero is a purchase "
                    + "under another name.");
            }

            return Holding(checked(Gold + gold));
        }

        /// <summary>
        /// What a wave pays this purse, and the purse afterwards.
        /// </summary>
        /// <remarks>
        /// Four lines, in this order. The interest is taken on what the purse
        /// carried <b>through</b> the wave, before the wave's own money lands,
        /// which is what makes not spending an investment rather than a
        /// rebate. The base is flat. The bonus is the ruleset's share of what
        /// the wave got past, so a wave that dealt twice as much is paid twice
        /// as much for it. The bounty is what the round's defense was paid for
        /// killing, and it arrives whole rather than at a rate: what a kill pays
        /// is authored on the row that died, so there is no share of it left for
        /// a ruleset to take.
        /// </remarks>
        /// <param name="rules">The interest rate, its ceiling, the base and the bonus rate.</param>
        /// <param name="leakCostDealt">What this wave got past its opponents, priced in gold.</param>
        /// <param name="bountyEarned">What this round's defense was paid for the bodies it killed.</param>
        public WavePayment CloseWave(Ruleset rules, int leakCostDealt, int bountyEarned)
        {
            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            return Closed(rules, BonusOn(rules, leakCostDealt), Bountied(bountyEarned));
        }

        /// <summary>
        /// The most a wave can pay this purse, for whoever cannot know what the
        /// wave did.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The interest and the base, and then the bonus on the most leak cost
        /// the wave could conceivably have dealt rather than on what it dealt --
        /// so this is an upper bound on the payment and never the payment. What
        /// a wave earns depends on what it got past the field, which is a number
        /// only a resolved round has.
        /// </para>
        /// <para>
        /// <b>The ceiling is finite because leak cost is.</b> A leak costs its
        /// creep's price one for one, so a round deals at most the full price of
        /// the wave it sent -- <see cref="WaveScript.FullPrice"/>, which a
        /// stored decision yields without playing anything.
        /// </para>
        /// <para>
        /// <b>The bound is above rather than below on purpose.</b> A walk over a
        /// stored stream spends this purse checking whether each decision was
        /// affordable; bounded above, everything it refuses was unaffordable
        /// whatever the run performed, and a decision it lets through is checked
        /// again against the purse the round really holds. Bounded below it would
        /// refuse decisions the run affords perfectly well.
        /// </para>
        /// </remarks>
        /// <param name="rules">The interest rate, its ceiling, the base and the bonus rate.</param>
        /// <param name="mostLeakCostDealable">
        /// The most this wave could have got past, priced in gold. A number
        /// below what the round could really deal turns this into a floor, which
        /// is the one way the walk goes wrong.
        /// </param>
        /// <param name="mostBountyEarnable">
        /// The most this round's defense could have been paid for killing, under
        /// the same reading and for the same reason. See
        /// <see cref="Run.MostBountyEarnable"/>, which is where the number comes
        /// from.
        /// </param>
        public WavePayment CloseWaveAtBest(Ruleset rules, int mostLeakCostDealable, int mostBountyEarnable)
        {
            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            return Closed(rules, BonusOn(rules, mostLeakCostDealable), Bountied(mostBountyEarnable));
        }

        /// <summary>
        /// What the bonus came to over a whole run: what each round dealt,
        /// priced at the ruleset's rate and added up.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>A fold over the outcome vector and nothing else.</b> The vector
        /// carries what every round of the run got past the field it faced, so
        /// what a run earned for its offense is arithmetic over a stored run --
        /// no tick is replayed and no match is resolved to find out what a round
        /// paid.
        /// </para>
        /// <para>
        /// <b>Round by round rather than over the total.</b> A round's bonus is
        /// truncated where it is paid, so the rate applied once to the sum would
        /// come out above what the rounds were handed.
        /// </para>
        /// </remarks>
        /// <param name="rules">Where the bonus rate is authored.</param>
        /// <param name="outcome">The vector, played or rebuilt from a stored one.</param>
        public static int BonusOver(Ruleset rules, RunOutcome outcome)
        {
            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            if (outcome is null)
            {
                throw new ArgumentNullException(nameof(outcome));
            }

            long earned = 0;

            for (int round = 0; round < outcome.Rounds.Count; round++)
            {
                earned += BonusOn(rules, outcome.Rounds[round].LeakCostDealt);
            }

            if (earned > int.MaxValue)
            {
                throw new SimulationException(
                    "A run's waves earned "
                    + earned.ToString(CultureInfo.InvariantCulture)
                    + " gold in performance bonuses, which does not fit in the 32-bit integer gold is "
                    + "counted in. A bonus is a share of what a round dealt, so a total past that range "
                    + "is a bonus rate or a cost column authored in the wrong units.");
            }

            return (int)earned;
        }

        /// <summary>
        /// The purse after the interest, the base, a bonus somebody worked out
        /// and the bounty.
        /// </summary>
        private WavePayment Closed(Ruleset rules, long bonus, int bounty)
        {
            long interest = InterestOn(rules, Gold);
            long closing = Gold + interest + rules.IncomeBasePerWave + bonus + bounty;

            if (closing > int.MaxValue)
            {
                throw new SimulationException(
                    "A wave closed a purse at "
                    + closing.ToString(CultureInfo.InvariantCulture)
                    + " gold, which does not fit in the 32-bit integer a purse is kept in. Interest "
                    + "compounds, so a bank left alone for long enough leaves that range on its own -- "
                    + "which is the consequence a lifted round cap forces an interest cap to answer.");
            }

            return new WavePayment(
                Gold,
                (int)interest,
                rules.IncomeBasePerWave,
                (int)bonus,
                bounty,
                Holding((int)closing));
        }

        /// <summary>
        /// What a bank of this size earns in one wave: the rate, rounded up, and
        /// then the ruleset's ceiling if it has one.
        /// </summary>
        private static long InterestOn(Ruleset rules, int bank)
        {
            // Rounded up rather than truncated, so that a bank small enough for
            // its share to be a fraction still earns a coin. One gold at ten
            // percent earns one.
            long earned = (((long)bank * rules.InterestPercentPerWave) + Percent - 1) / Percent;

            if (rules.InterestCapGold != Ruleset.NoInterestCeiling && earned > rules.InterestCapGold)
            {
                return rules.InterestCapGold;
            }

            return earned;
        }

        /// <summary>
        /// A bounty, refused if it is not one. Paid whole -- what a kill pays is
        /// authored on the row that died, so no rate applies to it and there is
        /// nothing here to truncate.
        /// </summary>
        private static int Bountied(int bountyEarned)
        {
            if (bountyEarned < 0)
            {
                throw new SimulationException(
                    "A purse was paid "
                    + bountyEarned.ToString(CultureInfo.InvariantCulture)
                    + " gold in bounties. A bounty is authored as a non-negative column and paid once "
                    + "per body killed, so a figure below zero is a defense being charged for "
                    + "defending.");
            }

            return bountyEarned;
        }

        /// <summary>
        /// The ruleset's share of what a wave got past, in gold, truncated. A
        /// wave that got nothing past is paid nothing for it.
        /// </summary>
        private static long BonusOn(Ruleset rules, int leakCostDealt)
        {
            if (leakCostDealt < 0)
            {
                throw new SimulationException(
                    "A bonus was asked for on "
                    + leakCostDealt.ToString(CultureInfo.InvariantCulture)
                    + " gold of leak cost. A leak costs its creep's price one for one and a price is "
                    + "never negative, so a figure below zero is a subtraction somebody performed twice "
                    + "-- and the bonus is proportional to it, so it would be a wave charged for "
                    + "attacking.");
            }

            return (long)leakCostDealt * rules.BonusPercentOfLeakCost / Percent;
        }
    }
}
