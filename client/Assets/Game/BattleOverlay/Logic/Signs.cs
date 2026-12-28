using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>What a running effect shows as: one of the few signs of the look, and how much it matters. Read from the state, without garbage.</summary>
    public static class Signs
    {
        public const int Most = 5;

        private static readonly (string Icon, string Tint)[] Known =
        {
            ("icon_stun", "sign_stun"), ("icon_lock", "sign_stun"), ("icon_burn", "sign_burn"), ("icon_down", "sign_down"),
            ("icon_guard", "sign_guard"), ("icon_heal", "sign_heal"), ("icon_energy", "energy"), ("icon_up", "sign_up"),
        };

        /// <summary>What stops the unit comes first, a buff last.</summary>
        private const int Stun = 0, Lock = 1, Burn = 2, Down = 3, Guard = 4, Heal = 5, Gauge = 6, Up = 7, Kinds = 8;

        public static (string Icon, string Tint) Look(int sign) => Known[sign];

        /// <summary>Fills places with the most important signs, and says how many there are in all.</summary>
        public static int Read(UnitState unit, int[] places)
        {
            var found = 0;
            for (var kind = 0; kind < Kinds; kind++)
            {
                for (var i = 0; i < unit.Status.Running.Count; i++)
                {
                    var running = unit.Status.Running[i];
                    // What a unit has for the whole fight is no news. It stands in its book.
                    if (running.Waits || running.Off || running.IsForever || running.Effect == null || KindOf(running.Effect) != kind) continue;
                    if (found < places.Length) places[found] = kind;
                    found++;
                }
                if (kind != Gauge) continue;
                for (var i = 0; i < unit.Gauge.Generators.Count; i++)
                {
                    if (unit.Gauge.Generators[i].Effect is not { } effect || effect.DurationTicks <= 0 || effect.DurationTicks == SimInfo.Forever) continue;
                    if (found < places.Length) places[found] = Gauge;
                    found++;
                }
            }
            return found;
        }

        private static int KindOf(EffectConfig effect)
        {
            switch (effect.Kind)
            {
                case EffectKind.Ailment:
                    switch (effect.StatusKind)
                    {
                        case StatusKind.Paralysis: case StatusKind.Freeze: case StatusKind.Faint: return Stun;
                        case StatusKind.Seal: case StatusKind.Curse: return Lock;
                        case StatusKind.Blind: case StatusKind.Disease: return Down;
                        default: return Burn;
                    }
                case EffectKind.Heal: return Heal;
                case EffectKind.Drain: return Down;
                case EffectKind.Barrier: case EffectKind.Cover: case EffectKind.Taunt: return Guard;
                case EffectKind.GaugePerSecond: return Gauge;
                default: return KindOf(effect.StatKind);
            }
        }

        private static int KindOf(StatKind stat)
        {
            switch (stat)
            {
                case StatKind.AttackDown:
                case StatKind.DefenseDown:
                case StatKind.DamageTakenUp:
                case StatKind.PhysicalResistDown:
                case StatKind.MagicResistDown:
                    return Down;
                case StatKind.DefenseUp:
                case StatKind.DamageTakenDown:
                case StatKind.PhysicalResistUp:
                case StatKind.MagicResistUp:
                case StatKind.CriticalResist:
                    return Guard;
            }
            if (stat >= StatKind.NeutralResistDown && stat <= StatKind.DarkResistDown) return Down;
            if ((stat >= StatKind.NeutralResistUp && stat <= StatKind.DarkResistUp) || (stat >= StatKind.PoisonResist && stat <= StatKind.BleedResist)) return Guard;
            return Up;
        }
    }

    /// <summary>A row of at most five signs and "+n".</summary>
    internal sealed class SignRow
    {
        private readonly Mark[] _signs = new Mark[Signs.Most];
        private readonly int[] _found = new int[Signs.Most];
        private readonly Mark _more;

        public SignRow(Group group, Box place)
        {
            var size = place.Height;
            for (var i = 0; i < Signs.Most; i++) _signs[i] = group.Picture("/Sign " + (i + 1), new Box(place.X + i * (size + 2), place.Y, size, size), "icon_up", "sign_up", "box");
            _more = group.Word("/More", new Box(place.Right - 46, place.Y - 2, 46, size + 4), "small", "right");
        }

        public void Draw(UnitState unit, bool isShown)
        {
            var all = isShown ? Signs.Read(unit, _found) : 0;
            for (var i = 0; i < Signs.Most; i++)
            {
                _signs[i].On = i < all;
                if (i < all) (_signs[i].Picture, _signs[i].Tint) = Signs.Look(_found[i]);
            }
            _more.On = all > Signs.Most;
            if (_more.On) _more.Say(all - Signs.Most, "+");
        }
    }
}
