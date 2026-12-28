using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Balance;

/// <summary>What one skill of one enemy took, as shares of the health of whoever it hit. Only hits that nothing of the party weakened.</summary>
public sealed record Taken
{
    public long ShareBp { get; set; }
    public int Count { get; set; }
}

/// <summary>What the bot writes down in one fight.</summary>
public sealed record FightLog
{
    public bool Won { get; set; }
    public int Ticks { get; set; }
    /// <summary>How long each wave lasted.</summary>
    public required int[] WaveTicks { get; init; }
    /// <summary>By the row of skills.json and the place of the unit in the party.</summary>
    public Dictionary<(string Skill, int Unit), Taken> Taken { get; } = [];
    /// <summary>For how many ticks a unit was alive, all units together.</summary>
    public long UnitTicks { get; set; }
    /// <summary>What generators gave a unit each second, in 1/1000, added up over UnitTicks.</summary>
    public long GeneratorMilli { get; set; }
    /// <summary>In 1/1000, all of the fight.</summary>
    public long OrbMilli { get; set; }
    public long GiftMilli { get; set; }
    public int BossTicks { get; set; }
    public int BossStunnedTicks { get; set; }
    public int BossBrokenTicks { get; set; }
    /// <summary>How often a boss was broken.</summary>
    public int Breaks { get; set; }
    /// <summary>What poison and burns took from the enemies. It is in no hit, so not in Damage either.</summary>
    public long AilmentDamage { get; set; }
    /// <summary>How often the party used an item.</summary>
    public int Items { get; set; }
    public int BigAttacks { get; set; }
    public int Fallen { get; set; }
    public int MostWork { get; set; }
    /// <summary>By the place of the unit in the party.</summary>
    public IReadOnlyDictionary<(int Unit, ActionSlot Slot), Use> Uses { get; set; } = new Dictionary<(int, ActionSlot), Use>();
    public long[] Damage { get; set; } = [];
}

public static class Fight
{
    public static AutoSetup AutoOf(Style style) => style switch
    {
        Style.Auto => new() { Modes = [AutoMode.On, AutoMode.On, AutoMode.On, AutoMode.On, AutoMode.On] },
        Style.Careful => CarefulPlayer.Hands,
        _ => new(),
    };

    public static FightLog Play(GameConfig config, BattleConfig rules, BattleSetup setup, ulong seed, Style style, IReadOnlyList<Plan>? plans = null)
    {
        var battle = Battle.Create(rules, setup, seed);
        var state = battle.State;
        var log = new FightLog { WaveTicks = new int[state.WaveCount] };
        var careful = style == Style.Careful ? new CarefulPlayer(config, setup, plans ?? CarefulPlayer.UsualPlans(config, setup), rules.Status) : null;
        var inputs = new List<BattleInput>();
        var uses = new UseCounter(state.PlayerCount);
        while (state.Outcome == BattleOutcome.Running)
        {
            careful?.Look(state, inputs);
            var payments = GaugeSources.PaymentsAfter(state);
            // Before the step too: whoever falls in it has lost his protection after it.
            var weakened = state.Units.Select(IsWeakened).ToArray();
            battle.Step(inputs.ToArray());
            log.WaveTicks[state.Wave]++;
            Read(config, battle, payments, weakened, log, uses);
        }

        log.Won = state.Outcome == BattleOutcome.Victory;
        log.Ticks = state.Tick;
        log.Uses = uses.Uses;
        log.Damage = uses.Damage;
        return log;
    }

    /// <summary>What makes its blows weaker, and what makes blows on it weaker.</summary>
    private static (bool Attack, bool Protected) IsWeakened(UnitState unit) => (unit.Stats[StatKind.AttackDown] > 0, unit.Stats[StatKind.DamageTakenDown] > 0);

    private static void Read(GameConfig config, Battle battle, List<GaugeSources.Payment> payments, (bool Attack, bool Protected)[] before, FightLog log, UseCounter uses)
    {
        var state = battle.State;
        var events = Enumerable.Range(0, battle.Events.Count).Select(i => battle.Events[i]).ToList();
        uses.After(state, events);
        var (orbs, gifts) = GaugeSources.Count(events, payments);
        log.OrbMilli += orbs;
        log.GiftMilli += gifts;
        foreach (var e in events)
        {
            switch (e.Type)
            {
                case BattleEventType.Hit when e.Target < state.PlayerCount && (e.Flags & (HitFlags.Missed | HitFlags.Immune)) == 0:
                    UnitState source = state.Units[e.Source], target = state.Units[e.Target];
                    if (before[e.Source].Attack || before[e.Target].Protected || IsWeakened(source).Attack || IsWeakened(target).Protected) break;
                    var skill = config.Tables.SkillTable.All[e.ActionId - 1].Id;
                    if (!log.Taken.TryGetValue((skill, e.Target), out var taken)) log.Taken[(skill, e.Target)] = taken = new();
                    taken.ShareBp += e.Extra * 10_000 / target.MaxHealth;
                    if (e.HitIndex == 0) taken.Count++;
                    break;
                case BattleEventType.ActionStarted when e.Kind == (int)ActionSlot.BossAttack:
                    log.BigAttacks++;
                    break;
                case BattleEventType.Broken:
                    log.Breaks++;
                    break;
                case BattleEventType.DamageOverTime when e.Target >= state.PlayerCount:
                    log.AilmentDamage += e.Amount;
                    break;
                case BattleEventType.ActionStarted when e.Source < state.PlayerCount && (ActionSlot)e.Kind is ActionSlot.Equip1 or ActionSlot.Equip2 or ActionSlot.Equip3:
                    log.Items++;
                    break;
                case BattleEventType.UnitDied when e.Target < state.PlayerCount:
                    log.Fallen++;
                    break;
            }
        }

        foreach (var unit in state.Units)
        {
            if (!unit.Targetable) continue;
            if (unit.Side == Side.Players)
            {
                log.UnitTicks++;
                log.GeneratorMilli += unit.Gauge.PerSecondMilli;
            }
            else if (unit.Config.IsBoss)
            {
                log.BossTicks++;
                if (unit.Status.IsStunned) log.BossStunnedTicks++;
                if (unit.Break.IsBroken) log.BossBrokenTicks++;
            }
        }

        log.MostWork = Math.Max(log.MostWork, Work.Of(battle));
    }
}
