using System;
using Game.BattleView;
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
        private const float LetterSeconds = 0.32f, LetterLeaves = 0.2f, RowHigh = 160, AllSeconds = 0.6f, FlashSeconds = 0.3f;

        private readonly Group[] _letters;
        private readonly Group _band, _light;
        private readonly WordWay _way;
        private readonly string _text;
        private readonly bool[] _asked = new bool[3], _shines = new bool[3]; // each of its lights, in their order

        internal BigWord(Sheet sheet, string id, string text, Element place, Box box, WordWay way, string bandTint, Func<string, string, float> width, Action? behind = null)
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
            behind?.Invoke(); // what stands behind the letters and before the band
            _letters = new Group[text.Length];
            // The struck one stands in two lines, over and under the middle of its band.
            var cut = way == WordWay.Strike ? NearestSpace(text) : -1;
            Line(0, cut < 0 ? text.Length : cut, cut < 0 ? 0 : -RowHigh / 2);
            if (cut < 0) return;
            _letters[cut] = sheet.Add(id + "/" + (cut + 1), box);
            _letters[cut].Word("", box, role, "center", " ");
            _letters[cut].On = false;
            Line(cut + 1, text.Length, RowHigh / 2);

            void Line(int from, int to, float down)
            {
                var all = width(text.Substring(from, to - from), role);
                // A long word in another language stays on the glass.
                var fits = Math.Min(1, (sheet.Glass.Width - 60) / all);
                var x = box.MiddleX - all * fits / 2;
                for (var i = from; i < to; i++)
                {
                    var wide = width(text.Substring(i, 1), role) * fits;
                    var at = new Box(x, box.Y + down, wide, box.Height);
                    _letters[i] = sheet.Add(id + "/" + (i + 1), at);
                    _letters[i].Word("", at, role, "center", text.Substring(i, 1));
                    _letters[i].On = false;
                    x += wide;
                }
            }
        }

        private static int NearestSpace(string text)
        {
            var best = -1;
            for (var i = 0; i < text.Length; i++)
                if (text[i] == ' ' && (best < 0 || Math.Abs(2 * i - text.Length) < Math.Abs(2 * best - text.Length))) best = i;
            return best;
        }

        /// <summary>How long it takes when it stands still for so long.</summary>
        public static float Length(float stays, WordWay way) => AllSeconds + stays + Leaves(way);

        /// <summary>Letter by letter takes longer than all at once.</summary>
        private static float Leaves(WordWay way) => way == WordWay.Spin ? 0.65f : 0.35f;

        /// <summary>What lies over the whole width of the field.</summary>
        internal Group[] Covering => new[] { _band, _light };

        /// <summary>From the top of its letters to their foot, also in the moment when they strike and are larger. Nothing else belongs there.</summary>
        internal Box Place => new Box(0, _band.Box.MiddleY - Half, _band.Marks[0].Box.Width, 2 * Half);

        /// <summary>Of the struck word in its two lines: how far it goes up and down from the middle.</summary>
        internal const float Half = RowHigh / 2 + 104;

        public bool IsOn => _letters.Length > 0 && Array.Exists(_letters, l => l.On);

        /// <param name="since">Seconds since it began. Before 0 and after its length nothing is there.</param>
        /// <param name="calm">1, or less when the player wants no flashes.</param>
        /// <param name="guard">The one of the fight. When it says no, the word comes without light.</param>
        internal void Draw(float since, float stays, float calm, FlashGuard guard)
        {
            var length = Length(stays, _way);
            var leaveSeconds = Leaves(_way);
            var isOn = since >= 0 && since < length;
            var step = _letters.Length > 1 ? (AllSeconds - LetterSeconds) / (_letters.Length - 1) : 0;
            var leaves = since - AllSeconds - stays;
            var leaveStep = _letters.Length > 1 ? (leaveSeconds - LetterLeaves) / (_letters.Length - 1) : 0;
            for (var i = 0; i < _letters.Length; i++)
            {
                var g = _letters[i];
                g.On = isOn && _text[i] != ' ';
                if (!g.On) continue;
                var comes = _way == WordWay.Strike ? Part(since / .18f) : Part((since - i * step) / LetterSeconds);
                var goes = _way == WordWay.Spin ? Part((leaves - i * leaveStep) / LetterLeaves) : Part(leaves / leaveSeconds);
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
            if (_band.On != isOn) guard.Change(); // it goes across the whole glass
            if (!isOn) Array.Clear(_asked, 0, _asked.Length);
            _band.On = isOn;
            _band.Alpha = .72f * Math.Min(Part(since / .2f), 1 - Part(leaves / leaveSeconds));
            // Light when the struck word stands, when all of it is there, and once more when it goes. A victory has its own, without any white: VictoryLight.
            var flash = !isOn || _way != WordWay.Strike ? 0 : Math.Max(Shine(0, since, guard), Math.Max(Shine(1, since - AllSeconds, guard), Shine(2, leaves, guard)));
            _light.On = flash > 0;
            _light.Alpha = .7f * flash * calm;
        }

        private float Shine(int light, float since, FlashGuard guard)
        {
            var peak = Peak(since);
            if (peak > 0 && !_asked[light]) (_asked[light], _shines[light]) = (true, guard.AskWhole(FlashSeconds, 0));
            return _shines[light] ? peak : 0;
        }

        private static float Peak(float since) => since < 0 || since > FlashSeconds ? 0 : 1 - since / FlashSeconds;
        private static float Part(float share) => Math.Min(1, Math.Max(0, share));
        private static float Soft(float share) => 1 - (1 - share) * (1 - share) * (1 - share);
    }
}
