using System;
using Game.BattleView;
using Game.Effects;

namespace Game.Impact
{
    /// <summary>
    /// How strong light may be (ruling R87: effects never blind). All numbers for it are here, to be tuned by film. They hold for the light of all
    /// effects and hits together, just before it goes through the last gate, which is there for how often it may flash.
    /// </summary>
    public static class LightLimits
    {
        /// <summary>Of light over the whole field: at most this much of what is behind it goes, and at most this much light comes. 1 is all.</summary>
        public const float OverTheField = .35f;

        /// <summary>The same for all of it in one place together, but in the core.</summary>
        public const float AroundTheCore = .35f;

        /// <summary>The core, where it hits: this part of the field may be brighter, up to white, for so many seconds and then not again for so many.</summary>
        public const float CoreShare = .12f, CoreSeconds = .1f, CoreRests = .3f;

        /// <summary>
        /// When that time is over the core still glows, but no stronger than this. Nothing is stronger than around it for more than so many
        /// seconds in all, of which the last ones let it fade (ruling R91).
        /// </summary>
        public const float CoreGlows = .6f, CoreEnds = .5f, CoreFades = .2f;

        /// <summary>And while it glows it never lies over a whole boss: this part of his box has no more than what is around the core.</summary>
        public const float BossShows = 1 / 3f;

        /// <summary>One shape of an effect, such as the hole of the dark or a stone, hides so much of what is behind it and no more.</summary>
        public const float HidesAtMost = EffectSheet.HidesAtMost;

        /// <summary>From here on it is nearly white: luminance, linear. As gray it is 230 of 255.</summary>
        public const float NearlyWhite = .8f;
    }

    /// <summary>Measures the light of a picture against <see cref="LightLimits"/> and says how much of it may stay.</summary>
    internal sealed class LightStrength
    {
        private readonly float[] _strong = new float[LightGate.Places], _sorted = new float[LightGate.Places];
        private float _bright, _core, _rests;
        private bool _isNew = true; // something came that may have a core of its own

        /// <summary>A sheet to paint on, as in the gate.</summary>
        public LightMap Map { get; } = new LightMap();

        /// <summary>The middle of a large star may lie between the middles of the places. So whoever lays one says here how strong it is.</summary>
        public float Middle { get; set; }

        /// <summary>The share of what lies over the whole field that may stay. 1: all of it.</summary>
        public float OverTheField() => Within(Look(), LightLimits.OverTheField);

        /// <summary>The share of what burns on the ones who are hit, when all light is on the map. The core may be more, for a moment.</summary>
        public float OnTheTargets()
        {
            var most = Look();
            if (most <= LightLimits.AroundTheCore) return 1;
            Array.Copy(_strong, _sorted, _sorted.Length);
            Array.Sort(_sorted);
            // The strongest place that is no part of the core any more.
            var share = Within(_sorted[_sorted.Length - 1 - (int)(LightLimits.CoreShare * LightGate.Places)], LightLimits.AroundTheCore);
            // A picture that came stays until the next one, so that one counts too.
            const float next = .02f;
            if (_bright >= LightLimits.CoreSeconds - next) share = Math.Min(share, Within(most, LightLimits.CoreGlows - .01f));
            var fades = (_core + next - LightLimits.CoreEnds + LightLimits.CoreFades) / LightLimits.CoreFades;
            if (fades > 0) share = Math.Min(share, Within(most, ImpactRows.Mix(LightLimits.CoreGlows - .01f, LightLimits.AroundTheCore, Math.Min(1, fades))));
            return share;
        }

        /// <summary>The same for the box of a boss.</summary>
        public float OnABoss(in LightBox box)
        {
            if (_core < LightLimits.CoreSeconds - .02f) return 1;
            var ((left, right), (top, bottom)) = (Map.Across(box.Left, box.Right), Map.Down(box.Top, box.Bottom));
            var all = 0;
            for (var row = top; row <= bottom; row++)
                for (var column = left; column <= right; column++) _sorted[all++] = _strong[(row * LightGate.Columns) + column];
            if (all == 0) return 1;
            Array.Sort(_sorted, 0, all);
            return Within(_sorted[Math.Min(all - 1, (int)(LightLimits.BossShows * all))], LightLimits.AroundTheCore);
        }

        /// <summary>A new hit. One that burns on and on gets no second core.</summary>
        public void Struck() => _isNew = true;

        /// <summary>All that wants to be seen is on the map, before anything had to give way.</summary>
        public void Wants() => _isNew |= Look() <= LightLimits.AroundTheCore;

        /// <summary>The picture is as it will be: how long the core is brighter than its glow, how long it is there, and how long there was none.</summary>
        public void Pass(float seconds)
        {
            if (!(seconds > 0)) seconds = 0;
            var most = Look();
            _bright = most >= LightLimits.CoreGlows ? _bright + seconds : _bright;
            var hasCore = most > LightLimits.AroundTheCore + .001f;
            if (hasCore && _core == 0) _isNew = false;
            (_core, _rests) = hasCore ? (_core + seconds, 0) : (_core, _rests + seconds);
            if (_rests >= LightLimits.CoreRests && _isNew) _bright = _core = 0;
        }

        /// <summary>How strong each place is. Gold that is no light at all still hides all that is behind it, so that counts as light does.</summary>
        private float Look()
        {
            var most = Middle;
            for (var i = 0; i < _strong.Length; i++)
            {
                _strong[i] = Math.Max(Map.Adds[i], 1 - Map.Stays[i]);
                most = Math.Max(most, _strong[i]);
            }
            return most;
        }

        private static float Within(float strong, float limit) => strong <= limit ? 1 : limit / strong;
    }
}
