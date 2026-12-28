using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>What a sign says, the most important first: what stops the unit, what hurts it, what it is, what protects it, and a buff last. All signs keep this order, everywhere.</summary>
    public enum SignKind
    {
        /// <summary>It is over at once, so there is nothing to show.</summary>
        None = -1,
        Stun, Lock,
        /// <summary>With a number: 1 to 3.</summary>
        Wound,
        Burn,
        /// <summary>With a number: the layers of the resistance that has the most.</summary>
        ResistDown,
        Down,
        /// <summary>Its own state, such as Kaeda's burning blade. With its stage and the time that is left.</summary>
        State,
        /// <summary>With what it can still take.</summary>
        Barrier,
        /// <summary>The enemies go for it, or it stands before others.</summary>
        TakesHits,
        /// <summary>Somebody stands before it.</summary>
        Cover,
        Guard, ItemSpeed, Heal, Gauge, Up,
    }

    /// <summary>One of the places of a row.</summary>
    public readonly struct Sign
    {
        public Sign(SignKind kind, int number, float rest) => (Kind, Number, Rest) = (kind, number, rest);

        public SignKind Kind { get; }

        /// <summary>How many of it. 0: no number.</summary>
        public int Number { get; }

        /// <summary>How much is left of it, 0 to 1. Under 0: that is not shown.</summary>
        public float Rest { get; }
    }

    /// <summary>What works on one unit now, as a few signs. Read from the state, without garbage.</summary>
    public sealed class Signs
    {
        public const int Most = 5;
        private const int Kinds = (int)SignKind.Up + 1;

        // All tints of signs are white: a sign is painted in its own colors.
        private static readonly (string Icon, string Tint)[] Known =
        {
            ("icon_dazed", "sign_stun"), ("icon_sealed", "sign_stun"), ("icon_wound", "sign_down"), ("icon_burn", "sign_burn"), ("icon_resist_down", "sign_down"), ("icon_down", "sign_down"),
            ("icon_state", "sign_up"), ("icon_barrier", "sign_guard"), ("icon_taunt", "sign_guard"), ("icon_cover", "sign_guard"), ("icon_guard", "sign_guard"), ("icon_item_speed", "sign_up"),
            ("icon_heal", "sign_heal"), ("icon_energy", "energy"), ("icon_up", "sign_up"),
        };

        private readonly UnitState _unit;
        private readonly IReadOnlyList<UnitState> _all;
        private readonly int _stateTicks;
        private readonly int[] _effects = new int[Kinds];

        /// <param name="all">Everybody in the fight, by UnitState.Index: a cover is written on who is covered.</param>
        public Signs(UnitState unit, IReadOnlyList<UnitState> all)
        {
            _unit = unit;
            _all = all;
            foreach (var action in unit.Config.Actions)
            {
                foreach (var effect in action.Effects) _stateTicks = Math.Max(_stateTicks, TicksOfState(effect));
                foreach (var hit in action.Hits)
                    foreach (var effect in hit.Effects) _stateTicks = Math.Max(_stateTicks, TicksOfState(effect));
            }
            foreach (var moment in unit.Config.Moments)
                foreach (var effect in moment.Effects) _stateTicks = Math.Max(_stateTicks, TicksOfState(effect));
        }

        public static (string Icon, string Tint) Look(SignKind kind) => Known[(int)kind];

        /// <summary>
        /// Does it work now, and is that news? What a unit has for the whole fight stands in its book. But an ailment that stays until it is healed came in this fight, and a barrier without an end
        /// has something left or not.
        /// </summary>
        public static bool IsNews(in RunningEffect running)
        {
            if (running.Effect is not { } effect || running.Waits || running.Off || (effect.MostAtHealthBp > 0 && running.BonusBp == 0)) return false;
            if (effect.Kind == EffectKind.Barrier) return running.Left > 0;
            return !running.IsForever || effect.Kind == EffectKind.Ailment;
        }

        /// <summary>The same for what fills the gauge: one that loses to another of its category gives nothing.</summary>
        public static bool IsNews(in Generator generator) =>
            generator.Counts && generator.Effect is { } effect && effect.DurationTicks > 0 && effect.DurationTicks != SimInfo.Forever;

        /// <summary>Until when somebody else is behind this unit, or 0.</summary>
        public static int CoversUntil(UnitState unit, IReadOnlyList<UnitState> all)
        {
            var until = 0;
            if (!unit.Targetable) return until;
            for (var i = 0; i < all.Count; i++)
            {
                var list = all[i].Status.Running;
                if (!all[i].Targetable) continue;
                for (var k = 0; k < list.Count; k++)
                    if (list[k].Effect?.Kind == EffectKind.Cover && list[k].Source == unit.Index && IsNews(list[k])) until = Math.Max(until, list[k].Until);
            }
            return until;
        }

        /// <summary>He who covers can still take a hit.</summary>
        public static bool IsCovered(in RunningEffect cover, IReadOnlyList<UnitState> all) => all[cover.Source].Targetable;

        /// <summary>Fills places with the most important signs, and says how many. more: how many more things work on the unit.</summary>
        public int Read(float tick, Sign[] places, out int more)
        {
            Array.Clear(_effects, 0, Kinds);
            more = 0;
            int wounds = 0, layers = 0;
            long left = 0, whole = 0;
            var list = _unit.Status.Running;
            for (var i = 0; i < list.Count; i++)
            {
                ref var running = ref list[i];
                if (!IsNews(running)) continue;
                var kind = KindOf(running.Effect);
                if (kind == SignKind.None || (kind == SignKind.Cover && !IsCovered(running, _all))) continue;
                _effects[(int)kind]++;
                if (kind == SignKind.Wound) wounds = Math.Max(wounds, running.Level);
                if (kind == SignKind.Barrier) (left, whole) = (left + running.Left, whole + running.Amount);
                if (kind != SignKind.ResistDown) continue;
                var same = 0;
                for (var k = 0; k <= i; k++)
                    if (IsNews(list[k]) && list[k].Effect.Kind == EffectKind.StatBuff && list[k].Effect.StatKind == running.Effect.StatKind) same++;
                layers = Math.Max(layers, same);
            }
            for (var i = 0; i < _unit.Gauge.Generators.Count; i++)
                if (IsNews(_unit.Gauge.Generators[i])) _effects[(int)SignKind.Gauge]++;
            if (CoversUntil(_unit, _all) > 0) _effects[(int)SignKind.TakesHits]++;
            var stage = _unit.Stance.Stage;
            if (stage > 0) _effects[(int)SignKind.State]++;

            var found = 0;
            for (var i = 0; i < Kinds; i++)
            {
                var many = _effects[i];
                if (many == 0) continue;
                if (found == places.Length)
                {
                    more += many;
                    continue;
                }
                places[found++] = (SignKind)i switch
                {
                    SignKind.Wound => new Sign(SignKind.Wound, wounds, -1),
                    SignKind.ResistDown => new Sign(SignKind.ResistDown, layers, -1),
                    SignKind.State => new Sign(SignKind.State, stage, _stateTicks <= 0 ? -1 : Share(_unit.Stance.Until - tick, _stateTicks)),
                    SignKind.Barrier => new Sign(SignKind.Barrier, 0, Share(left, whole)),
                    // Twice taking the hits is no more than once, and twice covered neither.
                    SignKind.TakesHits => new Sign(SignKind.TakesHits, 0, -1),
                    SignKind.Cover => new Sign(SignKind.Cover, 0, -1),
                    var kind => new Sign(kind, many > 1 ? many : 0, -1),
                };
            }
            return found;
        }

        /// <summary>None: it is over at once. A new kind belongs in here, or OverlayTests.NoKindForgotten is red.</summary>
        public static SignKind KindOf(EffectConfig effect)
        {
            switch (effect.Kind)
            {
                case EffectKind.Ailment: return KindOf(effect.StatusKind);
                case EffectKind.StatBuff: return KindOf(effect.StatKind);
                case EffectKind.Heal: return SignKind.Heal;
                case EffectKind.Drain: return SignKind.Down;
                case EffectKind.Barrier: return SignKind.Barrier;
                case EffectKind.Cover: return SignKind.Cover;
                case EffectKind.Taunt: return SignKind.TakesHits;
                case EffectKind.GaugePerSecond: return SignKind.Gauge;
                case EffectKind.Stance: return SignKind.State;
                default: return SignKind.None;
            }
        }

        private static SignKind KindOf(StatusKind status)
        {
            switch (status)
            {
                case StatusKind.Paralysis: case StatusKind.Freeze: case StatusKind.Faint: return SignKind.Stun;
                case StatusKind.Seal: case StatusKind.Curse: return SignKind.Lock;
                case StatusKind.Blind: case StatusKind.Disease: return SignKind.Down;
                case StatusKind.Poison: case StatusKind.Burn: return SignKind.Burn;
                case StatusKind.Bleed: return SignKind.Wound;
                default: return SignKind.None;
            }
        }

        private static SignKind KindOf(StatKind stat)
        {
            switch (stat)
            {
                case StatKind.PhysicalResistDown:
                case StatKind.MagicResistDown:
                case StatKind.NeutralResistDown:
                case StatKind.FireResistDown:
                case StatKind.WaterResistDown:
                case StatKind.EarthResistDown:
                case StatKind.LightResistDown:
                case StatKind.DarkResistDown:
                    return SignKind.ResistDown;
                case StatKind.AttackDown:
                case StatKind.DefenseDown:
                case StatKind.DamageTakenUp:
                case StatKind.BreakDamageTakenUp:
                    return SignKind.Down;
                case StatKind.DefenseUp:
                case StatKind.DamageTakenDown:
                case StatKind.PhysicalResistUp:
                case StatKind.MagicResistUp:
                case StatKind.NeutralResistUp:
                case StatKind.FireResistUp:
                case StatKind.WaterResistUp:
                case StatKind.EarthResistUp:
                case StatKind.LightResistUp:
                case StatKind.DarkResistUp:
                case StatKind.CriticalResist:
                case StatKind.PoisonResist:
                case StatKind.BurnResist:
                case StatKind.ParalysisResist:
                case StatKind.FreezeResist:
                case StatKind.FaintResist:
                case StatKind.SealResist:
                case StatKind.CurseResist:
                case StatKind.BlindResist:
                case StatKind.DiseaseResist:
                case StatKind.BleedResist:
                    return SignKind.Guard;
                case StatKind.ItemSpeedUp:
                case StatKind.PhysicalItemSpeedUp:
                case StatKind.MagicItemSpeedUp:
                case StatKind.DefenseItemSpeedUp:
                case StatKind.HealItemSpeedUp:
                case StatKind.SupportItemSpeedUp:
                    return SignKind.ItemSpeed;
                case StatKind.HealByDamage:
                    return SignKind.Heal;
                case StatKind.AttackUp:
                case StatKind.IgnoreDefense:
                case StatKind.DamageUp:
                case StatKind.ArtsDamageUp:
                case StatKind.PhysicalDamageUp:
                case StatKind.MagicDamageUp:
                case StatKind.NeutralDamageUp:
                case StatKind.FireDamageUp:
                case StatKind.WaterDamageUp:
                case StatKind.EarthDamageUp:
                case StatKind.LightDamageUp:
                case StatKind.DarkDamageUp:
                case StatKind.HumanKiller:
                case StatKind.BeastKiller:
                case StatKind.GodKiller:
                case StatKind.DemonKiller:
                case StatKind.SpiritKiller:
                case StatKind.CriticalRate:
                case StatKind.CriticalDamageUp:
                case StatKind.SuperCritical:
                case StatKind.StatusChanceUp:
                case StatKind.HealingUp:
                case StatKind.BreakDamageUp:
                case StatKind.GaugeGainUp:
                case StatKind.MoveSpeedUp:
                    return SignKind.Up;
                default:
                    return SignKind.None;
            }
        }

        private static int TicksOfState(EffectConfig effect) => effect.Kind == EffectKind.Stance && effect.DurationTicks != SimInfo.Forever ? effect.DurationTicks : 0;

        private static float Share(double left, double whole) => whole <= 0 ? 0 : (float)Math.Min(1, Math.Max(0, left / whole));
    }

    /// <summary>At most five signs and "+n". A sign may have its number over its corner and under it a bar of what is left.</summary>
    internal sealed class SignRow
    {
        /// <summary>One place: the sign, and the bar right under it.</summary>
        public const float Wide = 40, High = Wide + Bar;
        private const float Bar = 9;

        private readonly Mark[] _signs = new Mark[Signs.Most], _numbers = new Mark[Signs.Most], _bars = new Mark[Signs.Most], _rests = new Mark[Signs.Most];
        private readonly Sign[] _found = new Sign[Signs.Most];
        private readonly Mark _more;
        private readonly Signs _of;

        /// <param name="places">The upper left corner of each.</param>
        public SignRow(Group group, (float X, float Y)[] places, Box more, UnitState unit, IReadOnlyList<UnitState> all)
        {
            _of = new Signs(unit, all);
            for (var i = 0; i < Signs.Most; i++)
            {
                var (x, y) = places[i];
                _signs[i] = group.Picture("/Sign " + (i + 1), new Box(x, y, Wide, Wide), "icon_up", "sign_up", "box");
            }
            // Over all signs, for it stands on the edge of its own. And over its rim the bar, which would else look shorter than it is.
            for (var i = 0; i < Signs.Most; i++) _numbers[i] = group.Word("/Number " + (i + 1), new Box(places[i].X + 8, places[i].Y + 9, Wide - 8, 36), "small", "right");
            for (var i = 0; i < Signs.Most; i++)
            {
                var bar = new Box(places[i].X, places[i].Y + Wide, Wide, Bar);
                _bars[i] = group.Picture("/Rest " + (i + 1), bar, "ground", "outline", "box");
                _rests[i] = group.Picture("/Rest " + (i + 1) + "/Fill", bar.Grown(-2), "ground", "sign");
            }
            _more = group.Word("/More", more, "small", "right");
        }

        public void Draw(float tick, bool isShown)
        {
            var more = 0;
            var all = isShown ? _of.Read(tick, _found, out more) : 0;
            for (var i = 0; i < Signs.Most; i++)
            {
                var isOn = _signs[i].On = i < all;
                _numbers[i].On = isOn && _found[i].Number > 0;
                _bars[i].On = isOn && _found[i].Rest >= 0;
                _rests[i].On = false;
                if (!isOn) continue;
                (_signs[i].Picture, _signs[i].Tint) = Signs.Look(_found[i].Kind);
                if (_numbers[i].On) _numbers[i].Say(_found[i].Number);
                if (_bars[i].On) _rests[i].Fill(_found[i].Rest);
            }
            _more.On = more > 0;
            if (_more.On) _more.Say(more, "+");
        }
    }
}
