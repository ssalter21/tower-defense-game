using System;
using System.Collections.Generic;
using System.Linq;
using Sim;
using Xunit;

namespace Sim.Tests;

public class RoleTests
{
    private const string ALongCorridor = """
        S##################E
        ....................

        aaaaaaaaaaaaaaaaaaaa
        aaaaaaaaaaaaaaaaaaaa
        """;

    private const ulong Seed = 20261214UL;

    private const int Minion = 1;

    private const int Archer = 3;

    private const int Soldier = 11;

    private const int Sergeant = 15;

    private const int ShieldWall = 16;

    private const int Barbarian = 17;

    private const int Paladin = 20;

    private const int Templar = 21;

    private const int Cleric = 23;

    private const int Bishop = 24;

    private const int Druid = 28;

    private const int Elder = 29;

    private const int Overgrowth = 30;

    private const int SkeletonMage = 7;

    private const int SkeletonScout = 2;

    private const int Necromancer = 38;

    private const int BoneGolem = 39;

    private const int Abomination = 42;

    private const int Witch = 44;

    private const int Fiend = 45;

    private const int Shade = 46;

    private const int CursedVillager = 47;

    [Theory]
    [InlineData(Cleric, -10)]
    [InlineData(Bishop, -15)]
    public void A_cleric_hit_lowers_its_targets_armour_for_sixty_ticks_and_then_it_is_back(int tower, int magnitude)
    {
        (List<int> hits, List<int> carried) = Followed(tower, BoneGolem, creep => creep.ArmourMagnitude, 900);

        Assert.NotEmpty(hits);
        AssertLastsExactly(hits, carried, magnitude, 60);
        Assert.Contains(0, carried.Skip(hits[^1] + 61));
    }

    [Theory]
    [InlineData(Soldier, -10, 30)]
    [InlineData(Sergeant, -15, 30)]
    [InlineData(Druid, -10, 60)]
    [InlineData(Elder, -15, 60)]
    public void A_soldier_or_druid_hit_slows_its_target_and_the_slow_runs_out(int tower, int magnitude, int duration)
    {
        (List<int> hits, List<int> carried) = Followed(tower, BoneGolem, creep => creep.SpeedMagnitude, 1500);

        Assert.NotEmpty(hits);
        AssertLastsExactly(hits, carried, magnitude, duration);
        Assert.Contains(0, carried.Skip(hits[^1] + duration + 1));
    }

    [Fact]
    public void An_on_hit_effect_is_weaker_than_the_capstone_above_it()
    {
        UnitTypeTable types = TheMatch.Types();

        Assert.True(types.ById(ShieldWall).Bubble.Magnitude < types.ById(Sergeant).Bubble.Magnitude);
        Assert.True(types.ById(25).Bubble.Magnitude < types.ById(Bishop).Bubble.Magnitude);
        Assert.True(types.ById(Overgrowth).Bubble.RadiusMilliHex > types.ById(Elder).Bubble.RadiusMilliHex);
        Assert.Equal(0, types.ById(Cleric).Bubble.RadiusMilliHex);
        Assert.Equal(0, types.ById(Druid).Bubble.RadiusMilliHex);
        Assert.Equal(0, types.ById(Soldier).Bubble.RadiusMilliHex);
    }

    [Theory]
    [InlineData(Paladin, -10)]
    [InlineData(Templar, -15)]
    public void A_paladin_quickens_the_tower_beside_it_and_not_one_across_the_board(int paladin, int magnitude)
    {
        Match match = Built(
            "tower " + paladin + " 2 1\ntower " + Archer + " 3 1\ntower " + Archer + " 15 1",
            "order 0 " + Abomination + " 1 0");

        match.Advance(40);

        IReadOnlyList<TowerSnapshot> towers = match.PullSnapshot().Towers;

        Assert.Equal(magnitude, towers[0].CooldownMagnitude);
        Assert.Equal(magnitude, towers[1].CooldownMagnitude);
        Assert.Equal(0, towers[2].CooldownMagnitude);
    }

    [Fact]
    public void An_archer_beside_a_paladin_shoots_more_often_than_the_same_archer_alone()
    {
        int beside = FiredBy(2, "tower " + Paladin + " 2 1\ntower " + Archer + " 3 1", 600);
        int alone = FiredBy(1, "tower " + Archer + " 3 1", 600);

        Assert.True(beside > alone, "beside a paladin " + beside + " shots, alone " + alone);
    }

    [Fact]
    public void The_paladin_deals_less_than_the_barbarian_now()
    {
        UnitTypeTable types = TheMatch.Types();
        UnitType paladin = types.ById(Paladin);
        UnitType barbarian = types.ById(Barbarian);

        Assert.True(
            (paladin.DamageMin + paladin.DamageMax) * barbarian.CooldownTicks
            < (barbarian.DamageMin + barbarian.DamageMax) * paladin.CooldownTicks);
    }

    [Theory]
    [InlineData(Soldier)]
    [InlineData(ShieldWall)]
    [InlineData(Overgrowth)]
    [InlineData(Druid)]
    public void No_slow_lands_on_a_fiend(int tower)
    {
        (List<int> hits, List<int> carried) = Followed(tower, Fiend, creep => creep.SpeedMagnitude, 600);

        Assert.NotEmpty(hits);
        Assert.All(carried, magnitude => Assert.Equal(0, magnitude));

        (_, List<int> witch) = Followed(tower, Witch, creep => creep.SpeedMagnitude, 600);

        Assert.Contains(witch, magnitude => magnitude < 0);
    }

    [Fact]
    public void A_fiend_under_a_shield_wall_walks_exactly_as_far_as_one_nobody_is_guarding()
    {
        Match guarded = Built("tower " + ShieldWall + " 2 1", "order 0 " + Fiend + " 1 0");
        Match open = Built("tower " + Archer + " 18 1", "order 0 " + Fiend + " 1 0");

        guarded.Advance(200);
        open.Advance(200);

        Assert.Equal(
            open.PullSnapshot().Creeps.Single().DistanceAlongPath,
            guarded.PullSnapshot().Creeps.Single().DistanceAlongPath);
    }

    [Fact]
    public void A_haste_still_lands_on_a_fiend()
    {
        Match match = Built("tower " + Archer + " 18 1", "order 0 " + SkeletonMage + " 1 0\norder 0 " + Fiend + " 1 0");

        match.Advance(60);

        Assert.Equal(20, match.PullSnapshot().Creeps.Single(creep => creep.TypeId == Fiend).SpeedMagnitude);
    }

    [Fact]
    public void A_shade_is_not_taken_as_a_target_until_it_is_inside_the_narrowed_range()
    {
        UnitTypeTable types = TheMatch.Types();
        HexMap map = HexMap.Parse("roles map", ALongCorridor);
        TowerLayout layout = TowerLayout.Parse("roles defense", "tower " + Archer + " 12 1", types);

        Assert.Equal(65, types.ById(Shade).SightingPercent);

        TowerCoverage full = TowerCoverage.For(map, TheRuleset.Committed(), layout);
        TowerCoverage sighted = TowerCoverage.For(map, TheRuleset.Committed(), layout, types.ById(Shade).SightingPercent);

        int shadeAcquiredAt = FirstAcquired(Shade, out Fix64 shadeAt, out int shadeFirstCovered);
        int scoutAcquiredAt = FirstAcquired(SkeletonScout, out Fix64 scoutAt, out _);

        Assert.True(sighted.Covers(0, shadeAt));
        Assert.True(full.Covers(0, scoutAt));
        Assert.False(sighted.Covers(0, scoutAt));
        Assert.True(shadeAcquiredAt > shadeFirstCovered, "the shade was acquired the tick it entered full range");
        Assert.True(sighted.IntervalStart(0, 0) > full.IntervalStart(0, 0));
    }

    [Fact]
    public void Every_other_walker_is_sighted_at_the_whole_of_a_towers_range()
    {
        UnitTypeTable types = TheMatch.Types();

        Assert.Equal(
            new[] { Shade },
            types.Types.Where(row => row.SightingPercent != UnitTypeTable.OrdinarySightingPercent).Select(row => row.Id));

        Assert.Equal(
            new[] { Fiend },
            types.Types.Where(row => row.ImmuneToSlow).Select(row => row.Id));
    }

    [Fact]
    public void The_cursed_villager_is_the_slowest_body_on_the_road()
    {
        UnitTypeTable types = TheMatch.Types();
        UnitType villager = types.ById(CursedVillager);

        Assert.Equal(10, villager.SpeedMilliHexPerTick);
        Assert.True(villager.SpeedMilliHexPerTick < types.ById(Abomination).SpeedMilliHexPerTick);
        Assert.All(
            types.Types.Where(row => row.Role == UnitRole.Moving && row.Id != CursedVillager),
            row => Assert.True(row.SpeedMilliHexPerTick > villager.SpeedMilliHexPerTick, row.Label));
        Assert.True(villager.Becomes!.SpeedMilliHexPerTick > villager.SpeedMilliHexPerTick * 4);
    }

    [Fact]
    public void The_necromancer_raises_and_grants_no_shield()
    {
        UnitTypeTable types = TheMatch.Types();
        UnitType necromancer = types.ById(Necromancer);

        Assert.False(necromancer.Bubble.Present);
        Assert.Equal(Minion, necromancer.Raises?.Id);
        Assert.Equal(21, necromancer.Cost);
        Assert.DoesNotContain(types.Types, row => row.Bubble.Payload == BubblePayload.Shield);

        Match match = new(
            TheMatch.Map(),
            TheRuleset.Committed(),
            TheMatch.Layout(types),
            WaveScript.Parse("one necromancer", "order 0 " + Necromancer + " 1 0", types),
            TheMatch.Seed);
        var log = new TheMatch.EventLog();

        while (!match.IsFinished)
        {
            log.EnteringTick(match.Tick + 1);
            match.Advance(1, log);

            Assert.All(match.PullSnapshot().Creeps, creep => Assert.Equal(0, creep.Shield));
        }

        Assert.True(log.CountOf("raised") > 0);
        Assert.Equal(0, log.CountOf("aura"));
    }

    [Fact]
    public void A_druid_deals_pierce()
    {
        UnitTypeTable types = TheMatch.Types();
        Ruleset rules = TheRuleset.Committed();
        UnitType druid = types.ById(Druid);

        Assert.All(new[] { Druid, Elder, Overgrowth }, id => Assert.Equal(AttackType.Pierce, types.ById(id).AttackType));

        TheMatch.EventLog log = TheMatch.Watched(Built("tower " + Druid + " 2 1", "order 0 " + Minion + " 1 0"), 300);
        int landed = log.Amounts[log.IndicesOf("damaged")[0]];
        int roll = new Pcg32(Seed).NextInRange(druid.DamageMin, druid.DamageMax + 1);

        Assert.Equal(DamageModel.Dealt(rules, roll, 0, AttackType.Pierce, ArmourType.Armoured, 0), landed);
        Assert.NotEqual(DamageModel.Dealt(rules, roll, 0, AttackType.Magic, ArmourType.Armoured, 0), landed);
    }

    private static Match Built(string defense, string wave)
    {
        UnitTypeTable types = TheMatch.Types();

        return new Match(
            HexMap.Parse("roles map", ALongCorridor),
            TheRuleset.Committed(),
            TowerLayout.Parse("roles defense", defense, types),
            WaveScript.Parse("roles wave", wave, types),
            Seed);
    }

    private static (List<int> Hits, List<int> Carried) Followed(
        int tower,
        int creepType,
        Func<CreepSnapshot, int> read,
        int ticks)
    {
        Match match = Built("tower " + tower + " 2 1", "order 0 " + creepType + " 1 0");
        var log = new TheMatch.EventLog();
        var hits = new List<int>();
        var carried = new List<int> { 0 };
        int creepId = match.PullSnapshot().Creeps.Single().Id;

        for (int tick = 1; tick <= ticks && !match.IsFinished; tick++)
        {
            int before = log.Count;

            log.EnteringTick(tick);
            match.Advance(1, log);

            for (int index = before; index < log.Count; index++)
            {
                if (log.Kinds[index] == "damaged" && log.Subjects[index] == creepId)
                {
                    hits.Add(tick);
                }
            }

            CreepSnapshot[] body = match.PullSnapshot().Creeps.Where(creep => creep.Id == creepId).ToArray();

            if (body.Length == 0 || body[0].State != CreepState.Walking)
            {
                break;
            }

            carried.Add(read(body[0]));
        }

        return (hits, carried);
    }

    private static void AssertLastsExactly(List<int> hits, List<int> carried, int magnitude, int duration)
    {
        for (int tick = 1; tick < carried.Count; tick++)
        {
            bool inForce = hits.Any(hit => hit <= tick && tick <= hit + duration);

            Assert.True(
                carried[tick] == (inForce ? magnitude : 0),
                "tick " + tick + " carried " + carried[tick] + " where " + (inForce ? magnitude : 0) + " was due");
        }
    }

    private static int FiredBy(int towerId, string defense, int ticks)
    {
        TheMatch.EventLog log = TheMatch.Watched(Built(defense, "order 0 " + Abomination + " 1 0"), ticks);

        return log.IndicesOf("fired").Count(index => log.Subjects[index] == towerId);
    }

    private static int FirstAcquired(int creepType, out Fix64 distance, out int firstCovered)
    {
        UnitTypeTable types = TheMatch.Types();
        Match match = Built("tower " + Archer + " 12 1", "order 0 " + creepType + " 1 0");
        TowerCoverage full = match.Coverage;

        firstCovered = -1;
        distance = Fix64.Zero;

        while (!match.IsFinished)
        {
            match.Advance(1);

            Snapshot after = match.PullSnapshot();

            if (firstCovered < 0 && full.Covers(0, after.Creeps.Single().DistanceAlongPath))
            {
                firstCovered = match.Tick;
            }

            if (after.Towers[0].TargetId != 0)
            {
                distance = after.Creeps.Single().DistanceAlongPath;
                return match.Tick;
            }
        }

        throw new InvalidOperationException(types.ById(creepType).Label + " was never acquired");
    }
}
