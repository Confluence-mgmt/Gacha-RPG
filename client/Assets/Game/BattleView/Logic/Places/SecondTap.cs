using System;

namespace Game.BattleView
{
    /// <summary>
    /// "Tap to begin" on the card before a fight lies over the items and cards of the player. Whoever taps twice quickly means the same thing twice, so for a moment after the tap that let the card go,
    /// and as long as the card still fades, another tap is the second one. Whoever did not tap the card has none.
    /// </summary>
    public sealed class SecondTap
    {
        /// <summary>So quickly one after the other two taps are one wish, in seconds.</summary>
        public const float Quick = .4f;

        /// <summary>So long the card still fades (look.json, and a little more for the last picture).</summary>
        private const float Fades = .2f;

        private float _sinceTap = float.PositiveInfinity, _sinceGone = float.PositiveInfinity;
        private bool _wasTapped;

        /// <summary>A finger that comes now only repeats the one before.</summary>
        public bool IsOn => _wasTapped && Math.Min(_sinceTap - Quick, _sinceGone - Fades) < 0;

        public void Tapped() => _sinceTap = 0;

        /// <summary>The fight is there, and the card begins to go.</summary>
        public void Goes() => (_sinceGone, _wasTapped) = (0, !float.IsInfinity(_sinceTap));

        /// <summary>Once for each picture, on a real clock.</summary>
        public void Pass(float seconds)
        {
            _sinceTap += seconds;
            _sinceGone += seconds;
        }
    }
}
