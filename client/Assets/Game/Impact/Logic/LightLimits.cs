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

        /// <summary>The same for all light in one place together, but in the core.</summary>
        public const float AroundTheCore = .5f;

        /// <summary>The core, where it hits: this part of the field may be brighter, up to white, for so many seconds and then not again for so many.</summary>
        public const float CoreShare = .12f, CoreSeconds = .1f, CoreRests = .3f;

        /// <summary>One shape of an effect, such as the hole of the dark or a stone, hides so much of what is behind it and no more.</summary>
        public const float HidesAtMost = EffectSheet.HidesAtMost;

        /// <summary>From here on it is nearly white: luminance, linear. As gray it is 230 of 255.</summary>
        public const float NearlyWhite = .8f;
    }

    /// <summary>Measures the light of a picture against <see cref="LightLimits"/> and says how much of it may stay.</summary>
    internal sealed class LightStrength
    {
        private readonly float[] _sorted = new float[LightGate.Places];
        private float _white, _dark = LightLimits.CoreRests;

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
            Array.Copy(Map.Adds, _sorted, _sorted.Length);
            Array.Sort(_sorted);
            var most = _sorted[_sorted.Length - 1];
            // The brightest place that is no part of the core any more.
            var around = _sorted[_sorted.Length - 1 - (int)(LightLimits.CoreShare * LightGate.Places)];
            var share = around <= LightLimits.AroundTheCore ? 1 : LightLimits.AroundTheCore / around;
            return MayBeWhite || most * share < LightLimits.NearlyWhite ? share : Math.Min(share, (LightLimits.NearlyWhite - .01f) / most);
        }

        /// <summary>The picture is as it will be: how long there was a white core, and how long none.</summary>
        public void Pass(float seconds)
        {
            var isWhite = false;
            for (var i = 0; i < LightGate.Places; i++) isWhite |= Map.Adds[i] >= LightLimits.NearlyWhite;
            if (!(seconds > 0)) seconds = 0;
            (_white, _dark) = isWhite ? (_white + seconds, 0) : (_dark + seconds >= LightLimits.CoreRests ? 0 : _white, _dark + seconds);
        }

        // A white picture that came stays until the next one, so that one counts too.
        private bool MayBeWhite => _white < LightLimits.CoreSeconds - .02f;
    }
}
