using System;
using Game.BattleView;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>
    /// Behind the word of a victory: eight slow gold rays and two rings, for 1.2 seconds. No white and no flash: it grows over a third of a second, and the last gate of light (R85, <see cref="Covers"/>)
    /// has the word about the rays. Through each of them the field can be seen (R87).
    /// </summary>
    internal sealed class VictoryLight
    {
        public const int Count = 8, RingCount = 2;
        public const float Begins = .42f, Seconds = 1.2f;

        private const float Grows = .34f, Goes = .4f, Turns = 11, Wide = 190, Strongest = .8f, RingSeconds = .62f, RingApart = .2f, RingLarge = 1300;

        private readonly Group[] _rays = new Group[Count], _rings = new Group[RingCount];
        private readonly Group _heart;

        public VictoryLight(Sheet sheet, Box word)
        {
            // Every second one is shorter: so it is a star and no wheel.
            var around = new Box(word.MiddleX - 1, word.MiddleY - 1, 2, 2);
            for (var i = 0; i < Count; i++)
            {
                var high = i % 2 == 0 ? 1100 : 820;
                _rays[i] = sheet.Add("Victory/Ray " + (i + 1), around);
                _rays[i].Picture("", new Box(word.MiddleX - Wide / 2, word.MiddleY - high, Wide, high), "victory_ray", i % 2 == 0 ? "main" : "skill");
                _rays[i].On = false;
            }
            // Where they come from: a soft gold light behind the word.
            _heart = sheet.Add("Victory/Heart", new Box(word.MiddleX - 620, word.MiddleY - 260, 1240, 520));
            _heart.Picture("", _heart.Box, "gauge_light", "skill");
            _heart.On = false;
            for (var i = 0; i < RingCount; i++)
            {
                _rings[i] = sheet.Add("Victory/Ring " + (i + 1), new Box(word.MiddleX - RingLarge / 2, word.MiddleY - RingLarge / 2, RingLarge, RingLarge));
                _rings[i].Picture("", _rings[i].Box, "victory_ring", i == 0 ? "chosen" : "main");
                _rings[i].On = false;
            }
        }

        /// <summary>What goes through the gate.</summary>
        public Group[] Rays => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Append(_rays, _heart));

        /// <param name="since">Seconds since the word began, under 0 when it is not its time.</param>
        /// <param name="lower">How far the word stands from where it was made.</param>
        public void Draw(float since, float calm, float lower)
        {
            _heart.Y = lower;
            for (var i = 0; i < Count; i++) _rays[i].Y = lower;
            for (var i = 0; i < RingCount; i++) _rings[i].Y = lower;
            var age = since - Begins;
            var isOn = since >= 0 && age >= 0 && age < Seconds;
            var strong = Math.Min(Soft(age / Grows), Soft((Seconds - age) / Goes));
            _heart.On = isOn;
            _heart.Alpha = .6f * (calm < 1 ? .6f : 1) * strong;
            for (var i = 0; i < Count; i++)
            {
                _rays[i].On = isOn;
                if (!isOn) continue;
                _rays[i].Turn = 360f / Count * i + 14 - Turns * age;
                _rays[i].Scale = .55f + .45f * Soft(age / (2 * Grows));
                _rays[i].Alpha = Strongest * (calm < 1 ? .6f : 1) * strong;
            }
            for (var i = 0; i < RingCount; i++)
            {
                var part = (age - i * RingApart) / RingSeconds;
                _rings[i].On = isOn && part >= 0 && part < 1;
                if (!_rings[i].On) continue;
                _rings[i].Scale = .25f + .75f * Soft(part);
                _rings[i].Alpha = .85f * calm * (1 - part * part);
            }
        }

        private static float Soft(float share)
        {
            share = 1 - Math.Min(1, Math.Max(0, share));
            return 1 - share * share;
        }
    }
}
