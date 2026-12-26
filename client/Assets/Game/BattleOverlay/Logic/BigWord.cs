using System;
using Game.UiKit;

namespace Game.BattleOverlay
{
    public enum WordWay
    {
        /// <summary>Victory: letter after letter spins in from the lower left, and leaves the same way.</summary>
        Spin,
        /// <summary>The last battle: it stands at once, over a band, and goes with a flash.</summary>
        Strike,
        /// <summary>Defeat: it sinks into its place.</summary>
        Sink,
    }

    /// <summary>One of the few very large words of a fight, letter by letter.</summary>
    public sealed class BigWord
    {
        private const float LetterSeconds = 0.32f, AllSeconds = 0.6f, LeaveSeconds = 0.35f, FlashSeconds = 0.3f;

        private readonly Group[] _letters;
        private readonly Group _band, _light;
        private readonly WordWay _way;
        private readonly string _text;

        internal BigWord(Sheet sheet, string id, string text, Element place, Box box, WordWay way, string bandTint, Func<string, string, float> width)
        {
            _way = way;
            _text = text;
            var role = place.Role ?? "battle";
            _band = sheet.Add(id + "/Band", box);
            _band.Picture("", new Box(0, box.Y, sheet.Glass.Width, box.Height), "line", bandTint);
            _band.On = false;
            _light = sheet.Add(id + "/Light", box);
            _light.Picture("", new Box(0, box.Y - 30, sheet.Glass.Width, box.Height + 60), "line", "sign");
            _light.On = false;
            _letters = new Group[text.Length];
            var all = width(text, role);
            // A long word in another language stays on the glass.
            var fits = Math.Min(1, (sheet.Glass.Width - 60) / all);
            var x = box.MiddleX - all * fits / 2;
            for (var i = 0; i < text.Length; i++)
            {
                var wide = width(text.Substring(i, 1), role) * fits;
                _letters[i] = sheet.Add(id + "/" + (i + 1), new Box(x, box.Y, wide, box.Height));
                _letters[i].Word("", new Box(x, box.Y, wide, box.Height), role, "center", text.Substring(i, 1));
                _letters[i].On = false;
                x += wide;
            }
        }

        /// <summary>How long it takes when it stands still for so long.</summary>
        public static float Length(float stays) => AllSeconds + stays + LeaveSeconds;

        public bool IsOn => _letters.Length > 0 && Array.Exists(_letters, l => l.On);

        /// <param name="since">Seconds since it began. Before 0 and after its length nothing is there.</param>
        /// <param name="calm">1, or less when the player wants no flashes.</param>
        internal void Draw(float since, float stays, float calm)
        {
            var length = Length(stays);
            var isOn = since >= 0 && since < length;
            var step = _letters.Length > 1 ? (AllSeconds - LetterSeconds) / (_letters.Length - 1) : 0;
            var leaves = since - AllSeconds - stays;
            for (var i = 0; i < _letters.Length; i++)
            {
                var g = _letters[i];
                g.On = isOn && _text[i] != ' ';
                if (!g.On) continue;
                var comes = _way == WordWay.Strike ? Part(since / .18f) : Part((since - i * step) / LetterSeconds);
                var goes = _way == WordWay.Spin ? Part((leaves - i * step * .5f) / (LeaveSeconds * .6f)) : Part(leaves / LeaveSeconds);
                var far = 1 - Soft(comes);
                switch (_way)
                {
                    case WordWay.Spin:
                        (g.X, g.Y, g.Turn) = (-420 * far + 260 * goes * goes, 330 * far - 180 * goes * goes, 300 * far - 120 * goes);
                        g.Scale = Math.Max(.2f, 1 - .7f * far - .5f * goes);
                        break;
                    case WordWay.Strike:
                        (g.X, g.Y) = ((g.Box.MiddleX - _band.Box.MiddleX) * .5f * far, 0);
                        g.Scale = 1 + .5f * far;
                        break;
                    default:
                        g.Y = -90 * far;
                        break;
                }
                g.Alpha = Math.Min(Part(comes * 2.5f), 1 - goes);
            }
            _band.On = isOn;
            _band.Alpha = .72f * Math.Min(Part(since / .2f), 1 - Part(leaves / LeaveSeconds));
            // Light when all letters stand, and once more when the struck word goes.
            var flash = Math.Max(Peak(since - AllSeconds), _way == WordWay.Strike ? Math.Max(Peak(since), Peak(leaves)) : 0);
            _light.On = isOn && flash > 0 && _way != WordWay.Sink;
            _light.Alpha = .7f * flash * calm;
        }

        private static float Peak(float since) => since < 0 || since > FlashSeconds ? 0 : 1 - since / FlashSeconds;
        private static float Part(float share) => Math.Min(1, Math.Max(0, share));
        private static float Soft(float share) => 1 - (1 - share) * (1 - share) * (1 - share);
    }
}
