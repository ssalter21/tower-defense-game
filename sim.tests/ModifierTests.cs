namespace Sim.Tests;

public class ModifierTests
{
    private const int Archer = 3;

    private const int Minion = 1;

    private const int Column = 0;

    private const int Row = 0;

    private const string Header = "layout 1\n";

    [Fact]
    public void The_committed_table_holds_seven_rows_three_for_each_side_and_a_forecast()
    {
        ModifierTable modifiers = TheModifiers.Committed();

        Assert.Equal(7, modifiers.Count);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7 }, modifiers.Rows.Select(row => row.Id));
        Assert.Equal(3, modifiers.Rows.Count(row => row.Kind == ModifierKind.Towers));
        Assert.Equal(2, modifiers.Rows.Count(row => row.Kind == ModifierKind.Creeps));
        Assert.Equal(ModifiedRule.Bonus, modifiers.ById(TheModifiers.LeakBonus).Rule);
        Assert.True(modifiers.ById(TheModifiers.Forecast).IsForecast);
        Assert.Equal(20, modifiers.ById(TheModifiers.PierceDamage).Percent);
        Assert.Equal((int)AttackType.Pierce, modifiers.ById(TheModifiers.PierceDamage).Set);
        Assert.Equal(-15, modifiers.ById(TheModifiers.ImpactSpeed).Percent);
    }

    [Theory]
    [InlineData("towers 1 a pierce damage 20\n", "layout")]
    [InlineData(Header + "towers 1 a pierce health 20\n", "do not use")]
    [InlineData(Header + "creeps 1 a swift damage 20\n", "do not use")]
    [InlineData(Header + "towers 1 a pierce damage 0\n", "by 0%")]
    [InlineData(Header + "towers 1 a pierce damage 101\n", "percentage")]
    [InlineData(Header + "towers 1 a pierce damage -51\n", "percentage")]
    [InlineData(Header + "towers 2 a pierce damage 10\ntowers 2 b magic damage 10\n", "ascend strictly")]
    [InlineData(Header + "towers 1 Sharp pierce damage 10\n", "lowercase")]
    [InlineData(Header + "towers 1 a swift damage 10\n", "the set")]
    [InlineData(Header + "purse 1 a health 10\n", "the purse number")]
    [InlineData(Header + "purse 1 a none 10\n", "changes no purse number")]
    [InlineData(Header + "forecast 1 a 3\n", "forecast")]
    [InlineData(Header + "relic 1 a\n", "relic")]
    [InlineData(Header + "layout 1\n", "second")]
    public void A_table_that_says_something_unreadable_is_refused_naming_it(string text, string expected)
    {
        ContentException thrown = Assert.Throws<ContentException>(() => ModifierTable.Parse(text));

        Assert.Contains(expected, thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_table_folds_into_the_roster_hash_once_and_an_empty_one_folds_nothing()
    {
        UnitTypeTable roster = TheMatch.Types();
        UnitTypeTable folded = roster.WithModifiers(TheModifiers.Committed());

        Assert.NotEqual(roster.ContentHash, folded.ContentHash);
        Assert.Same(roster, roster.WithModifiers(ModifierTable.Parse(Header)));
        Assert.Same(folded.Modifiers, folded.WithLadder(TheLadder.Committed(roster)).Modifiers);
        Assert.Throws<SimulationException>(() => folded.WithModifiers(TheModifiers.Committed()));
        Assert.NotEqual(
            folded.ContentHash,
            roster.WithModifiers(ModifierTable.Parse(TheModifiers.CommittedText().Replace("bonus                40", "bonus                45"))).ContentHash);
    }

    [Fact]
    public void An_offer_is_three_rows_drawn_from_the_seed_and_the_round_at_rounds_two_five_and_eight_only()
    {
        ModifierTable modifiers = TheModifiers.Committed();

        for (ulong seed = 1; seed <= 40; seed++)
        {
            var shown = new List<int>();

            for (int round = 1; round <= Run.DefaultWaves; round++)
            {
                IReadOnlyList<int> offer = modifiers.OfferAt(seed, round);

                if (!ModifierTable.IsOfferRound(round))
                {
                    Assert.Empty(offer);
                    continue;
                }

                Assert.Equal(ModifierTable.OfferSize, offer.Distinct().Count());
                Assert.Equal(offer, modifiers.OfferAt(seed, round));
                Assert.Equal(offer.OrderBy(id => id), offer);

                if (round == 5)
                {
                    Assert.Empty(offer.Intersect(shown));
                }

                if (round == 8)
                {
                    Assert.Contains(modifiers.Rows.Select(row => row.Id).Except(shown).Single(), offer);
                }

                shown.AddRange(offer);
            }
        }

        Assert.Contains(
            Enumerable.Range(2, 30),
            seed => !modifiers.OfferAt((ulong)seed, 2).SequenceEqual(modifiers.OfferAt(1, 2)));
    }

    [Fact]
    public void Every_player_of_one_seed_is_offered_the_same_three_whatever_field_they_meet()
    {
        Run one = TheModifiers.Fresh(TheRun.Seed, fieldSize: 1);
        Run other = TheModifiers.Fresh(TheRun.Seed, fieldSize: 4, waves: 9);

        foreach (int round in ModifierTable.OfferRounds)
        {
            Assert.Equal(one.OfferAt(round), other.OfferAt(round));
        }

        one.Advance(BuildPhase.Of());
        Assert.Equal(other.OfferAt(2), one.Offer);
        Assert.Empty(other.Offer);
    }

    [Fact]
    public void A_pick_on_a_round_with_no_offer_is_refused_and_moves_nothing()
    {
        Run run = TheModifiers.Fresh(TheRun.Seed);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of().Picking(run.OfferAt(2)[0])));

        Assert.Contains("round 1 has no offer", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(0, run.Round);
        Assert.Empty(run.Picks);
    }

    [Fact]
    public void A_pick_of_a_row_the_offer_does_not_hold_is_refused()
    {
        Run run = TheModifiers.Fresh(TheRun.Seed);
        int absent = run.Modifiers.Rows.Select(row => row.Id).Except(run.OfferAt(2)).First();

        run.Advance(BuildPhase.Of());

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of().Picking(absent)));

        Assert.Contains("not in its offer", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(1, run.Round);
    }

    [Fact]
    public void Two_picks_in_one_build_phase_are_refused()
    {
        Run run = TheModifiers.Fresh(TheRun.Seed);
        IReadOnlyList<int> offer = run.OfferAt(2);

        run.Advance(BuildPhase.Of());

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of().Picking(offer[0]).Picking(offer[1])));

        Assert.Contains("taken once", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_row_already_held_is_refused_when_a_later_offer_shows_it_again()
    {
        ModifierTable modifiers = TheModifiers.Committed();
        ulong seed = 1;
        int again = 0;

        for (; again == 0; seed++)
        {
            again = modifiers.OfferAt(seed, 2).Intersect(modifiers.OfferAt(seed, 8)).FirstOrDefault();
        }

        Run run = TheModifiers.Fresh(seed - 1);

        run.Advance(BuildPhase.Of());
        run.Advance(BuildPhase.Of().Picking(again));

        for (int round = 3; round < 8; round++)
        {
            run.Advance(BuildPhase.Of());
        }

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of().Picking(again)));

        Assert.Contains("already holds", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Picking_nothing_forfeits_the_offer_and_the_run_plays_as_it_would_have()
    {
        Run picking = TheModifiers.Fresh(TheRun.Seed);
        Run plain = TheModifiers.Fresh(TheRun.Seed);

        for (int round = 1; round <= 4; round++)
        {
            picking.Advance(BuildPhase.Of());
            plain.Advance(BuildPhase.Of());
        }

        Assert.Empty(picking.Picks);
        Assert.Empty(picking.OfferAt(4));
        Assert.Equal(plain.Outcome.Rounds, picking.Outcome.Rounds);
    }

    [Fact]
    public void A_tower_pick_lands_on_its_holders_towers_and_not_on_an_opponents()
    {
        Run run = TheModifiers.Fresh(TheModifiers.SeedOffering(2, TheModifiers.PierceDamage));
        UnitType archer = run.Types.ById(Archer);

        run.Advance(BuildPhase.Of().With(BuildAction.Of(ActionKind.Place, Archer, Column, Row)));
        run.Advance(BuildPhase.Of().Picking(TheModifiers.PierceDamage));

        UnitType mine = run.MatchAt(1, 0, attacking: false).Layout.Towers.Single(tower => tower.Type.Id == Archer).Type;

        Assert.Equal(new[] { TheModifiers.PierceDamage }, run.Picks);
        Assert.Equal(archer.DamageMin * 120 / 100, mine.DamageMin);
        Assert.Equal(archer.DamageMax * 120 / 100, mine.DamageMax);
        Assert.Equal(archer.RangeMilliHex, mine.RangeMilliHex);
        Assert.Equal(mine.DamageMax, run.TypesInForce.ById(Archer).DamageMax);
        Assert.Equal(archer.DamageMax, run.Types.ById(Archer).DamageMax);
        Assert.Equal(archer.DamageMax, run.MatchAt(0, 0, attacking: false).Layout.Towers.Single().Type.DamageMax);

        Assert.All(
            run.MatchAt(1, 0, attacking: true).Layout.Towers,
            tower => Assert.Equal(run.Types.ById(tower.Type.Id).DamageMax, tower.Type.DamageMax));
        Assert.All(
            run.MatchAt(1, 0, attacking: false).Wave.Orders,
            order => Assert.Equal(run.Types.ById(order.TypeId).MaxHp, order.Type.MaxHp));
    }

    [Fact]
    public void A_creep_pick_lands_on_its_holders_wave_and_not_on_an_opponents()
    {
        Run run = TheModifiers.Fresh(TheModifiers.SeedOffering(2, TheModifiers.ArmouredHealth));
        UnitType minion = run.Types.ById(Minion);

        run.Advance(BuildPhase.Of());
        run.Advance(BuildPhase.Of(WaveSlot.Of(Minion, 2)).Picking(TheModifiers.ArmouredHealth));

        Match attacking = run.MatchAt(1, 0, attacking: true);
        UnitType sent = attacking.Wave.Orders.Single(order => order.TypeId == Minion).Type;

        Assert.Equal(ArmourType.Armoured, minion.ArmourType);
        Assert.Equal(minion.MaxHp * 120 / 100, sent.MaxHp);
        Assert.Equal(minion.SpeedMilliHexPerTick, sent.SpeedMilliHexPerTick);
        Assert.All(
            attacking.Layout.Towers,
            tower => Assert.Equal(run.Types.ById(tower.Type.Id).DamageMax, tower.Type.DamageMax));
        Assert.All(
            run.MatchAt(1, 0, attacking: false).Wave.Orders,
            order => Assert.Equal(run.Types.ById(order.TypeId).MaxHp, order.Type.MaxHp));
    }

    [Fact]
    public void Each_side_of_one_pairing_is_read_under_its_own_picks()
    {
        UnitTypeTable types = TheModifiers.Types();
        TowerLayout wall = TheMatch.Layout(types);
        WaveScript wave = TheRun.FieldWave(types);
        RoundOrders defender = RoundOrders.Of(wall, wave, new[] { TheModifiers.MagicRange }, types);
        RoundOrders sender = RoundOrders.Of(wall, wave, new[] { TheModifiers.SwiftSpeed }, types);

        Assert.All(defender.FieldedDefense.Towers, tower => Assert.Equal(
            tower.Type.AttackType == AttackType.Magic
                ? types.ById(tower.Type.Id).RangeMilliHex * 120 / 100
                : types.ById(tower.Type.Id).RangeMilliHex,
            tower.Type.RangeMilliHex));
        Assert.All(defender.FieldedWave.Orders, order => Assert.Equal(
            types.ById(order.TypeId).SpeedMilliHexPerTick, order.Type.SpeedMilliHexPerTick));
        Assert.All(sender.FieldedWave.Orders, order => Assert.Equal(
            order.Type.ArmourType == ArmourType.Swift
                ? types.ById(order.TypeId).SpeedMilliHexPerTick * 115 / 100
                : types.ById(order.TypeId).SpeedMilliHexPerTick,
            order.Type.SpeedMilliHexPerTick));
        Assert.All(sender.FieldedDefense.Towers, tower => Assert.Equal(
            types.ById(tower.Type.Id).RangeMilliHex, tower.Type.RangeMilliHex));
    }

    [Fact]
    public void An_effective_table_keeps_every_link_inside_itself()
    {
        UnitTypeTable types = TheModifiers.Types();
        UnitTypeTable under = types.Under(new[] { TheModifiers.ArmouredHealth });

        Assert.Equal(types.Count, under.Count);
        Assert.Equal(types.ContentHash, under.ContentHash);

        for (int index = 0; index < under.Count; index++)
        {
            UnitType row = under.Types[index];

            if (row.Becomes is UnitType next)
            {
                Assert.Same(under.ById(next.Id), next);
            }

            if (row.Raises is UnitType raised)
            {
                Assert.Same(under.ById(raised.Id), raised);
            }
        }
    }

    [Fact]
    public void No_picks_and_picks_that_touch_no_row_leave_every_row_and_every_half_as_it_was()
    {
        UnitTypeTable types = TheModifiers.Types();
        TowerLayout wall = TheMatch.Layout(types);
        WaveScript wave = TheRun.FieldWave(types);

        Assert.Same(types, types.Under(Array.Empty<int>()));
        Assert.Same(types, types.Under(new[] { TheModifiers.LeakBonus, TheModifiers.Forecast }));

        RoundOrders plain = RoundOrders.Of(wall, wave, Array.Empty<int>(), types);
        RoundOrders purse = RoundOrders.Of(wall, wave, new[] { TheModifiers.LeakBonus }, types);

        Assert.Same(wall, plain.FieldedDefense);
        Assert.Same(wave, plain.FieldedWave);
        Assert.Same(wall, purse.FieldedDefense);
        Assert.Same(wave, purse.FieldedWave);
    }

    [Fact]
    public void A_purse_pick_changes_its_holders_purse_arithmetic_and_no_price()
    {
        Run run = TheModifiers.Fresh(TheModifiers.SeedOffering(2, TheModifiers.LeakBonus));
        Ruleset rules = TheRuleset.Committed();

        run.Advance(BuildPhase.Of());

        CostTable before = run.Costs;

        run.Advance(BuildPhase.Of().Picking(TheModifiers.LeakBonus));

        Assert.Equal(rules.BonusPercentOfLeakCost * 140 / 100, run.RulesInForce.BonusPercentOfLeakCost);
        Assert.Equal(rules.BonusPercentOfLeakCost, run.Rules.BonusPercentOfLeakCost);
        Assert.Equal(rules.IncomeBasePerWave, run.RulesInForce.IncomeBasePerWave);
        Assert.Same(before, run.Costs);
    }

    [Fact]
    public void A_purse_pick_pays_its_holder_more_for_the_same_leak()
    {
        ulong seed = TheModifiers.SeedOffering(2, TheModifiers.LeakBonus);
        Run picking = TheModifiers.Fresh(seed, fieldSize: 4);
        Run plain = TheModifiers.Fresh(seed, fieldSize: 4);

        picking.Advance(BuildPhase.Of());
        plain.Advance(BuildPhase.Of());

        int bodies = picking.Purse.Gold / picking.Costs.PriceOf(Purchase.Unit(Minion));
        RoundReport picked = picking.Advance(BuildPhase.Of(WaveSlot.Of(Minion, bodies)).Picking(TheModifiers.LeakBonus));
        RoundReport unpicked = plain.Advance(BuildPhase.Of(WaveSlot.Of(Minion, bodies)));

        Assert.Equal(unpicked.Outcome, picked.Outcome);
        Assert.True(picked.Outcome.LeakCostDealt > 0, "The wave got nothing past, so no bonus was paid either way.");
        Assert.True(picked.Payment.Purse.Gold > unpicked.Payment.Purse.Gold);
    }

    [Fact]
    public void A_forecast_pick_is_held_and_changes_no_number()
    {
        Run run = TheModifiers.Fresh(TheModifiers.SeedOffering(2, TheModifiers.Forecast));

        run.Advance(BuildPhase.Of());
        Assert.Equal(0, run.ForecastsHeld);

        run.Advance(BuildPhase.Of().Picking(TheModifiers.Forecast));

        Assert.Equal(1, run.ForecastsHeld);
        Assert.Same(run.Types, run.TypesInForce);
        Assert.Equal(run.Rules.ContentHash, run.RulesInForce.ContentHash);
    }

    [Fact]
    public void A_stored_round_carries_its_owners_picks_and_reads_back_to_the_same_fielded_halves()
    {
        Run run = TheModifiers.Fresh(TheModifiers.SeedOffering(2, TheModifiers.PierceDamage));

        run.Advance(BuildPhase.Of(WaveSlot.Of(Minion, 1)).With(BuildAction.Of(ActionKind.Place, Archer, Column, Row)));
        run.Advance(BuildPhase.Of(WaveSlot.Of(Minion, 1)).Picking(TheModifiers.PierceDamage));

        IReadOnlyList<StorableRound> stored = RecordedRun.Of(run, run.Map, run.Types);
        RoundRecord first = RoundRecord.FromBytes("first", stored[0].Bytes);
        RoundRecord second = RoundRecord.FromBytes("second", stored[1].Bytes);
        RoundOrders read = second.ToOrders(run.Types, run.Map);

        Assert.Empty(first.Picks);
        Assert.Equal(new[] { TheModifiers.PierceDamage }, second.Picks);
        Assert.Equal(run.Sent[1].Picks, read.Picks);
        Assert.Equal(
            run.Sent[1].FieldedDefense.Towers.Select(tower => tower.Type.DamageMax),
            read.FieldedDefense.Towers.Select(tower => tower.Type.DamageMax));
        Assert.NotEqual(
            read.Defense.Towers.Select(tower => tower.Type.DamageMax),
            read.FieldedDefense.Towers.Select(tower => tower.Type.DamageMax));
    }

    [Fact]
    public void A_stored_round_naming_a_modifier_the_content_lacks_is_refused_as_a_record()
    {
        UnitTypeTable types = TheModifiers.Types();
        byte[] bytes = RoundRecord.Of(
            TheMatch.Map(),
            TheMatch.Layout(types),
            TheRun.FieldWave(types),
            types,
            2,
            GhostRecord.NoMapHandle,
            new[] { 99 },
            Array.Empty<TimedOrder>()).ToBytes();

        RecordException thrown = Assert.Throws<RecordException>(
            () => RoundRecord.FromBytes("unknown", bytes).ToOrders(types, TheMatch.Map()));

        Assert.Contains("No modifier has id 99", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stored_run_with_picks_replays_to_the_same_rounds_and_picks()
    {
        ulong seed = TheModifiers.SeedOffering(2, TheModifiers.PierceDamage);
        Run played = TheModifiers.Fresh(seed);
        var commands = new List<RecordCommand>
        {
            RecordCommand.Of(1, BuildPhase.Of(WaveSlot.Of(Minion, 2)).With(BuildAction.Of(ActionKind.Place, Archer, Column, Row))),
            RecordCommand.Of(2, BuildPhase.Of(WaveSlot.Of(Minion, 2)).Picking(TheModifiers.PierceDamage)),
            RecordCommand.Of(3, BuildPhase.Of(WaveSlot.Of(Minion, 2))),
        };

        foreach (RecordCommand command in commands)
        {
            played.Advance(command.ToPhase());
        }

        CommandStream stream = CommandStream.FromBytes(CommandStream.Of(played, commands).ToBytes());
        Run replayed = TheModifiers.Fresh(seed);
        IReadOnlyList<RoundReport> reports = stream.Replay(replayed);

        Assert.Equal(3, reports.Count);
        Assert.Equal(played.Outcome.Rounds, replayed.Outcome.Rounds);
        Assert.Equal(played.Picks, replayed.Picks);
        Assert.Equal(played.Purse.Gold, replayed.Purse.Gold);
    }

    [Fact]
    public void A_stored_stream_picking_off_its_offer_is_refused_before_a_round_is_played()
    {
        Run run = TheModifiers.Fresh(TheRun.Seed);
        int absent = run.Modifiers.Rows.Select(row => row.Id).Except(run.OfferAt(2)).First();
        var commands = new List<RecordCommand>
        {
            RecordCommand.Of(1, BuildPhase.Of()),
            RecordCommand.Of(2, BuildPhase.Of().Picking(absent)),
        };
        CommandStream stream = CommandStream.FromBytes(CommandStream.Of(run, commands).ToBytes());

        Assert.Throws<SimulationException>(() => stream.Replay(run));
        Assert.Equal(0, run.Round);
    }

    [Fact]
    public void A_lobby_player_s_pick_is_stored_in_the_folder_and_lands_in_every_other_player_s_match()
    {
        ulong seed = TheModifiers.SeedOffering(2, TheModifiers.PierceDamage);
        var folder = new TheLobby();
        var ann = new Lobby(TheModifiers.Fresh(seed, waves: 3), "ann");
        var bob = new Lobby(TheModifiers.Fresh(seed, waves: 3), "bob");
        BuildPhase walled = BuildPhase.Of(WaveSlot.Of(Minion, 1)).With(BuildAction.Of(ActionKind.Place, Archer, 6, 2));
        UnitType archer = ann.Run.Types.ById(Archer);

        Assert.Equal(ann.Run.OfferAt(2), bob.Run.OfferAt(2));

        folder.PlayStage(_ => walled, ann, bob);
        folder.PlayStage(
            lobby => lobby == ann
                ? BuildPhase.Of(WaveSlot.Of(Minion, 1)).Picking(TheModifiers.PierceDamage)
                : BuildPhase.Of(WaveSlot.Of(Minion, 1)),
            ann,
            bob);

        Assert.Equal(new[] { TheModifiers.PierceDamage }, ann.Run.Picks);
        Assert.Empty(bob.Run.Picks);
        Assert.Equal(
            archer.DamageMax * 120 / 100,
            bob.Run.MatchAt(1, 0, attacking: true).Layout.Towers.Single().Type.DamageMax);
        Assert.Equal(
            archer.DamageMax,
            ann.Run.MatchAt(1, 0, attacking: true).Layout.Towers.Single().Type.DamageMax);
        Assert.Equal(
            archer.DamageMax * 120 / 100,
            ann.Run.MatchAt(1, 0, attacking: false).Layout.Towers.Single().Type.DamageMax);
    }

    [Fact]
    public void A_review_of_a_round_tallies_its_towers_under_the_picks_they_stood_under()
    {
        Run run = TheModifiers.Fresh(TheModifiers.SeedOffering(2, TheModifiers.PierceDamage));
        UnitType archer = run.Types.ById(Archer);

        run.Advance(BuildPhase.Of().With(BuildAction.Of(ActionKind.Place, Archer, Column, Row)));
        run.Advance(BuildPhase.Of().Picking(TheModifiers.PierceDamage));

        Assert.Equal(archer.DamageMax, RoundReview.Of(run, 0).Towers.Single().Type.DamageMax);
        Assert.Equal(archer.DamageMax * 120 / 100, RoundReview.Of(run, 1).Towers.Single().Type.DamageMax);
    }

    [Fact]
    public void A_run_on_content_with_no_modifier_table_has_no_offer_to_pick_from()
    {
        Run run = TheBuild.Fresh();

        run.Advance(BuildPhase.Of());

        Assert.Empty(run.Offer);

        SimulationException thrown = Assert.Throws<SimulationException>(
            () => run.Advance(BuildPhase.Of().Picking(1)));

        Assert.Contains("no modifier table", thrown.Message, StringComparison.Ordinal);
    }
}

public class ModifierCommandLineTests
{
    [Fact]
    public void The_modifiers_verb_prints_the_table_and_a_seeds_three_offers()
    {
        ModifierTable modifiers = TheModifiers.Committed();
        ulong seed = TheCommandLine.RunSeed;

        CommandLineResult printed = TheCommandLine.Invoke(
            "modifiers",
            "--modifiers", RepoLayout.ModifiersFile,
            "--seed", seed.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Succeeded();

        Assert.Contains("1 pierce-damage: +20% damage on pierce towers", printed.Output, StringComparison.Ordinal);
        Assert.Contains("7 forecast: one forecast for the rest of the run", printed.Output, StringComparison.Ordinal);

        foreach (int round in ModifierTable.OfferRounds)
        {
            Assert.Contains(
                "offer at round " + round + ": "
                + string.Join(", ", modifiers.OfferAt(seed, round).Select(id => modifiers.ById(id).Label)),
                printed.Output,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_script_that_picks_from_its_offer_records_and_replays_through_the_command_line()
    {
        ulong seed = TheModifiers.SeedOffering(2, TheModifiers.PierceDamage);
        string scratch = TheCommandLine.Scratch("record-run-pick");
        string script = Path.Combine(scratch, "commands.txt");
        string written = Path.Combine(scratch, "run.commands");
        string text = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);

        File.WriteAllText(script, "build 1 0 0\nplace 1 3 6 2\nbuild 2 0 0\npick 2 1\n");

        TheCommandLine.Invoke(
            new[] { "record-run", "--script", script, "--seed", text, "--out", written }
                .Concat(TheCommandLine.RunContent))
            .Succeeded();

        CommandStream recorded = CommandStream.FromBytes(File.ReadAllBytes(written));

        Assert.Equal(new[] { TheModifiers.PierceDamage }, recorded.Commands[1].Picks);

        CommandLineResult played = TheCommandLine.Invoke(
            new[] { "play-run", "--commands", written }.Concat(TheCommandLine.RunContent))
            .Succeeded();

        Assert.Contains("wave 2: empty, picks 1   ->   ", played.Output, StringComparison.Ordinal);
    }
}
