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

        /// <summary>A third to a half as bright as the glass can be, in the order of the elements, as written in a picture: nobody takes it for light, and every light is seen before it.</summary>
        private static readonly (float Red, float Green, float Blue)[] Grounds =
        {
            (.24f, .25f, .30f), (.50f, .15f, .07f), (.06f, .25f, .46f), (.18f, .36f, .13f), (.48f, .38f, .16f), (.31f, .11f, .44f),
        };

        private double _coloredAt = double.NegativeInfinity;
        private Element _ground;

        private bool IsFlooded => _fight.Clock.Time < _coloredAt + FloodStays;

        /// <summary>The newest blow has the color.</summary>
        private void Color(Element element) => (_ground, _coloredAt) = (element, _fight.Clock.Time);

        private void Flood(float seconds)
        {
            var isOn = IsFlooded && !ReducedFlashes;
            if (_red < 0 && !isOn) return;
            var (red, green, blue) = isOn ? Grounds[(int)_ground] : default;
            if (_red < 0) (_red, _green, _blue) = (0, 0, 0);
            var share = Math.Min(1, seconds / FloodIn * (isOn ? 2 : 1));
            (_red, _green, _blue) = (Mix(_red, red, share), Mix(_green, green, share), Mix(_blue, blue, share));
        }
    }
}
