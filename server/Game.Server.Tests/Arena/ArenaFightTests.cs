using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Battles;
using Game.Server.Tests.Battles;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Server.Tests.Arena;

/// <summary>What goes into the sim, without a server.</summary>
public sealed class ArenaFightTests
{
    private static readonly Game.Config.GameConfig Config = BattleSamples.Load(BattleSamples.Content);

    private static readonly BattleUnit[] Mine = [ArenaServer.Unit("u_ace", 60_000, 20_000, 3_000, 0), ArenaServer.Unit("u_mate", 50_000, 16_000, 2_000, 1)];

    private static readonly BattleUnit[] Theirs = [Worn(ArenaServer.Unit("u_three", 70_000, 9_000, 1_000, 0)), ArenaServer.Unit("u_four", 80_000, 8_000, 900, 1)];

    [Fact]
    public void TheOthersStandOnTheOtherSide()
    {
        var fight = Begin();
        var width = fight.Rules.Movement.FieldWidthMilli;
        var enemies = Assert.Single(fight.Setup.Waves).Enemies;
        Assert.Equal([(70_000, 9_000, 1_000), (80_000, 8_000, 900)], enemies.Select(unit => ((int)unit.Unit.MaxHealth, (int)unit.Unit.Attack, (int)unit.Unit.Defense)));
        // Places as for the players, seen from the other end.
        Assert.Equal(fight.Setup.Players.Select(unit => (width - unit.StartX, unit.StartY)), enemies.Select(unit => (unit.StartX, unit.StartY)));
        Assert.All(enemies, unit => Assert.True(unit.StartX > width / 2));
    }

    /// <summary>T-070. The same as for the attackers: every action where it was, the own settings, "Boss only" as On.</summary>
    [Fact]
    public void TheirSettingsAreTheirs()
    {
        BattleUnit[] theirs = [Worn(ArenaServer.Unit("u_three", 70_000, 9_000, 1_000, 0)), ArenaServer.Unit("u_four", 80_000, 8_000, 900, 1)];
        theirs[0].Items = ["eq_sword", "eq_shield", "eq_sword"];
        theirs[0].Auto = new() { Arts = 2, Modes = [(int)AutoMode.Off, (int)AutoMode.BossOnly], Rules = [new() { Condition = (int)AutoCondition.OwnHealthUnder, Value = 3_000, Action = (int)ActionSlot.Equip3 }] };
        var fight = Begin(mine: theirs, theirs: theirs);
        var wave = Assert.Single(fight.Setup.Waves);
        Assert.True(wave.IsTeam);
        Assert.Equal([AutoMode.Off, AutoMode.On, AutoMode.On, AutoMode.On, AutoMode.On], wave.Enemies[0].Auto.Modes);
        Assert.Equal(Sim.AutoArts.SuperArts, wave.Enemies[0].Auto.Arts);
        Assert.Equal(new AutoRule { Condition = AutoCondition.OwnHealthUnder, Value = 3_000, Action = ActionSlot.Equip3 }, Assert.Single(wave.Enemies[0].Auto.Rules));
        Assert.Contains(wave.Enemies[0].Unit.Actions, action => action.Slot == ActionSlot.Equip3);
        foreach (var (mine, other) in fight.Setup.Players.Zip(wave.Enemies))
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize((mine.Unit, mine.Auto, mine.ContentBp)), System.Text.Json.JsonSerializer.Serialize((other.Unit, other.Auto, other.ContentBp)));
        Assert.DoesNotContain(ActionSlot.EnemySkill2, fight.Rules.Damage.ArtsDamageUpSlots);
    }

    /// <summary>A fight from before T-070 goes on as it began: its defenders are enemies of the sim, which use the skill and three more slots, and nothing else. The copy in it has no modes.</summary>
    [Fact]
    public void OldDefendersAreEnemies()
    {
        static Beginning Begin(BattleUnit[]? mine = null, BattleUnit[]? theirs = null) => ArenaFight.Begin(Config, mine ?? Mine, theirs ?? Theirs, 6_100, 8_300, 7);
        Assert.False(Begin().Setup.Waves[0].IsTeam);
        var enemies = Begin().Setup.Waves[0].Enemies;
        Assert.Equal([ActionSlot.Basic, ActionSlot.Skill, ActionSlot.EnemySkill2, ActionSlot.EnemySkill3], enemies[0].Unit.Actions.Select(action => action.Slot).Order());
        Assert.Equal([ActionSlot.Basic, ActionSlot.Skill, ActionSlot.EnemySkill2], enemies[1].Unit.Actions.Select(action => action.Slot).Order());
        // u_three has set true_arts, u_four nothing: then those of a new unit.
        var made = SetupFromConfig.Make(Config, "st_rats", [.. Theirs.Select(Fighters.ToSim)]).Players;
        Same(Of(made[0], ActionSlot.TrueArts) with { Slot = ActionSlot.EnemySkill2 }, Of(enemies[0], ActionSlot.EnemySkill2));
        Assert.True(Of(enemies[0], ActionSlot.EnemySkill2).GaugeCostMilli > 0);
        Same(Of(made[0], ActionSlot.Equip2) with { Slot = ActionSlot.EnemySkill3 }, Of(enemies[0], ActionSlot.EnemySkill3));
        Assert.Contains(ActionSlot.EnemySkill2, Begin().Rules.Damage.ArtsDamageUpSlots);

        // And they do use them. Orbs do not drop for them, so for Arts something of their own has to fill the gauge. Here the test does.
        var battle = Begin(mine: [ArenaServer.Unit("u_ace", 90_000_000, 5_000, 3_000, 0)], theirs: [Theirs[0], ArenaServer.Unit("u_four", 90_000_000, 8_000, 900, 1)]).Create();
        battle.State.Units[1].Gauge.Milli = 200_000;
        var used = new HashSet<int>();
        while (battle.State.Outcome == BattleOutcome.Running && battle.State.Tick < 6_000)
        {
            battle.Step([]);
            for (var i = 0; i < battle.Events.Count; i++)
                if (battle.Events[i] is { Type: BattleEventType.ActionStarted } start && start.Source >= battle.State.PlayerCount) used.Add(start.Kind);
        }
        Assert.Superset(new HashSet<int> { (int)ActionSlot.Skill, (int)ActionSlot.EnemySkill2, (int)ActionSlot.EnemySkill3 }, used);
    }

    /// <summary>The numbers of the fight, on both sides: damage of hits, damage over time, healing.</summary>
    [Fact]
    public void DamageAndHealingAreLess()
    {
        var full = Begin(damageBp: 10_000, healingBp: 10_000);
        var less = Begin();
        Assert.All(less.Setup.Players.Concat(less.Setup.Waves[0].Enemies), unit => Assert.Equal(6_100, unit.ContentBp));
        Assert.All(full.Setup.Players.Concat(full.Setup.Waves[0].Enemies), unit => Assert.Equal(10_000, unit.ContentBp));
        Assert.Equal((8_300, 10_000), (less.Rules.Status.HealingBp, full.Rules.Status.HealingBp));
        Assert.Equal(full.Rules.Status.Effects.Select(effect => (effect.MaxHealthPerSecondBp * 61 / 100, effect.CasterAttackPerSecondBp * 61 / 100, effect.BossCasterAttackPerSecondBp * 61 / 100)),
            less.Rules.Status.Effects.Select(effect => (effect.MaxHealthPerSecondBp, effect.CasterAttackPerSecondBp, effect.BossCasterAttackPerSecondBp)));

        // The first hit of one and the same fight.
        var (before, after) = (FirstHit(full), FirstHit(less));
        Assert.InRange(after, (before * 61 / 100) - 1, (before * 61 / 100) + 1);

        static long FirstHit(Beginning begin)
        {
            var battle = begin.Create();
            while (true)
            {
                battle.Step([]);
                for (var i = 0; i < battle.Events.Count; i++)
                    if (battle.Events[i] is { Type: BattleEventType.Hit } hit) return hit.Amount;
            }
        }
    }

    /// <summary>What the other player does not get changes nothing.</summary>
    [Fact]
    public void WhatIsNotShownIsNotNeeded()
    {
        var auto = new BattleAuto { Arts = 1, Modes = [0, 1, 2, 0], Rules = [new() { Condition = 0, Value = 0, Action = 1 }] };
        BattleUnit[] all = [new() { Id = 912, Unit = "u_three", Tier = 3, MaxHealth = 70_000, Attack = 9_000, Defense = 1_000, Items = [null, "eq_shield", null], Worn = [null, new() { StrengthBp = 5_300, PowerBp = 0, CooldownMs = 17_000 }, null], UnitSlot = 0, Luck = 55, Auto = auto }];
        var shown = Assert.Single(ArenaFight.Shown(Config, all));
        Assert.Equal((0L, 0, 1), (shown.Id, shown.Luck, shown.Auto!.Arts));
        Assert.Equal((5_300, 0, 17_000), (shown.Worn[1]!.StrengthBp, shown.Worn[1]!.PowerBp, shown.Worn[1]!.CooldownMs));
        // What the player set, and the setting of a new unit where nothing was: the phone plays the team by them.
        Assert.Equal([0, 1, 2, 0, (int)AutoMode.BossOnly], shown.Auto.Modes);
        Assert.Equal((0, 0L, 1), (Assert.Single(shown.Auto.Rules).Condition, shown.Auto.Rules[0].Value, shown.Auto.Rules[0].Action));
        Assert.Equal(ArenaFight.Begin(Config, Mine, all, 6_100, 8_300, 7).Fingerprint, ArenaFight.Begin(Config, Mine, [shown], 6_100, 8_300, 7).Fingerprint);
    }

    /// <summary>Ruling R64. There is no boss in the Arena, so an attacker who never changed a setting would never use Arts or items.</summary>
    [Fact]
    public void BossOnlyIsOnForTheAttackers()
    {
        const AutoMode On = AutoMode.On, Off = AutoMode.Off;
        BattleUnit[] mine = [ArenaServer.Unit("u_ace", 60_000, 20_000, 3_000, 0), ArenaServer.Unit("u_mate", 50_000, 16_000, 2_000, 1), ArenaServer.Unit("u_three", 50_000, 16_000, 2_000, 2)];
        mine[1].Auto = new() { Arts = 1, Modes = [(int)AutoMode.BossOnly, (int)On, (int)Off, (int)AutoMode.BossOnly, (int)Off] };
        mine[2].Auto = new() { Modes = [(int)Off] };
        var players = Begin(mine: mine).Setup.Players;
        Assert.Equal([On, On, On, On, On], players[0].Auto.Modes);
        Assert.Equal([On, On, Off, On, Off], players[1].Auto.Modes);
        Assert.Equal(Sim.AutoArts.TrueArts, players[1].Auto.Arts);
        Assert.Equal([Off, On, On, On, On], players[2].Auto.Modes);
        // The copy that both sides keep says what the player chose.
        Assert.Equal((int)AutoMode.BossOnly, mine[1].Auto!.Modes[0]);
    }

    [Fact]
    public void EverythingCountsInTheHash()
    {
        var hashes = new[] { Begin(), Begin(damageBp: 6_000), Begin(healingBp: 8_000), Begin(mine: Theirs), Begin(theirs: Mine), Begin(seed: 8) }.Select(one => one.Fingerprint);
        Assert.Equal(6, hashes.Distinct().Count());
    }

    private static Beginning Begin(BattleUnit[]? mine = null, BattleUnit[]? theirs = null, int damageBp = 6_100, int healingBp = 8_300, ulong seed = 7) =>
        ArenaFight.Begin(Config, mine ?? Mine, ArenaFight.Shown(Config, theirs ?? Theirs), damageBp, healingBp, seed);

    private static ActionConfig Of(UnitSetup unit, ActionSlot slot) => unit.Unit.Actions.Single(action => action.Slot == slot);

    /// <summary>With their lists, which records compare as objects.</summary>
    private static void Same(ActionConfig wanted, ActionConfig got) => Assert.Equal(System.Text.Json.JsonSerializer.Serialize(wanted), System.Text.Json.JsonSerializer.Serialize(got));

    private static BattleUnit Worn(BattleUnit unit)
    {
        unit.Items = [null, "eq_shield", null];
        unit.Auto = new() { Arts = 1 };
        return unit;
    }
}
