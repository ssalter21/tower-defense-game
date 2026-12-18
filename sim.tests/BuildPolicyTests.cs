namespace Sim.Tests;

/// <summary>
/// The two scripted players a run can be played by: the defensive half that
/// covers the route and then upgrades what it stood, and the even share that
/// composes it with a wave.
/// </summary>
/// <remarks>
/// <para>
/// <b>Everything here is fought over the committed content.</b> Which tower is
/// cheapest, how many of them the corridor needs and where the ties fall are all
/// facts about <c>content/map.txt</c> and <c>content/units.txt</c> -- so a
/// synthetic roster standing in for them would be a fixture that stays green
/// while the board every row of the balance report is actually played on has
/// changed underneath it.
/// </para>
/// <para>
/// <b>Each assertion was watched failing under a deliberately wrong input</b>,
/// and the wrong input is written above it so the observation can be repeated.
/// </para>
/// </remarks>
public class BuildPolicyTests
{
    /// <summary>The committed soldier: thirty gold and one hex of range, so the cheapest row that can stand.</summary>
    private const int Soldier = 11;

    /// <summary>The committed archer: forty gold and three hexes.</summary>
    private const int Archer = 3;

    /// <summary>The committed mage: ninety-two gold, and the root of the magic projectile line.</summary>
    private const int Mage = 4;

    /// <summary>The committed ranger: forty gold and four hexes, the Archer line's second rung.</summary>
    private const int Ranger = 14;

    /// <summary>The Barbarian: thirty-three gold and one hex, the slow heavy melee root.</summary>
    private const int Barbarian = 17;

    /// <summary>The Paladin: thirty-seven gold and one hex, the magic melee root.</summary>
    private const int Paladin = 20;

    /// <summary>The Cleric: thirty-two gold and three hexes, the magic ranged root.</summary>
    private const int Cleric = 23;

    /// <summary>The Druid: thirty gold and three and a half hexes, the cheapest reach on the roster.</summary>
    private const int Druid = 28;

    /// <summary>The Rogue: thirty-three gold and two hexes, thrown fast.</summary>
    private const int Rogue = 32;

    /// <summary>The Engineer: thirty gold and four hexes, lobbed slowly.</summary>
    private const int Engineer = 35;

    /// <summary>The creep the runs below are about.</summary>
    private const int Minion = 1;

    /// <summary>
    /// The committed roster's placed rows, cheapest first and then by id, which
    /// is the order the bot walks them in. Nine lines of three rungs, so
    /// twenty-seven of them.
    /// </summary>
    /// <remarks>
    /// Written out by hand rather than derived, exactly as the ladder below is:
    /// a row appended to <c>content/units.txt</c> has to land here as a red
    /// assertion, because an oracle that recomputed this order would agree with
    /// the bot about an ordering neither of them had been told.
    /// </remarks>
    private static readonly int[] ByPrice =
    {
        // 25 gold: paladin. 30: soldier, druid, elder, overgrowth, engineer,
        // artificer, mortar
        Paladin, Soldier, Druid, 29, 30, Engineer, 36, 37,

        // 32: cleric, bishop, consecration. 33: barbarian, rogue. 37: templar,
        // blessing
        Cleric, 24, 25, Barbarian, Rogue, 21, 22,

        // 40: archer, ranger. 41: sergeant, shield-wall. 43: cutthroat
        Archer, Ranger, 15, 16, 33,

        // 50: berserker, slam. 60: overwatch. 68: signal-flare. 71: snare.
        // 72: volley
        18, 19, 31, 52, 50, 51,

        // 92: mage. 124: sorcerer, unravel. 129: fan-of-knives
        Mage, 26, 27, 34,
    };

    /// <summary>
    /// The same list without the rows an edge of the ladder points at, which may
    /// not be placed: one root per tower line, and there are nine lines.
    /// </summary>
    private static readonly int[] Placeable =
        { Paladin, Soldier, Druid, Engineer, Cleric, Barbarian, Rogue, Archer, Mage };

    /// <summary>
    /// How many waves the runs below last. Three towers cover the whole corridor
    /// and each upgrade behind them costs more than an early round's half, so a
    /// shorter run would observe the first phase alone and say nothing about the
    /// second.
    /// </summary>
    private const int Waves = 16;

    /// <summary>
    /// How many rounds <see cref="Banked"/> spends taking and sending nothing.
    /// Four is what it takes for half a purse to hold more than one action.
    /// </summary>
    private const int Idle = 4;

    /// <summary>How many opponents a round of them is resolved against.</summary>
    private const int FieldSize = 2;

    private static readonly Ruleset Rules = TheRuleset.Committed();

    [Fact]
    public void The_defense_takes_half_the_purse_and_what_it_declines_to_spend_banks()
    {
        // Half the purse, rounded down, and the wave gets the rest of the purse
        // rather than the rest of the half. An opening round is the clearest
        // place to read it: a hundred gold splits fifty and fifty, the board
        // takes one thirty-gold engineer and cannot afford a second, and the
        // twenty it did not spend banks instead of buying two more minions.
        //
        // That banking is what the interest rate and the unspent-gold column
        // have to be about -- a player that always emptied its purse would make
        // both of them constants.
        //
        // OBSERVED: hand the wave what the defense left rather than the half it
        // was never offered -- price the actions in EvenShareBot.Decide and take
        // that off the purse for the wave's share. This goes red on the spend,
        // and three more rows of this class go red behind it on runs that reach
        // different boards with the extra gold.
        Run run = TheBuild.Fresh(fieldSize: FieldSize);

        Assert.Equal(100, run.Purse.Gold);
        Assert.Equal(50, CoverThenUpgradeBot.BudgetOf(run.Purse));

        BuildPhase phase = EvenShareBot.Decide(run, Minion);
        RoundReport report = run.Advance(phase);

        Assert.Equal(Engineer, Assert.Single(phase.Actions).TypeId);
        Assert.Equal(80, report.Build.Spent);
        Assert.Equal(20, report.Build.Purse.Gold);

        // And the half is rounded down, so an odd purse leaves the odd coin on
        // the wave's side rather than on the board's.
        Assert.Equal(50, CoverThenUpgradeBot.BudgetOf(Purse.Holding(101)));
    }

    [Fact]
    public void The_cell_a_tower_goes_on_is_the_first_in_canonical_order_to_reach_the_best_score()
    {
        // Candidate cells are walked by row and then by column, and a cell has
        // to beat the count standing to take it -- so where several cells reach
        // the same number of route hexes the board does not, the earliest of
        // them keeps it. That is a total order over the cells with no sort and
        // no comparator, which is how every other tie in the simulation is
        // settled.
        //
        // Every placement of a whole run is checked against the cells that were
        // available to it, and the run is required to have met a tie at least
        // once -- otherwise the arithmetic picked every cell and this asserts
        // nothing. On the committed map the tie falls on the third tower, which
        // has four hexes of corridor left to reach and two cells that reach
        // them.
        //
        // OBSERVED: take a cell on a tie as well -- compare with >= in
        // CoverThenUpgradeBot.Best. This goes red, (3, 4) where (1, 4) was
        // expected, which is the last maximiser instead of the first.
        HexMap map = TheMatch.Map();
        int ties = 0;

        foreach ((Board opening, IReadOnlyList<BuildAction> actions) in Played())
        {
            Board board = opening;

            foreach (BuildAction action in actions)
            {
                UnitType type = TheMatch.Types().ById(action.TypeId);

                if (action.Kind == ActionKind.Upgrade)
                {
                    board = board.Upgrade(type, action.Column, action.Row);
                    continue;
                }

                List<(int Column, int Row)> maximisers = Maximisers(map, board, type);

                // A place that adds nothing is a second tower on route
                // something already watches, and the cell it goes on is the
                // value rule's rather than this walk's -- see
                // Once_the_route_is_covered_the_bot_buys_the_most_damage_over_the_route_per_gold.
                if (maximisers.Count > 0)
                {
                    Assert.Equal(maximisers[0], (action.Column, action.Row));

                    if (maximisers.Count > 1)
                    {
                        ties++;
                    }
                }

                board = board.Place(type, action.Column, action.Row);
            }
        }

        Assert.True(
            ties > 0,
            "No placement of this run had two cells to choose between, so the arithmetic settled every one of "
            + "them and the walk order is not what picked a cell.");
    }

    [Fact]
    public void Every_action_the_bot_takes_reaches_the_route_or_upgrades_a_placement()
    {
        // The bot cannot burn gold on nothing, and it is avoided by
        // construction rather than accepted. A tower that reaches no part of the
        // route is a legal decision -- a player is allowed to build somewhere
        // useless -- so one bought by mistake would stand on the board and never
        // show up as unspent gold, because the gold was spent.
        //
        // Every place is therefore required to reach some of the route and every
        // upgrade to name a cell something already stands on. A place is no
        // longer required to reach route nothing reaches yet: once the route is
        // covered the bot may stand a second tower on a stretch something
        // already watches. The run below has placed and upgraded; since the
        // roster of 14 December 2026 it stands no second tower on watched route,
        // so that third path is no longer exercised here, only scored by
        // Once_the_route_is_covered_the_bot_buys_the_most_damage_over_the_route_per_gold.
        //
        // OBSERVED: score a row by what it deals and never by what it watches --
        // drop the Reaching term out of CoverThenUpgradeBot.DamageOverRoute. This
        // goes red, "place type 11 at column 0, row 0 reaches no route hex at
        // all", which is a soldier in the corner of the board.
        HexMap map = TheMatch.Map();
        int places = 0;
        int redundant = 0;
        int upgrades = 0;

        foreach ((Board opening, IReadOnlyList<BuildAction> actions) in Played())
        {
            Board board = opening;

            foreach (BuildAction action in actions)
            {
                UnitType type = TheMatch.Types().ById(action.TypeId);

                if (action.Kind == ActionKind.Upgrade)
                {
                    Assert.False(board.IsFree(action.Column, action.Row), action.ToString() + " names an empty cell.");

                    board = board.Upgrade(type, action.Column, action.Row);
                    upgrades++;
                    continue;
                }

                Assert.True(board.IsFree(action.Column, action.Row), action.ToString() + " names a taken cell.");

                int before = Reached(map, board);

                Assert.True(
                    Alone(map, type, action.Column, action.Row) > 0,
                    action.ToString() + " reaches no route hex at all.");

                board = board.Place(type, action.Column, action.Row);
                places++;

                if (Reached(map, board) == before)
                {
                    redundant++;
                }
            }
        }

        Assert.True(
            places > redundant && upgrades > 0,
            "This run took " + places + " places, " + redundant + " of them redundant, and " + upgrades
            + " upgrades.");
    }

    [Fact]
    public void The_bot_opens_on_the_engineer_and_never_reaches_a_second_rung_at_all()
    {
        // Two consequences of the rules rather than rules of their own, written
        // down because both are the kind of thing somebody finds in the report
        // and reads as a bug.
        //
        // THE OPENING PURSE BUYS AN ENGINEER. The covering half scores reach per
        // gold, and the engineer is four hexes for thirty -- the best of that
        // ratio on the widened roster, ahead of the druid's three and a half for
        // thirty and the archer's three for forty. It opened on the archer while
        // the roster was four rows; nine lines of roots is what moved it.
        //
        // NO SECOND RUNG IS EVER BUILT, and the ranger is the clearest case. An
        // upgrade is scored per gold of what the new row costs ABOVE the one
        // standing, and the ranger costs exactly what the archer costs -- a
        // difference of nothing, which is no score at all rather than a poor
        // one. Five more rungs are flat against the row beneath them for the
        // same reason, and the rest are dear enough that a cheaper root on a
        // free cell outscores them. That is worth knowing rather than fixing
        // here: this bot's defense exercises no upgrade edge at all, so nothing
        // a scripted run plays says anything about a second or third rung. It
        // is a property of this bot's rule and not of the ladder.
        //
        // OBSERVED: score by price alone -- return the first type with anything
        // to gain out of CoverThenUpgradeBot.BestValue. This goes red on the
        // opening action, type 11 where 35 was expected.
        //
        // OBSERVED: drop the Placeable filter from CoverThenUpgradeBot.Decide.
        // This goes red the other way, on a rung the ladder refuses to place,
        // and every scripted run in the project dies on that placement.
        UnitTypeTable types = TheMatch.Types();
        CostTable costs = CostTable.From(TheRuleset.Committed(), types);
        HexMap map = TheMatch.Map();
        var built = new List<int>();

        foreach ((Board _, IReadOnlyList<BuildAction> actions) in Played())
        {
            foreach (BuildAction action in actions)
            {
                if (!built.Contains(action.TypeId))
                {
                    built.Add(action.TypeId);
                }
            }
        }

        Assert.Equal(Engineer, built[0]);
        Assert.DoesNotContain(Ranger, built);

        // Eight different roots get built, so the ranger's absence is the two
        // rules above and not a player that only ever buys one thing. Every one
        // of them is a root: nothing an edge points at is ever reached.
        //
        // IT WAS SIX WHILE THE MAP CLIMBED THREE FLAT TIERS. The barbarian and
        // the paladin are what the landscape added: the committed six do not
        // reach across a regraded board, so the covering half keeps finding
        // route left to watch and goes on buying roots for cells the flat map
        // never left open. Two more names on this list is the board moving and
        // not the rule -- the rule is unchanged, and the ranger is still absent
        // from it for the reason above. The soldier left it on 14 December 2026,
        // when the paladin's price fell to 25 and it became the cheapest root,
        // and came back last when hills began to block shots.
        Assert.Equal(
            new[] { Engineer, Druid, Paladin, Cleric, Rogue, Archer, Barbarian, Soldier },
            built);

        UpgradeLadder ladder = TheMatch.Ladder(types);

        Assert.All(built, id => Assert.False(ladder.IsTargetOfAnEdge(id)));

        // And the reason, in the comparisons the rule makes: the engineer
        // reaches more corridor per gold than the archer even though it is
        // cheaper, the archer beats the soldier the same way, and the ranger
        // would have beaten the archer on reach at the same price if the ladder
        // let it be placed at all.
        int ranger = Widest(map, types.ById(Ranger));
        int archer = Widest(map, types.ById(Archer));
        int soldier = Widest(map, types.ById(Soldier));
        int engineer = Widest(map, types.ById(Engineer));

        Assert.Equal(costs.PriceOf(Purchase.Unit(Archer)), costs.PriceOf(Purchase.Unit(Ranger)));
        Assert.True(ranger > archer);
        Assert.True(
            engineer * costs.PriceOf(Purchase.Unit(Archer)) > archer * costs.PriceOf(Purchase.Unit(Engineer)),
            "The archer reaches " + archer + " route hexes against the engineer's " + engineer + ".");
        Assert.True(
            archer * costs.PriceOf(Purchase.Unit(Soldier)) > soldier * costs.PriceOf(Purchase.Unit(Archer)),
            "The soldier reaches " + soldier + " route hexes against the archer's " + archer + ".");

        // And the price the ranger is never reached over: equal to the archer's,
        // so a climb that wants a strictly dearer row steps straight past it.
        Assert.Equal(costs.PriceOf(Purchase.Unit(Archer)), costs.PriceOf(Purchase.Unit(Ranger)));
    }

    [Fact]
    public void Once_the_route_is_covered_the_bot_buys_the_most_damage_over_the_route_per_gold()
    {
        // THE RULE, IN A SENTENCE. Once nothing the bot may place covers any
        // route that is not already covered, every purchase left is scored the
        // same way -- the middle of a row's damage roll, over the ticks between
        // its shots, times the bodies one shot hits, times the route hexes it
        // reaches from the cell in question, per gold that row costs above
        // whatever stands on that cell -- and the highest score is bought,
        // whether that is an upgrade of a placement or a second tower on a cell
        // nothing stands on. An empty cell has nothing standing on it, so a
        // place is scored per gold of the whole price.
        //
        // Every action of a whole run taken after the covering phase is checked
        // against every candidate that was open to it, recomputed here off the
        // unit table and off the coverage intervals a match resolves range
        // through.
        //
        // OBSERVED: take the biggest top and never divide by the gold --
        // compare with `damage > bestDamage` instead of cross-multiplying in
        // CoverThenUpgradeBot.BestBuy. This goes red, place type 4 at column
        // 13, row 10 where upgrade type 3 at column 5, row 0 was expected: a
        // 92-gold mage bought for its damage where 10 gold turns a standing
        // soldier into an archer.
        HexMap map = TheMatch.Map();
        UnitTypeTable types = TheMatch.Types();
        CostTable costs = CostTable.From(TheRuleset.Committed(), types);
        UpgradeLadder ladder = TheMatch.Ladder(types);
        int scored = 0;
        int steps = 0;

        // The two rosters this oracle walks are written out by hand for
        // readability, so they are held against the table and the ladder they
        // came from: a row appended to content/units.txt would otherwise leave
        // this test scoring candidates the bot considers and it does not, which
        // is a wrong oracle rather than a red assertion.
        int[] placed = types.Types
            .Where(type => type.Role == UnitRole.Placed)
            .OrderBy(type => costs.PriceOf(Purchase.Unit(type.Id)))
            .ThenBy(type => type.Id)
            .Select(type => type.Id)
            .ToArray();

        Assert.Equal(ByPrice, placed);
        Assert.Equal(
            Placeable,
            placed.Where(id => !ladder.IsTargetOfAnEdge(id) && !ladder.IsResultOfAMerge(id)).ToArray());

        foreach ((Board opening, IReadOnlyList<BuildAction> actions) in Played())
        {
            Board board = opening;

            // The cells this round put a tower on, so that a cell it then
            // climbs out of again can be recognised below.
            var stood = new List<(int Column, int Row)>();

            foreach (BuildAction action in actions)
            {
                UnitType type = types.ById(action.TypeId);

                if (!Covering(map, board, types))
                {
                    Assert.Equal(
                        Bought(map, board, types, costs, ladder),
                        (action.Kind, action.TypeId, action.Column, action.Row));

                    scored++;
                }

                if (action.Kind == ActionKind.Upgrade)
                {
                    // A row bought and then climbed out of in the same round.
                    // The score divides by what a row costs ABOVE the one under
                    // it while the purse pays that row's whole price, so a cheap
                    // tower is a cheap way to make an upgrade look good: a
                    // soldier here is 30 gold spent to buy a 40-gold archer for
                    // 70. That is a consequence of the rule and not a rule, and
                    // it is written down here because it is the kind of thing
                    // somebody finds in the report and reads as a bug.
                    steps += stood.Contains((action.Column, action.Row)) ? 1 : 0;

                    board = board.Upgrade(type, action.Column, action.Row);
                    continue;
                }

                stood.Add((action.Column, action.Row));
                board = board.Place(type, action.Column, action.Row);
            }
        }

        Assert.True(scored > 0, "No round of this run got past the covering phase.");
        Assert.True(steps > 0, "No round of this run placed a tower and upgraded it again.");

        // And the comparison the rule is about, in the numbers it is made of.
        // The mage deals less a tick than the archer for more than twice the
        // price -- which is what the price-alone rule bought anyway -- so an
        // archer becomes a mage only where the mage's extra hex of reach carries
        // the score, and the run above shows both answers.
        UnitType archer = types.ById(Archer);
        UnitType mage = types.ById(Mage);

        Assert.True(
            (mage.DamageMin + mage.DamageMax) * archer.CooldownTicks
                < (archer.DamageMin + archer.DamageMax) * mage.CooldownTicks,
            "The mage deals more a tick than the archer, so this roster no longer poses the question.");
        Assert.Equal(52, costs.PriceOf(Purchase.Unit(Mage)) - costs.PriceOf(Purchase.Unit(Archer)));
        Assert.True(mage.RangeMilliHex > archer.RangeMilliHex);
    }

    [Fact]
    public void One_policy_call_carries_both_the_actions_and_the_slots()
    {
        // A round is one decision over one wallet, so the two halves arrive as
        // one build phase and are paid for out of one purse in one walk. The
        // even share is the composition and not a second decision: what to build
        // is asked of the defensive player and copied in unchanged.
        //
        // OBSERVED: compose the phase out of the slots alone -- drop the loop
        // that copies the actions in at the end of EvenShareBot.Decide. This
        // goes red, no actions where the defensive half decided two places, and
        // every other row of this class goes red behind it on a run that never
        // builds anything.
        Run run = TheBuild.Fresh(fieldSize: FieldSize);

        run.Advance(EvenShareBot.Decide(run, Minion));

        IReadOnlyList<BuildAction> defensive = CoverThenUpgradeBot.Decide(run);
        BuildPhase phase = EvenShareBot.Decide(run, Minion);

        Assert.Equal(defensive, phase.Actions);
        Assert.NotEmpty(phase.Actions);
        Assert.All(phase.Actions, action => Assert.Equal(ActionKind.Place, action.Kind));

        // And the slots were filled out of what the defensive half was not
        // offered, so the one purse pays for both.
        int wave = run.Purse.Gold - CoverThenUpgradeBot.BudgetOf(run.Purse);
        int sent = 0;

        // What the slots cost, which is what they add rather than what they
        // hold: a creep is bought once and attacks every round after, so the
        // bot carries its previous rounds' creeps forward for free and spends
        // its share on the increase.
        foreach (WaveSlot slot in phase.Slots)
        {
            sent += run.Costs.PriceOf(
                Purchase.Unit(slot.TypeId), slot.Count - run.Carrying.CountOf(slot.TypeId));
        }

        Assert.InRange(sent, wave - run.Costs.PriceOf(Purchase.Unit(Minion)) + 1, wave);
    }

    [Fact]
    public void The_actions_of_a_round_arrive_in_the_order_they_were_decided()
    {
        // The placement ordinals fall out of the order the actions are walked
        // in, so a round that builds several things is a different run when they
        // arrive in a different order rather than a different spelling of one.
        //
        // A round of the ordinary run buys at most one thing -- the cheapest
        // purchase worth making is a forty-gold ranger against a half that opens
        // at fifty -- so the order needs a purse fat enough to act on twice, and
        // four rounds of taking an option and sending nothing is what makes one.
        //
        // OBSERVED: append the actions in reverse in EvenShareBot.Decide. This
        // goes red on the first of the five, upgrade type 4 at column 11 row 4
        // where place type 14 at column 6 row 4 was expected -- a board that
        // upgrades a cell nothing stands on.
        Run run = Banked();
        IReadOnlyList<BuildAction> defensive = CoverThenUpgradeBot.Decide(run);
        BuildPhase phase = EvenShareBot.Decide(run, Minion);

        Assert.True(defensive.Count > 1, "This round decided " + defensive.Count + " actions.");
        Assert.Equal(defensive, phase.Actions);
    }

    /// <summary>
    /// A run four rounds into sending nothing, so that the
    /// defense's half of the purse holds more than one action.
    /// </summary>
    private static Run Banked()
    {
        Run run = TheBuild.Fresh(waves: Waves, fieldSize: FieldSize, deathEndsTheRun: false);

        for (int round = 0; round < Idle; round++)
        {
            run.Advance(BuildPhase.Of());
        }

        return run;
    }

    /// <summary>
    /// The free cells this type would reach the most unreached route hexes
    /// from, in the order the bot walks them. Empty where it would reach none:
    /// a cell that adds nothing is not a cell the bot chooses between.
    /// </summary>
    private static List<(int Column, int Row)> Maximisers(HexMap map, Board board, UnitType type)
    {
        var maximisers = new List<(int Column, int Row)>();
        int before = Reached(map, board);
        int best = 0;

        for (int row = 0; row < map.Height; row++)
        {
            for (int column = 0; column < map.Width; column++)
            {
                if (!board.IsFree(column, row) || !Footing.Of(map, Rules, type, column, row).Possible)
                {
                    continue;
                }

                int gained = Reached(map, board.Place(type, column, row)) - before;

                if (gained > best)
                {
                    best = gained;
                    maximisers.Clear();
                }

                if (gained == best && gained > 0)
                {
                    maximisers.Add((column, row));
                }
            }
        }

        return maximisers;
    }

    /// <summary>
    /// Whether any row the bot may stand outright still covers route the board
    /// does not, which is the whole of what keeps it in the covering phase.
    /// </summary>
    private static bool Covering(HexMap map, Board board, UnitTypeTable types)
    {
        foreach (int id in Placeable)
        {
            if (Maximisers(map, board, types.ById(id)).Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The highest-scoring purchase open on a board nothing can cover any more
    /// of: every row on every free cell it can stand on, then every upgrade of
    /// every placement, each scored as the rule says and compared by
    /// cross-multiplying so that no fraction rounds.
    /// </summary>
    /// <remarks>
    /// The two walks are in the order the bot takes them and a candidate has to
    /// beat the score standing to take it, so a tie goes to the first of them.
    /// </remarks>
    private static (ActionKind Kind, int TypeId, int Column, int Row) Bought(
        HexMap map,
        Board board,
        UnitTypeTable types,
        CostTable costs,
        UpgradeLadder ladder)
    {
        ActionKind bestKind = ActionKind.Place;
        int bestId = 0;
        int bestColumn = 0;
        int bestRow = 0;
        long bestDamage = 0;
        long bestGold = 1;

        foreach (int id in Placeable)
        {
            UnitType type = types.ById(id);
            long gold = (long)type.CooldownTicks * costs.PriceOf(Purchase.Unit(id));

            for (int row = 0; row < map.Height; row++)
            {
                for (int column = 0; column < map.Width; column++)
                {
                    if (!board.IsFree(column, row) || !Footing.Of(map, Rules, type, column, row).Possible)
                    {
                        continue;
                    }

                    long damage = DamageOverRoute(map, type, column, row);

                    if (damage * bestGold > bestDamage * gold)
                    {
                        (bestKind, bestId, bestColumn, bestRow) = (ActionKind.Place, id, column, row);
                        (bestDamage, bestGold) = (damage, gold);
                    }
                }
            }
        }

        for (int index = 0; index < board.Placements.Count; index++)
        {
            Placement placement = board.Placements[index];
            int standing = costs.PriceOf(Purchase.Unit(placement.Type.Id));

            foreach (int id in ByPrice)
            {
                UnitType into = types.ById(id);
                int over = costs.PriceOf(Purchase.Unit(id)) - standing;
                bool climbs = !ladder.IsResultOfAMerge(id)
                    && (!ladder.IsTargetOfAnEdge(id) || ladder.HasEdge(placement.Type.Id, id));

                if (over <= 0 || !climbs)
                {
                    continue;
                }

                long gold = (long)into.CooldownTicks * over;
                long damage = DamageOverRoute(map, into, placement.Column, placement.Row);

                if (damage * bestGold > bestDamage * gold)
                {
                    (bestKind, bestId, bestColumn, bestRow) =
                        (ActionKind.Upgrade, id, placement.Column, placement.Row);
                    (bestDamage, bestGold) = (damage, gold);
                }
            }
        }

        return (bestKind, bestId, bestColumn, bestRow);
    }

    /// <summary>
    /// The top of the score: the width of a row's damage roll -- twice its
    /// middle, and every candidate is doubled alike -- times the bodies one shot
    /// hits, times the route hexes it reaches from this cell.
    /// </summary>
    private static long DamageOverRoute(HexMap map, UnitType type, int column, int row) =>
        (long)(type.DamageMin + type.DamageMax) * type.Targets * Alone(map, type, column, row);

    /// <summary>How much of the route one of these reaches from this cell, with nothing else on the board.</summary>
    private static int Alone(HexMap map, UnitType type, int column, int row) =>
        Reached(map, Board.Empty.Place(type, column, row));

    /// <summary>How much of the route one of these reaches from the best cell on an empty board.</summary>
    private static int Widest(HexMap map, UnitType type)
    {
        (int column, int row) = Maximisers(map, Board.Empty, type)[0];

        return Reached(map, Board.Empty.Place(type, column, row));
    }

    /// <summary>
    /// How many of the route's hexes a board's towers reach between them, read
    /// off the coverage intervals a match resolves range through rather than
    /// recomputed here.
    /// </summary>
    private static int Reached(HexMap map, Board board)
    {
        TowerCoverage coverage = TowerCoverage.For(map, Rules, board.Layout());
        int reached = 0;

        for (int step = 0; step < map.Route.Count; step++)
        {
            for (int tower = 0; tower < coverage.TowerCount; tower++)
            {
                if (coverage.Covers(tower, Fix64.FromInt(step)))
                {
                    reached++;
                    break;
                }
            }
        }

        return reached;
    }

    /// <summary>
    /// A run played by the even-share bot, as the board each round opened on
    /// beside what that round built.
    /// </summary>
    /// <remarks>
    /// Long, and with death switched off, because the whole of the rule takes a
    /// while to show: the corridor swallows fourteen soldiers before the first
    /// phase runs out of route to cover, and the upgrades only start after that.
    /// </remarks>
    private static List<(Board Opening, IReadOnlyList<BuildAction> Actions)> Played()
    {
        Run run = TheBuild.Fresh(waves: Waves, fieldSize: FieldSize, deathEndsTheRun: false);
        var rounds = new List<(Board, IReadOnlyList<BuildAction>)>();

        while (!run.IsOver)
        {
            Board opening = run.Board;
            BuildPhase phase = EvenShareBot.Decide(run, Minion);

            rounds.Add((opening, phase.Actions));
            run.Advance(phase);
        }

        return rounds;
    }
}
