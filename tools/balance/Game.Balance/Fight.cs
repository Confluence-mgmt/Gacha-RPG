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
    /// <summary>All gauge that the units gained, in 1/1000, and for how many ticks a unit was alive.</summary>
    public long GaugeMilli { get; set; }
    public long UnitTicks { get; set; }
    public int BossTicks { get; set; }
    public int BossStunnedTicks { get; set; }
    public int BossBrokenTicks { get; set; }
    public int BigAttacks { get; set; }
    public int Fallen { get; set; }
    public int MostWork { get; set; }
}

public static class Fight
{
    public static AutoSetup AutoOf(Style style) => style switch
    {
        Style.Auto => new() { Modes = [AutoMode.On, AutoMode.On, AutoMode.On, AutoMode.On, AutoMode.On] },
        Style.Careful => CarefulPlayer.Hands,
        _ => new(),
    };

    public static FightLog Play(GameConfig config, BattleConfig rules, BattleSetup setup, ulong seed, Style style)
    {
        var battle = Battle.Create(rules, setup, seed);
        var state = battle.State;
        var log = new FightLog { WaveTicks = new int[state.WaveCount] };
        var careful = style == Style.Careful ? new CarefulPlayer(config, setup) : null;
        var inputs = new List<BattleInput>();
        while (state.Outcome == BattleOutcome.Running)
        {
            careful?.Look(state, inputs);
            battle.Step(inputs.ToArray());
            log.WaveTicks[state.Wave]++;
            Read(config, battle, log);
        }

        log.Won = state.Outcome == BattleOutcome.Victory;
        log.Ticks = state.Tick;
        return log;
    }

    private static void Read(GameConfig config, Battle battle, FightLog log)
    {
        var state = battle.State;
        for (var i = 0; i < battle.Events.Count; i++)
        {
            var e = battle.Events[i];
            switch (e.Type)
            {
                case BattleEventType.Hit when e.Target < state.PlayerCount && (e.Flags & (HitFlags.Missed | HitFlags.Immune)) == 0:
                    UnitState source = state.Units[e.Source], target = state.Units[e.Target];
                    if (source.Stats[StatKind.AttackDown] > 0 || target.Stats[StatKind.DamageTakenDown] > 0) break;
                    var skill = config.Tables.SkillTable.All[e.ActionId - 1].Id;
                    if (!log.Taken.TryGetValue((skill, e.Target), out var taken)) log.Taken[(skill, e.Target)] = taken = new();
                    taken.ShareBp += e.Extra * 10_000 / target.MaxHealth;
                    if (e.HitIndex == 0) taken.Count++;
                    break;
                case BattleEventType.EtherDropped:
                    log.GaugeMilli += e.Amount;
                    break;
                // What it pays is no gain. What it gets back, because an action did not come to be, is none either: that stands right before the end of the action.
                case BattleEventType.GaugeChanged when e.Amount > 0 && !IsRefund(battle.Events, i):
                    log.GaugeMilli += e.Amount;
                    break;
                case BattleEventType.ActionStarted when e.Kind == (int)ActionSlot.BossAttack:
                    log.BigAttacks++;
                    break;
                case BattleEventType.UnitDied when e.Target < state.PlayerCount:
                    log.Fallen++;
                    break;
            }
        }

        foreach (var unit in state.Units)
        {
            if (!unit.Targetable) continue;
            if (unit.Side == Side.Players) log.UnitTicks++;
            else if (unit.Config.IsBoss)
            {
                log.BossTicks++;
                if (unit.Status.IsStunned) log.BossStunnedTicks++;
                if (unit.Break.IsBroken) log.BossBrokenTicks++;
            }
        }

        log.MostWork = Math.Max(log.MostWork, Work.Of(battle));
    }

    private static bool IsRefund(EventLog events, int i) =>
        i + 1 < events.Count && events[i + 1].Type == BattleEventType.ActionCancelled && events[i].Source == events[i].Target && events[i + 1].Source == events[i].Source;
}
