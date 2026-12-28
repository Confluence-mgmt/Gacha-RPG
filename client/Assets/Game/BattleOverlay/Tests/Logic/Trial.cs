using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.BattleOverlay.Tests
{
    /// <summary>How everybody is when the ability comes. What nobody names is so that nothing hinders it. No record: Unity has no "init" for a class of ours.</summary>
    internal sealed class World
    {
        public Element Element = Element.Fire;
        public Race Race = Race.Human;

        /// <summary>Of the one who acts, in basis points, and of the others of his side.</summary>
        public int OwnHealth = 6000, AllyHealth = 6000;
        public bool IsAiling, AreAlliesAiling;
        public int Stage, CriticalBp;

        /// <summary>The state of the one who acts is over in this tick.</summary>
        public int StageUntil = 100_000;

        /// <summary>What the one who acts always has.</summary>
        public EffectConfig[] Passives = Array.Empty<EffectConfig>();

        /// <summary>The enemy whom the player chooses, and the two others.</summary>
        public (int Health, bool IsBroken, StatusKind? Status, int Level) Chosen = Well, Others = Well;
        public static readonly (int Health, bool IsBroken, StatusKind? Status, int Level) Well = (10_000, false, null, 0);

        /// <summary>From the 15th tick on the one who acts is so.</summary>
        public int? LaterHealth;
        public bool LaterAiling;

        /// <summary>The ticks in which the item is used.</summary>
        public int[] Uses = { 2 };

        public World With(Action<World> change)
        {
            var other = (World)MemberwiseClone();
            change(other);
            return other;
        }

        public string Key => string.Join(" ", Element, Race, OwnHealth, AllyHealth, IsAiling, AreAlliesAiling, Stage, StageUntil, string.Join<EffectConfig>(",", Passives), CriticalBp, Chosen, Others, LaterHealth, LaterAiling, string.Join(",", Uses));
    }

    /// <summary>What an ability changed on one of the units: something it has for a while, or a number that goes up or down.</summary>
    internal sealed class Change
    {
        public SortedDictionary<int, long> Most { get; } = new SortedDictionary<int, long>();
        public Dictionary<int, long> Last { get; } = new Dictionary<int, long>();
        public Dictionary<int, int> Ticks { get; } = new Dictionary<int, int>();
        public Dictionary<int, List<int>> Steps { get; } = new Dictionary<int, List<int>>();
        public string Who => string.Join(" ", Most.Keys);
    }

    /// <summary>
    /// One ability in the real sim, with and without its effects: whatever is different is what it does. Units 0 to 4 are the own side, 0 acts, 3 and 4 have fallen; 5 to 7 are enemies. Nobody
    /// does anything else. Nothing in here reads the words, and nothing reads the effect but how long to look.
    /// </summary>
    internal sealed class Trial
    {
        public const int Own = 5, Foes = 3, All = Own + Foes;

        // What is looked at. Behind these: one for each status, then the stats, and then what is more of them against each of the enemies.
        public const int Health = 0, Gauge = 1, Barrier = 2, Taunt = 3, Cover = 4, Alive = 5, Bar = 6, SkillReady = 7, ItemReady = 8, Stance = 9, Status = 10, Stats = Status + StatusState.Kinds, Keys = Stats + StatKinds.Count;

        /// <summary>What is more against one of the enemies stands behind everything else, and as long as nobody has any of it nobody looks there.</summary>
        private const int Against = All * Keys, Extra = Foes * StatKinds.Count, Places = Against + All * Extra;

        private static readonly ConcurrentDictionary<string, long[][]> Without = new ConcurrentDictionary<string, long[][]>();
        private readonly BattleConfig _rules;

        public Trial(BattleConfig rules) => _rules = rules;

        public static long HealthOf(int unit) => (unit + 1) * 100_000_000L;

        /// <param name="choice">0 or 1: the player chooses another one, if there is a choice. -1: himself, for an ally.</param>
        public Dictionary<int, Change> Play(ActionConfig action, World world, int choice = 0, int ticks = 0)
        {
            if (ticks == 0) ticks = 40 + action.Effects.Concat(action.Hits.SelectMany(h => h.Effects)).Select(LengthOf).DefaultIfEmpty(0).Max() + world.Uses.Max();
            var plain = action with { Effects = Array.Empty<EffectConfig>(), Bonuses = Array.Empty<EffectConfig>(), Hits = action.Hits.Select(h => h with { Effects = Array.Empty<EffectConfig>() }).ToArray() };
            // For one ally the player chooses him, and the blow goes to the first enemy. Without its effects it asks for nobody.
            var isForAlly = Readiness.IsForOneAlly(action);
            var foe = isForAlly ? 0 : Math.Max(0, choice);
            var ally = action.Effects.Any(e => e.Kind == EffectKind.Revive) ? 3 : 1;
            var key = string.Join(" ", world.Key, foe, ticks, action.Area, action.DamageType, action.Element, action.CooldownTicks, string.Join(",", action.Hits.Select(h => h.AtTick + ":" + h.RateBp)));
            var without = Without.GetOrAdd(key, _ =>
            {
                var seen = new long[ticks][];
                Run(plain, world, foe, foe, ticks, (t, all) => seen[t] = all.AsSpan(0, Against).ToArray());
                return seen;
            });

            var found = new Dictionary<int, Change>();
            var before = new long[Places];
            var asks = false;
            // It does nothing for the ally whom the player chose, so nobody could use it on him.
            if (!Run(action, world, isForAlly ? ally + choice : foe, foe, ticks, Compare)) found.Clear();
            return found;

            void Compare(int t, long[] one)
            {
                var other = without[t];
                asks = asks || Array.FindIndex(one, Against, v => v != 0) >= 0;
                for (var i = 0; i < (asks ? Places : Against); i++)
                {
                    var now = one[i] - (i < Against ? other[i] : 0);
                    if (now == 0 && before[i] == 0) continue;
                    int unit = i < Against ? i / Keys : (i - Against) / Extra, what = i < Against ? i % Keys : Keys + (i - Against) % Extra;
                    if (!found.TryGetValue(what, out var change)) found.Add(what, change = new Change());
                    if (!change.Steps.ContainsKey(unit)) (change.Steps[unit], change.Most[unit], change.Ticks[unit]) = (new List<int>(), 0, 0);
                    if (now != before[i]) change.Steps[unit].Add(t);
                    if (now != 0) change.Ticks[unit]++;
                    if (Math.Abs(now) > Math.Abs(change.Most[unit])) change.Most[unit] = now;
                    change.Last[unit] = before[i] = now;
                }
            }
        }

        private int LengthOf(EffectConfig effect)
        {
            var ticks = effect.Kind == EffectKind.Ailment && effect.DurationTicks == 0 ? _rules.Status.Of(effect.StatusKind).DurationTicks : effect.DurationTicks;
            return ticks == SimInfo.Forever ? 0 : ticks;
        }

        /// <summary>Shows how the battle looks after each tick. False: nobody could use it like that.</summary>
        /// <param name="target">The slot that the player chooses, of an ally or of an enemy.</param>
        /// <param name="aimedAt">The enemy who is hit.</param>
        private bool Run(ActionConfig action, World world, int target, int aimedAt, int ticks, Action<int, long[]> show)
        {
            var waiting = new ActionConfig { Id = 2, CooldownTicks = 9000, DurationTicks = 2 };
            UnitSetup Unit(int i) => new UnitSetup
            {
                UnitSlot = i,
                StartX = i < Own ? 1000 : 9000 + 500 * i,
                StartY = 400 * i,
                Unit = new UnitConfig
                {
                    Id = i + 1,
                    Element = world.Element,
                    Race = world.Race,
                    MaxHealth = HealthOf(i),
                    Attack = 1000,
                    Defense = 1000,
                    BaseStats = i > 0 ? Array.Empty<StatValue>() : new[] { new StatValue(StatKind.CriticalRate, world.CriticalBp) },
                    Passives = i > 0 ? Array.Empty<EffectConfig>() : world.Passives,
                    Break = new BreakSpec { BarMax = i < Own ? 0 : 10_000 },
                    Actions = i > 0 ? new[] { waiting with { Slot = ActionSlot.Skill } } : new[] { action with { Slot = ActionSlot.Equip1, ReachMilli = 100_000 }, waiting with { Slot = ActionSlot.Equip2 }, waiting with { Slot = ActionSlot.Skill } },
                },
            };
            var units = Enumerable.Range(0, All).Select(Unit).ToArray();
            var battle = Battle.Create(_rules, new BattleSetup { Players = units.Take(Own).ToArray(), Waves = new[] { new WaveSetup { Enemies = units.Skip(Own).ToArray() } } }, 7);
            var state = battle.State;
            var status = new StatusModule();
            var ctx = new BattleContext(_rules, new BattleSetup(), state, new BattleModules { Status = status });
            void Ail(int unit, StatusKind kind, int level = 1) => status.Apply(ctx, state.Units[unit], state.Units[unit], new EffectConfig { Kind = EffectKind.Ailment, StatusKind = kind, Level = level, DurationTicks = SimInfo.Forever });
            for (var i = 0; i < All; i++)
            {
                var unit = state.Units[i];
                var foe = i - Own == aimedAt ? world.Chosen : world.Others;
                unit.Health = unit.MaxHealth * (i == 0 ? world.OwnHealth : i < Own ? world.AllyHealth : foe.Health) / SimInfo.FullBp;
                if (i == 3 || i == 4) (unit.Health, unit.Alive) = (0, false);
                if (i < Own) continue;
                if (foe.IsBroken) (unit.Break.IsBroken, unit.Break.BrokenUntil) = (true, 100_000);
                if (foe.Status is { } kind) Ail(i, kind, foe.Level);
            }
            // Two that change none of the numbers but healing: that of the one who acts and that of the others.
            for (var i = 0; i < 3; i++)
                if (i == 0 ? world.IsAiling : world.AreAlliesAiling) { Ail(i, StatusKind.Disease); Ail(i, StatusKind.Seal); }
            if (world.Stage > 0) (state.Units[0].Stance.Stage, state.Units[0].Stance.Until) = (world.Stage, world.StageUntil);
            for (var i = 0; i < All; i++) state.Units[i].Action.SetReadyAt(ActionSlot.Skill, 5000);
            state.Units[0].Action.SetReadyAt(ActionSlot.Equip2, 5000);

            var all = new long[Places];
            for (var t = 0; t < ticks; t++)
            {
                if (t == 15 && world.LaterHealth is { } later) state.Units[0].Health = state.Units[0].MaxHealth * later / SimInfo.FullBp;
                if (t == 15 && world.LaterAiling) Ail(0, StatusKind.Disease);
                var tick = state.Tick + 1;
                battle.Step(world.Uses.Contains(tick) ? new[] { new BattleInput(tick, 0, 0, InputAction.Equip1, target) } : Array.Empty<BattleInput>());
                for (var i = 0; i < battle.Events.Count; i++)
                    if (battle.Events[i].Type != BattleEventType.InputRejected) continue;
                    else if (battle.Events[i].Kind == (int)ActionRefusal.BadTarget) return false;
                    else throw new InvalidOperationException("nobody could use it: " + (ActionRefusal)battle.Events[i].Kind);
                Look(state, status, ctx, all);
                show(t, all);
            }
            return true;
        }

        private static void Look(BattleState state, StatusModule status, BattleContext ctx, long[] all)
        {
            Array.Clear(all, 0, all.Length);
            for (var i = 0; i < All; i++)
            {
                var (unit, at) = (state.Units[i], i * Keys);
                all[at + Health] = unit.Health;
                all[at + Gauge] = unit.Gauge.Milli;
                all[at + Barrier] = unit.Status.Barrier;
                all[at + Taunt] = unit.Status.IsTaunting ? 1 : 0;
                all[at + Cover] = status.RedirectHit(ctx, unit) != unit ? 1 : 0;
                all[at + Alive] = unit.Alive ? 1 : 0;
                all[at + Bar] = unit.Break.Bar;
                all[at + SkillReady] = unit.Action.ReadyAt(ActionSlot.Skill);
                all[at + ItemReady] = unit.Action.ReadyAt(ActionSlot.Equip2);
                all[at + Stance] = unit.Stance.Stage;
                for (var k = 0; k < unit.Status.Running.Count; k++)
                {
                    ref var running = ref unit.Status.Running[k];
                    if (running.Effect.Kind == EffectKind.Ailment) all[at + Status + (int)running.Effect.StatusKind] = running.Level;
                }
                for (var stat = 0; stat < StatKinds.Count; stat++) all[at + Stats + stat] = unit.Stats[(StatKind)stat];
                if (unit.Status.Against == 0) continue;
                for (var foe = 0; foe < Foes; foe++)
                {
                    var against = new StatsAgainst(unit, state.Units[Own + foe]);
                    for (var stat = 0; stat < StatKinds.Count; stat++) all[Against + i * Extra + foe * StatKinds.Count + stat] = against[(StatKind)stat] - all[at + Stats + stat];
                }
            }
        }
    }
}
