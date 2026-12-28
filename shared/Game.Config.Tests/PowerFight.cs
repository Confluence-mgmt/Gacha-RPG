using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Config.Tests;

/// <summary>
/// The yardstick of the power counter: the sim itself (T-185). One hero alone against a wall that never falls, with a steady gauge and nothing else that
/// brings any: no orbs, no gifts, no generators of his own. Of the three kinds of Arts always the same one, whichever brings most. A hero with a
/// state is played twice, once by auto, which always lights it, and once by somebody who never does: the better of the two is what he can do. The seeds are fixed, so it says the same every time.
/// </summary>
internal static class PowerFight
{
    private const int Second = 30, Seconds = 1_200, Fights = 48;

    /// <summary>Not looked at: the hero runs to the wall, everything is ready at once and his gauge is empty. A few seconds more than one round of the skill.</summary>
    private const int Before = 20;

    /// <param name="alone">True: only what the counter counts. What allies get and what weakens the enemy is in the column support, so it is left out.</param>
    /// <returns>Damage a second, in shares of one blow of 100% with the standard attack at the standard defense.</returns>
    public static double Of(ConfigFiles files, string id, bool alone = true) => new[] { false, true }.Max(neverLit => Of(files, id, neverLit, alone));

    /// <param name="neverLit">He never comes into his state. 0 for whoever has none, or lights it with his skill.</param>
    public static double Of(ConfigFiles files, string id, bool neverLit, bool alone)
    {
        var config = ConfigLoader.Load(files);
        var unit = config.Tables.UnitTable.FindById(id);
        bool Lights(string? skill) => skill != null && config.Tables.SkillTable.FindById(skill).Effects.Any(e => config.Tables.EffectTable.FindById(e.Effect).Kind == EffectKind.Stance);
        var kinds = Enum.GetValues<Game.Sim.AutoArts>().ToList();
        if (neverLit)
        {
            if (Lights(unit.Skill) || !new[] { unit.Arts, unit.TrueArts, unit.SuperArts }.Any(Lights)) return 0;
            kinds.RemoveAll(kind => Lights(new[] { unit.Arts, unit.TrueArts, unit.SuperArts }[(int)kind]));
        }
        // One fight says which button brings most, the others say how much.
        var best = kinds.MaxBy(arts => Play(config, id, arts, neverLit, alone, 1));
        return Enumerable.Range(1, Fights).AsParallel().Average(seed => Play(config, id, best, neverLit, alone, (ulong)seed));
    }

    private static double Play(GameConfig config, string id, Game.Sim.AutoArts arts, bool neverLit, bool alone, ulong seed)
    {
        var (count, unit) = (config.Power!.Count, config.Tables.UnitTable.FindById(id));
        var party = new PlayerUnit { UnitId = id, MaxHealth = unit.Stats90.Hp, Attack = unit.Stats90.Atk, Defense = unit.Stats90.Def, Auto = new() { Modes = [.. Enumerable.Repeat(AutoMode.On, 5)], Arts = arts } };
        var setup = SetupFromConfig.Make(config, config.Tables.StageTable.All[0].Id, [party]);
        var hero = setup.Players[0].Unit;
        EffectConfig[] Kept(EffectConfig[] effects) => [.. effects.Where(e => e.Kind is not (Game.Sim.EffectKind.GaugeGift or Game.Sim.EffectKind.GaugePerSecond) && !(neverLit && e.Kind == Game.Sim.EffectKind.Stance) && (!alone || e.Target == Game.Sim.EffectTarget.Self))];
        var steady = new EffectConfig { Id = 999_999, Kind = Game.Sim.EffectKind.GaugePerSecond, Target = Game.Sim.EffectTarget.Self, Amount = count.GaugeMilliPerSecond, GaugeCategory = Game.Sim.GaugeCategory.Independent, DurationTicks = SimInfo.Forever };
        hero = hero with
        {
            Passives = [.. Kept(hero.Passives), steady],
            Moments = [.. hero.Moments.Select(m => m with { Effects = Kept(m.Effects) })],
            Actions = [.. hero.Actions.Select(a => a with { Effects = Kept(a.Effects), Hits = [.. a.Hits.Select(h => h with { Effects = Kept(h.Effects) })] })],
        };
        var wall = new UnitConfig { Element = Game.Sim.Element.Neutral, MaxHealth = 1_000_000_000_000, Defense = count.StandardDefense, Movement = setup.Waves[0].Enemies[0].Unit.Movement };
        setup = setup with
        {
            Players = [setup.Players[0] with { Unit = hero, ContentBp = SimInfo.FullBp }],
            Waves = [new() { Enemies = [new() { Unit = wall, StartX = setup.Players[0].StartX + 9_000, StartY = setup.Players[0].StartY }] }],
        };
        var rules = RulesFromConfig.Make(config);
        rules = rules with { Gauge = rules.Gauge with { PowerPerOrbBp = 0 }, Flow = rules.Flow with { TimeLimitTicks = (Before + Seconds + 1) * Second } };
        var battle = Battle.Create(rules, setup, seed);
        var wallAt = 0L;
        for (var tick = 0; tick < (Before + Seconds) * Second; tick++)
        {
            if (tick == Before * Second) wallAt = battle.State.Units[1].Health;
            battle.Step();
        }
        var d = config.Combat.Damage;
        var blow = (double)d.AttackScale * count.StandardAttack / (d.AttackHalf + count.StandardAttack) * d.DefenseHalf / (d.DefenseHalf + count.StandardDefense);
        return (wallAt - battle.State.Units[1].Health) / (double)Seconds / blow;
    }
}
