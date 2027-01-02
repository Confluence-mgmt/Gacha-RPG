using System;
using Game.BattleView;
using Game.Sim;
using static Game.Impact.ImpactRows;

namespace Game.Impact
{
    // The ground behind an Arts has the color of its element while it strikes, and is not black (T-258). Whoever has a score sheet has the colors of that.
    public sealed partial class ImpactShow
    {
        /// <summary>It comes and goes in this time, in seconds, and stays so many ticks after the last hit.</summary>
        private const float FloodIn = .1f, FloodStays = 6;

        /// <summary>And a little of the place shows through: it is a light on it and no wall before it.</summary>
        private const float FloodCovers = .8f;

        /// <summary>
        /// The gate counts <see cref="FloodCovers"/>, and so much is drawn. In the film of a first game on a phone two thirds of a fight had one flat sheet of color and no place behind it (T-264).
        /// </summary>
        internal const float FloodIsDrawn = .76f;

        /// <summary>A quarter to a half as bright as the glass can be, in the order of the elements, as written in a picture. None has a tenth of the light of white: so to come and to go is no flash (R87), and every light is seen before it.</summary>
        private static readonly (float Red, float Green, float Blue)[] Grounds =
        {
            (.24f, .25f, .30f), (.50f, .15f, .07f), (.06f, .25f, .46f), (.20f, .29f, .09f), (.42f, .32f, .14f), (.31f, .11f, .44f),
        };

        /// <summary>So much of it: with all of it the place lay behind a sheet of colored milk, and now it is dusk of that color (T-264).</summary>
        private const float Deep = .6f;

        private double _coloredAt = double.NegativeInfinity;
        private Element _ground;
        private bool _isFlood; // the color of the dark is from here, and not from a sheet

        private bool IsFlooded => _fight.Clock.Time < _coloredAt + FloodStays;

        /// <summary>The newest blow has the color.</summary>
        private void Color(Element element) => (_ground, _coloredAt) = (element, _fight.Clock.Time);

        private void Flood(float seconds)
        {
            if (!IsFlooded && !_isFlood) return; // what a sheet has left there goes as it is
            var isOn = !ReducedFlashes; // it goes with the dark, and not before it
            var (red, green, blue) = isOn ? Grounds[(int)_ground] : default;
            (red, green, blue) = (red * Deep, green * Deep, blue * Deep);
            if (_red < 0) (_red, _green, _blue) = (0, 0, 0);
            _isFlood = true;
            var share = Math.Min(1, seconds / FloodIn * (isOn ? 2 : 1));
            (_red, _green, _blue) = (Mix(_red, red, share), Mix(_green, green, share), Mix(_blue, blue, share));
        }
    }
}
