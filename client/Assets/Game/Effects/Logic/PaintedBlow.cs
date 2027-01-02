using System;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using ActionSlot = Game.Sim.ActionSlot;
using Layer = Game.Motion.EffectLayer;

namespace Game.Effects
{
    /// <summary>
    /// The one great blow of an Arts of somebody without a score sheet (T-264): painted with the same pictures as Kaeda's fire, in the colors of his element, and for each hero another picture that one
    /// remembers. docs/ABILITIES.md, "Which one leads whom", says what each of them does. Until he has a sheet of his own it stands in the place of the plain large shape.
    /// </summary>
    public static class PaintedBlow
    {
        /// <summary>So many seconds before the blow the first of it can be seen: what flies or falls to the one who is struck.</summary>
        public const double Before = .22;

        /// <summary>After so many seconds all of it is over.</summary>
        public const double Longest = 1.1;

        // Heavy stone: one column breaks out under him, and the ground with it.
        private static readonly EffectLine[] Column =
        {
            On(-.01, 1.1, "crack", Layer.Floor, w: 1.5f), On(-.01, .8, "pillar", Layer.Under, y: -.05f, w: 1.15f, hot: .1f, tall: 1.7f), On(.06, .6, "pillar", Layer.Under, x: -.36f, y: -.05f, w: .55f, tone: "deep", tall: 1.2f),
            On(.1, .6, "pillar", Layer.Under, x: .36f, y: -.05f, w: .55f, flip: true, tone: "deep", tall: 1.2f), On(0, .5, "ring", Layer.Over, y: .02f, w: 2f, flat: .22f, thick: 36),
            On(0, 1, "rocks", Layer.Over, n: 20, reach: 1.1f, size: 110), On(0, .9, "embers", Layer.Over, y: .1f, n: 60, seed: 41, reach: .9f),
        };

        // The shield: a wall of five points, one after the other, from the one who strikes outwards.
        private static readonly EffectLine[] Wall =
        {
            On(-.01, 1.1, "crack", Layer.Floor, w: 1.7f), On(-.01, .8, "pillar", Layer.Under, x: .62f, y: -.05f, w: .5f, tone: "deep", hot: .1f, tall: .9f), On(-.01, .8, "pillar", Layer.Under, x: .33f, y: -.05f, w: .6f, flip: true, tone: "deep", hot: .1f, tall: 1.15f),
            On(-.01, .8, "pillar", Layer.Under, y: -.05f, w: .8f, hot: .1f, tall: 1.5f), On(-.01, .75, "pillar", Layer.Under, x: -.33f, y: -.05f, w: .6f, tone: "deep", hot: .1f, tall: 1.15f),
            On(-.01, .7, "pillar", Layer.Under, x: -.62f, y: -.05f, w: .5f, flip: true, tone: "deep", hot: .1f, tall: .9f), On(0, 1, "rocks", Layer.Over, n: 12, seed: 77, reach: .9f, size: 90),
            On(0, .45, "ring", Layer.Over, y: .25f, w: 1.5f, thick: 30),
        };

        // Light from above, slender and very high, in a ring of light that stays.
        private static readonly EffectLine[] FromAbove =
        {
            On(-.02, .9, "pillar", Layer.Under, y: -.05f, w: .7f, hot: .14f, tall: 3.2f), On(-.02, .9, "aura", Layer.Floor, w: 1.5f), On(0, .55, "ring", Layer.Over, y: .25f, w: 1.5f, thick: 26),
            On(.1, .6, "ring", Layer.Over, y: .25f, w: 2.1f, thick: 18), On(0, .6, "ring", Layer.Over, y: .01f, w: 1.9f, flat: .22f, thick: 34), On(0, 1.1, "embers", Layer.Over, n: 90, seed: 61, reach: .05f, up: .9f, wide: .9f),
        };

        // Spears: five of them out of the sky, and they stay there round him, as a fence of light.
        private static readonly EffectLine[] Spears =
        {
            Spear(-.2, .95f, 1.3f, .42f, .03f, .8f, .8f), Spear(-.17, .1f, 1.5f, -.4f, .03f, .8f, .78f), Spear(-.14, 1.1f, 1.1f, .2f, 0, .9f, .74f), Spear(-.11, .4f, 1.6f, -.2f, 0, .9f, .7f),
            Spear(-.06, .6f, 1.5f, 0, .06f, 1.15f, .66f),
            On(0, .65, "burst", Layer.Under, y: .2f, w: 1.3f, hot: .1f), On(0, .5, "ring", Layer.Over, y: .01f, w: 1.9f, flat: .22f, thick: 34), On(0, .9, "crack", Layer.Floor, w: 1.2f), On(0, .9, "embers", Layer.Over, y: .2f, n: 90, seed: 31, reach: 1.1f),
        };

        // The sea rises round him: a column that stands, and a wave on either side.
        private static readonly EffectLine[] Sea =
        {
            On(-.02, .95, "pillar", Layer.Under, y: -.06f, w: 1.2f, tone: "deep", hot: .12f, tall: 1.6f), On(.02, .7, "pillar", Layer.Under, y: -.05f, w: .66f, hot: .1f, tall: 2.1f), On(-.04, .6, "slash_b", Layer.Over, x: .18f, y: .2f, w: 1.25f, rot: 20),
            On(.05, .6, "slash_b", Layer.Over, x: -.18f, y: .16f, w: 1.1f, rot: 20, flip: true, tone: "deep"), On(0, .6, "ring", Layer.Over, y: .01f, w: 2.3f, flat: .22f, thick: 38), On(0, 1, "embers", Layer.Over, y: .1f, n: 90, seed: 51, reach: .8f, up: .5f),
        };

        // The harpoon from above, and a cross of two cuts.
        private static readonly EffectLine[] Harpoon =
        {
            Spear(-.14, .7f, 1.3f, 0, .1f, 1.5f), On(-.02, .6, "slash_a", Layer.Over, y: .28f, w: 1.35f, rot: -38, hot: .06f), On(.05, .6, "slash_b", Layer.Over, y: .28f, w: 1.35f, rot: 30, flip: true),
            On(0, .7, "burst", Layer.Under, y: .2f, w: 1.3f, tone: "deep", hot: .08f), On(0, .55, "ring", Layer.Over, y: .01f, w: 2f, flat: .22f, thick: 32), On(0, .9, "embers", Layer.Over, y: .1f, n: 80, seed: 21, reach: 1f, up: -.3f),
        };

        // She comes back as one falling pillar, and one short cut goes through it.
        private static readonly EffectLine[] Fall =
        {
            Spear(-.12, .04f, 1.7f, 0, .1f, 1.7f), On(-.01, .9, "pillar", Layer.Under, y: -.05f, w: .75f, tone: "deep", hot: .1f, tall: 2.8f), On(0, .65, "burst", Layer.Under, y: .16f, w: 1.35f, tone: "deep", hot: .1f),
            On(.03, .55, "slash_a", Layer.Over, y: .26f, w: 1.5f, rot: -8, thin: .5f), On(0, 1, "crack", Layer.Floor, w: 1.5f), On(0, .9, "embers", Layer.Over, y: .1f, n: 70, seed: 11, reach: .9f),
        };

        // Rings of the dark that close and open, round a storm.
        private static readonly EffectLine[] Rings =
        {
            On(-.16, .2, "gather", Layer.Over, y: .25f, w: .5f, n: 50, reach: .9f), On(-.01, 1, "aura", Layer.Under, y: -.1f, w: 1.25f), On(0, .75, "burst", Layer.Under, y: .25f, w: 1.25f, tone: "deep", hot: .1f),
            On(0, .5, "ring", Layer.Over, y: .25f, w: 1.3f, thick: 34), On(.09, .55, "ring", Layer.Over, y: .25f, w: 1.9f, thick: 28), On(.18, .6, "ring", Layer.Over, y: .25f, w: 2.6f, thick: 22), On(0, .6, "ring", Layer.Over, y: .01f, w: 2.2f, flat: .22f, thick: 34),
        };

        // He falls with his chain, and the ground is a crater that burns.
        private static readonly EffectLine[] Crater =
        {
            On(0, 1.1, "crater", Layer.Floor, w: 1f), On(-.02, .8, "burst", Layer.Under, y: .16f, w: 1.5f, hot: .1f), On(.03, .7, "pillar", Layer.Under, x: -.28f, y: -.05f, w: .6f, tone: "deep", tall: 1.2f),
            On(.06, .7, "pillar", Layer.Under, x: .3f, y: -.05f, w: .6f, flip: true, tone: "deep", tall: 1.3f), On(0, .5, "ring", Layer.Over, y: .01f, w: 2.1f, flat: .22f, thick: 38),
            On(0, .9, "rocks", Layer.Over, n: 14, reach: 1f, size: 90), On(0, 1.1, "embers", Layer.Over, y: .12f, n: 110, seed: 41, reach: 1.1f),
        };

        /// <summary>The picture of this hero. Whoever is new has that of his element until somebody gives him one.</summary>
        public static EffectLine[] Of(string unit, Element element) => unit switch
        {
            "u02" => Sea,
            "u03" => Fall,
            "u04" => Column,
            "u05" => FromAbove,
            "u07" => Wall,
            "u08" => Crater,
            "u10" => Harpoon,
            "u14" => Spears,
            "u15" => Rings,
            _ => element switch { Element.Water => Sea, Element.Earth => Column, Element.Light => FromAbove, Element.Dark => Rings, _ => Crater },
        };

        /// <summary>So much larger than that of a plain Arts.</summary>
        public static float SizeOf(ActionSlot slot) => slot switch { ActionSlot.TrueArts => 1.2f, ActionSlot.SuperArts => 1.4f, _ => 1 };

        private static EffectLine Spear(double at, float x, float y, float toX, float toY, float w = .85f, float stays = 0) => On(at, .09, "comet", stays > 0 ? Layer.Under : Layer.Over, x, y, w, hot: stays, to: (toX, toY));

        private static EffectLine On(double at, double lasts, string what, Layer layer, float x = 0, float y = 0, float? w = null, float rot = 0, bool flip = false, string? tone = null, float? hot = null, float? thin = null,
            float? tall = null, float? flat = null, float? thick = null, float? size = null, int? n = null, int? seed = null, float? reach = null, float? up = null, float? wide = null, (float X, float Y)? to = null) =>
            EffectLine.OnTheEnemy(at, lasts, what, layer, x, y, w, rot, flip, tone, hot, thin, tall, flat, thick, size, n, seed, reach, up, wide, to);
    }

    /// <summary>The great blows that are painted without a sheet.</summary>
    public sealed partial class PaintedShow
    {
        private struct Blow
        {
            public EffectLine[]? Lines;
            public int Source, Target, StartTick;
            public double At;
            public float Size;
            public bool HasStruck;
        }

        // Two heaviest blows are a third of a second apart, and each is seen for a second.
        private readonly Blow[] _blows = new Blow[6];
        private int _nextBlow;

        /// <summary>In ticks: so long after its time a blow that has struck nobody is none.</summary>
        private const double Misses = 2;

        /// <summary>Whoever has the glass with his own painted fire (EffectShow.Big), how much of a blow of anybody else is away, and how much of his.</summary>
        internal (int Who, float Others, float His) StepsBack { private get; set; } = (-1, 0, 0);

        /// <summary>The heaviest blow of an Arts of somebody without a sheet falls.</summary>
        /// <returns>False: nobody paints it here, as it belongs to another player's hero (T-239) or to an enemy. Then the plain shape comes.</returns>
        public bool Strike(int source, int target, ActionSlot slot, int hit)
        {
            if (!HasABlow(source)) return false;
            if (_fight.Figures[source].Unit.Config.ActionIn(slot) is { } action && hit != HeaviestOf(action)) return true; // of equals the last one is it
            var now = _fight.Clock.Time;
            var start = _fight.Figures[source].Unit.Action.StartTick;
            for (var i = 0; i < _blows.Length; i++)
            {
                ref var blow = ref _blows[i];
                if (blow.Lines == null || blow.Source != source || blow.StartTick != start) continue;
                // He strikes several at once, or as heavily once more: it is there already.
                if (!blow.HasStruck) (blow.HasStruck, blow.Target, blow.At) = (true, target, now);
                return true;
            }
            Begin(source, target, slot, start, now).HasStruck = true;
            return true;
        }

        internal bool HasABlow(int source) => source >= 0 && !_fight.Figures[source].IsEnemy && IsPainted(source) && _bodies.Of(source) == null;

        private static int HeaviestOf(ActionConfig action)
        {
            var heaviest = -1;
            for (var i = 0; i < action.Hits.Length; i++) if (heaviest < 0 || action.Hits[i].RateBp >= action.Hits[heaviest].RateBp) heaviest = i;
            return heaviest;
        }

        private ref Blow Begin(int source, int target, ActionSlot slot, int start, double at)
        {
            var figure = _fight.Figures[source];
            ref var blow = ref _blows[_nextBlow];
            _nextBlow = (_nextBlow + 1) % _blows.Length;
            blow = new Blow { Lines = PaintedBlow.Of(figure.Id, figure.Unit.Config.Element), Source = source, Target = target, StartTick = start, At = at, Size = PaintedBlow.SizeOf(slot) };
            return ref blow;
        }

        /// <summary>What falls out of the sky has to come before the blow.</summary>
        private void Expect(double now)
        {
            for (var i = 0; i < _heroes; i++)
            {
                if (!HasABlow(i) || TimeOf(i) is not { } at) continue;
                var does = _fight.Figures[i].Unit.Action;
                if (now < at - (PaintedBlow.Before * SimInfo.TicksPerSecond) || now > at) continue;
                var isThere = false;
                foreach (ref readonly var blow in _blows.AsSpan()) isThere |= blow.Lines != null && blow.Source == i && blow.StartTick == does.StartTick;
                if (!isThere) Begin(i, does.Target, does.Slot, does.StartTick, at);
            }
        }

        private bool IsSeen(in Blow blow, double now) =>
            blow.Lines != null && now >= blow.At - (PaintedBlow.Before * SimInfo.TicksPerSecond) && now < blow.At + ((PaintedBlow.Longest + Waits + .1) * SimInfo.TicksPerSecond) && (blow.HasStruck || now < blow.At + Misses);

        private bool HasBlows(double now)
        {
            foreach (ref readonly var blow in _blows.AsSpan()) if (IsSeen(blow, now)) return true;
            return false;
        }

        /// <summary>Until when its fire stays closed: when the next great blow comes soon, of whoever it is, both are one glow. Else the time of this one.</summary>
        private double Next(in Blow blow)
        {
            var next = double.MaxValue;
            foreach (ref readonly var other in _blows.AsSpan())
                if (other.Lines != null && other.At > blow.At) next = Math.Min(next, other.At);
            for (var i = 0; i < _heroes; i++)
                if (HasABlow(i) && TimeOf(i) is { } at && at > blow.At) next = Math.Min(next, at);
            return next > blow.At + (Waits * SimInfo.TicksPerSecond) ? blow.At : next;
        }

        private const double Waits = .62;

        /// <summary>A blow falls within a second of a real clock: for so long the last gate knows each flash (LightGate.IsSaving).</summary>
        private bool Saves(double now)
        {
            for (var i = 0; i < _heroes; i++)
                if (HasABlow(i) && TimeOf(i) is { } at && at > now && at - now < Remembers * SimInfo.TicksPerSecond * _fight.Clock.Speed) return true;
            return false;
        }

        private const double Remembers = 1.05;

        /// <summary>In the tick of the fight in which his heaviest blow falls. Null: he works on none, or it has fallen.</summary>
        private double? TimeOf(int hero)
        {
            var unit = _fight.Figures[hero].Unit;
            var does = unit.Action;
            if (does.Phase != ActionPhase.Performing || does.Slot < ActionSlot.Arts || does.Slot > ActionSlot.SuperArts || does.Target < 0 || unit.RunningAction is not { } action) return null;
            var heaviest = HeaviestOf(action);
            return heaviest < 0 || does.NextHit > heaviest ? (double?)null : does.StartTick + action.Hits[heaviest].AtTick;
        }

        private void DrawBlows(double now, ref bool isSaving, ref bool isABlow)
        {
            for (var i = 0; i < _blows.Length; i++)
            {
                ref var blow = ref _blows[i];
                if (!IsSeen(blow, now)) continue;
                var him = _fight.Figures[blow.Source];
                var seconds = (now - blow.At) / SimInfo.TicksPerSecond;
                (isSaving, isABlow) = (isSaving | seconds < 0, isABlow | (seconds >= 0 && seconds < New));
                (_figure, _element, _way, _isInARow, _isBehindHim, _blow) = (blow.Source, him.Unit.Config.Element, 1, false, false, ((_heroes + i) * LinesAtMost) - 1);
                var holds = (float)Math.Max(0, (Next(blow) - blow.At) / SimInfo.TicksPerSecond);
                for (var layer = Layer.Back; layer <= Layer.Over; layer++)
                    foreach (var line in blow.Lines!)
                    {
                        var age = (float)(seconds - line.At);
                        // What burns stays closed until the next great blow is there, and goes out with that one: to go dark and to be lit anew would be two turns of the light (ruling R107).
                        if (holds > 0 && IsAFlash(line) && age > 0) age = AgeOf(line, age, holds);
                        if (line.Layer != layer || age < 0 || age >= line.Lasts + line.Leaves + (line.What == "comet" ? Fades + (line.Hot ?? 0) : 0)) continue;
                        _glow = line.What == "comet" ? 1 - (CometCools * Part((age - (float)line.Lasts - (line.Hot ?? 0)) / Fades * 2)) : 1;
                        Draw(blow, him, line, age);
                    }
                _glow = 1;
            }
        }

        private void Draw(in Blow blow, Figure him, EffectLine line, float age)
        {
            var foe = _fight.Figures[blow.Target];
            var at = _fight.PlaceSeen(_layout, foe);
            (_scale, _strength, _isBetween) = ((foe.IsGiant ? 1 : OnSomebodySmall) * blow.Size, 1 - (StepsBack.Who == blow.Source ? StepsBack.His : StepsBack.Others), line.Layer >= Layer.Mid);
            if (_strength <= 0) return;
            if (_isBetween) _between = Math.Min(_between, OrderOf(_fight.PlaceSeen(_layout, him), null, blow.Target));
            Shield(blow.Target);
            var unit = Width * _scale;
            Lay(line, age, at.X + (_way * line.X * unit), at.FeetY - (line.Y * unit), at.FeetY, (line.Width ?? .6f) * unit);
        }
    }
}
