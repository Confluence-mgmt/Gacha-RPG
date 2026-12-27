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

        /// <summary>When its time is over the core still glows, but no brighter than this: a boss behind it can be made out again.</summary>
        public const float CoreGlows = .6f;

        /// <summary>One shape of an effect, such as the hole of the dark or a stone, hides so much of what is behind it and no more.</summary>
        public const float HidesAtMost = EffectSheet.HidesAtMost;

        /// <summary>From here on it is nearly white: luminance, linear. As gray it is 230 of 255.</summary>
        public const float NearlyWhite = .8f;
    }

    /// <summary>Measures the light of a picture against <see cref="LightLimits"/> and says how much of it may stay.</summary>
    internal sealed class LightStrength
    {
        private readonly float[] _sorted = new float[LightGate.Places];
        private float _bright, _dark = LightLimits.CoreRests;

        /// <summary>A sheet to paint on, as in the gate.</summary>
        public LightMap Map { get; } = new LightMap();

        /// <summary>The share of what lies over the whole field that may stay. 1: all of it.</summary>
        public float OverTheField()
        {
            var most = 0f;
            for (var i = 0; i < LightGate.Places; i++) most = Math.Max(most, Math.Max(Map.Adds[i], 1 - Map.Stays[i]));
            return most <= LightLimits.OverTheField ? 1 : LightLimits.OverTheField / most;
        }

        /// <summary>The share of what burns on the ones who are hit, when all light is on the map. The core may only be bright for a moment.</summary>
        public float OnTheTargets()
        {
            var most = 0f;
            for (var i = 0; i < _sorted.Length; i++)
            {
                // Gold that is no light at all still hides all that is behind it.
                _sorted[i] = Math.Max(Map.Adds[i], 1 - Map.Stays[i]);
                most = Math.Max(most, Map.Adds[i]);
            }
            Array.Sort(_sorted);
            // The brightest place that is no part of the core any more.
            var around = _sorted[_sorted.Length - 1 - (int)(LightLimits.CoreShare * LightGate.Places)];
            var share = around <= LightLimits.AroundTheCore ? 1 : LightLimits.AroundTheCore / around;
            return MayBeBright || most * share < LightLimits.CoreGlows ? share : Math.Min(share, (LightLimits.CoreGlows - .01f) / most);
        }

        /// <summary>The picture is as it will be: how long the core was brighter than its glow, and how long not.</summary>
        public void Pass(float seconds)
        {
            var isBright = false;
            for (var i = 0; i < LightGate.Places; i++) isBright |= Map.Adds[i] >= LightLimits.CoreGlows;
            if (!(seconds > 0)) seconds = 0;
            (_bright, _dark) = isBright ? (_bright + seconds, 0) : (_dark + seconds >= LightLimits.CoreRests ? 0 : _bright, _dark + seconds);
        }

        // A bright picture that came stays until the next one, so that one counts too.
        private bool MayBeBright => _bright < LightLimits.CoreSeconds - .02f;
    }
}
