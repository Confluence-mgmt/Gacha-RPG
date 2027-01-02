using System;
using System.Linq;
using Game.BattleView;
using Game.UiKit;

namespace Game.BattleOverlay
{
    public enum WordWay
    {
        /// <summary>Victory: letter after letter spins in from the lower left, and leaves the same way.</summary>
        Spin,
        /// <summary>The last battle: it strikes as one line, over a band, and bursts into rays.</summary>
        Strike,
        /// <summary>Defeat: it sinks into its place.</summary>
        Sink,
    }

    /// <summary>One of the few very large words of a fight, letter by letter.</summary>
    public sealed class BigWord
    {
        private const float LetterSeconds = 0.25f, LetterLeaves = 0.2f, AllSeconds = 0.6f, FlashSeconds = 0.3f;

        /// <summary>So much of the glass a word takes across (the recording: 80 to 85 %). On a tablet no more than on a wide phone: it would hide the field.</summary>
        private const float Across = .84f, MostAcross = 1180;

        /// <summary>Of the size of a letter: how high a large one is, how far a small one goes over that, and how far a y goes under the line.</summary>
        private const float Cap = .61f, Over = .06f, Under = .2f;

        /// <summary>How low its letters may get where the sky is low, as a share of their whole size. Then they stand further apart, and the word is as wide as always.</summary>
        private const float Lowest = .4f;

        /// <summary>So thick are its letters.</summary>
        private const float Depth = 7;

        private const int RayCount = 10;

        private readonly Group[] _letters;
        private readonly Group _band, _light;
        private readonly Group[] _rays = Array.Empty<Group>();
        private readonly float _large = 1;
        private readonly WordWay _way;
        private readonly string _text;
        private readonly float[] _wide, _aside; // of each letter: how wide it is, and how far from where it was made it stands now
        private readonly float _points;
        private readonly bool _hangs;
        private float _size, _y;
        private bool _stands;
        private readonly bool[] _asked = new bool[2], _shines = new bool[2]; // each of its lights, in their order

        internal BigWord(Sheet sheet, string id, string text, Element place, Box box, WordWay way, string bandTint, Func<string, string, float> width, Action? behind = null)
        {
            _way = way;
            _text = text;
            var role = place.Role ?? "battle";
            _band = sheet.Add(id + "/Band", box);
            _band.Picture("", new Box(0, box.Y, sheet.Glass.Width, box.Height), "line", bandTint);
            if (way == WordWay.Strike)
            {
                // Painted, and not one flat red: it is deep at its edges and glows in its middle, between two lines of gold that run out at their ends. Only its plain ground is counted by the gate of light:
                // what lies over it makes it darker.
                var wide = sheet.Glass.Width;
                _band.Picture("/Deep", new Box(0, box.Y, wide, box.Height), "line", "shade").Alpha = .5f;
                _band.Picture("/Glow", new Box(-wide * .1f, box.Y + box.Height * .2f, wide * 1.2f, box.Height * .6f), "band", bandTint).Alpha = .28f;
                foreach (var (name, y) in new[] { ("/Top", box.Y), ("/Foot", box.Bottom - 26) }) _band.Picture(name, new Box(0, y, wide, 26), "line", "shade").Alpha = .45f;
                foreach (var (name, y) in new[] { ("/Over", box.Y - 4), ("/Under", box.Bottom - 4) }) _band.Picture(name, new Box(0, y, wide, 8), "band", "skill");
            }
            _band.On = false;
            _light = sheet.Add(id + "/Light", box);
            _light.Picture("", new Box(0, box.Y - 30, sheet.Glass.Width, box.Height + 60), "line", "sign");
            _light.On = false;
            behind?.Invoke(); // what stands behind the letters and before the band
            if (way == WordWay.Strike)
            {
                _rays = new Group[RayCount];
                var from = new Box(box.MiddleX - 1, box.MiddleY - 1, 2, 2);
                for (var i = 0; i < RayCount; i++)
                {
                    var (wide, high) = i % 2 == 0 ? (150, 900) : (110, 680);
                    _rays[i] = sheet.Add(id + "/Ray " + (i + 1), from);
                    _rays[i].Picture("/Light", new Box(box.MiddleX - wide / 2, box.MiddleY - high, wide, high), "victory_ray", i % 2 == 0 ? "main" : "skill");
                    _rays[i].On = false;
                }
            }
            _letters = new Group[text.Length];
            var all = width(text, role);
            _large = Math.Min(MostAcross, sheet.Glass.Width * Across) / all;
            (_size, _points) = (_large, sheet.Look.Role(role).Size);
            (_wide, _aside) = (new float[text.Length], new float[text.Length]);
            _hangs = text.IndexOfAny(new[] { 'g', 'j', 'p', 'q', 'y' }) >= 0;
            var x = box.MiddleX - all * _large / 2;
            for (var i = 0; i < text.Length; i++)
            {
                var wide = width(text.Substring(i, 1), role) * _large;
                _wide[i] = wide / _large;
                var at = new Box(x, box.Y, wide, box.Height);
                _letters[i] = sheet.Add(id + "/" + (i + 1), at);
                // Its side, in bronze, and before it its face: so it has a body.
                _letters[i].Word("/Side", at.Moved(0, Depth), role, "center", text.Substring(i, 1)).WordColor = "bronze";
                _letters[i].Word("", at, role, "center", text.Substring(i, 1));
                _letters[i].On = false;
                x += wide;
            }
        }

        /// <summary>How long it takes when it stands still for so long.</summary>
        public static float Length(float stays, WordWay way) => AllSeconds + stays + Leaves(way);

        /// <summary>Letter by letter takes longer than all at once.</summary>
        private static float Leaves(WordWay way) => way == WordWay.Spin ? 0.65f : 0.35f;

        /// <summary>So many seconds before it comes its place is chosen: what stands there has time to go.</summary>
        internal const float Ahead = .12f;

        /// <summary>It is about to come and has no place yet: whoever draws it has to say where the sky is.</summary>
        internal bool NeedsAPlace(float since) => since >= -Ahead && !_stands;

        /// <summary>It is there, or about to come.</summary>
        internal bool HasAPlace => _stands;

        /// <summary>So much sky it wants to be as large as it can be.</summary>
        internal float Wants => High(_large);

        private float High(float size) => _way == WordWay.Strike ? _band.Box.Height * size / _large : _points * size * (Cap + Over + (_hangs ? Under : 0)) + 2 * Depth;

        /// <summary>
        /// It stands in the sky, over every head, and never on a face (R120). Where the sky is low its letters are lower and stand further apart. It stays there until it is gone, whoever moves under it.
        /// </summary>
        internal void Stand(float top, float foot)
        {
            _stands = true;
            _size = _large * Math.Min(1, Math.Max(Lowest, (foot - top) / Wants));
            var high = High(_size);
            // In the middle of the sky. When even the lowest letters find no room it is the faces that stay free.
            var at = Math.Min(foot - high, top + (foot - top - high) / 2);
            // The middle of its large letters, which is the middle of the box that they were made in.
            var middle = _way == WordWay.Strike ? at + high / 2 : at + Depth + _points * _size * (Over + Cap / 2);
            _y = middle - _band.Box.MiddleY;
            float all = 0;
            for (var i = 0; i < _wide.Length; i++) all += _wide[i];
            var gap = _wide.Length > 1 ? all * (_large - _size) / (_wide.Length - 1) : 0;
            var x = _band.Box.MiddleX - all * _large / 2;
            for (var i = 0; i < _wide.Length; i++)
            {
                _aside[i] = gap == 0 ? 0 : x + _wide[i] * _size / 2 - _letters[i].Box.MiddleX;
                x += _wide[i] * _size + gap;
            }
            Lay(_band);
            Lay(_light);
            for (var i = 0; i < _rays.Length; i++) _rays[i].Y = _y;
        }

        /// <summary>As high as the letters, and as wide as the glass.</summary>
        private void Lay(Group group)
        {
            group.Y = _y;
            var (share, middle) = (_size / _large, group.Box.MiddleY);
            for (var i = 0; i < group.Marks.Count; i++)
            {
                var drawn = group.Marks[i].Drawn;
                group.Marks[i].Box = new Box(drawn.X, middle + (drawn.Y - middle) * share, drawn.Width, drawn.Height * share);
            }
        }

        /// <summary>How far it stands from where it was made: for the light behind it.</summary>
        internal float Lower => _y;

        /// <summary>What lies over the whole width of the field.</summary>
        internal Group[] Covering => _rays.Prepend(_light).Prepend(_band).ToArray();

        /// <summary>From the top of its letters to their foot, also in the moment when they strike and are larger. Nothing else belongs there.</summary>
        internal Box Place => new Box(0, _band.Box.MiddleY + _y - Half * _size / _large, _band.Marks[0].Box.Width, 2 * Half * _size / _large);

        /// <summary>How far the largest letters go up and down from the middle, also when they strike.</summary>
        internal const float Half = 184;

        public bool IsOn => _letters.Length > 0 && Array.Exists(_letters, l => l.On);

        /// <param name="since">Seconds since it began. Before 0 and after its length nothing is there.</param>
        /// <param name="calm">1, or less when the player wants no flashes.</param>
        /// <param name="guard">The one of the fight. When it says no, the word comes without light.</param>
        /// <param name="isStill">The player wants less shaking: then it does not tremble.</param>
        internal void Draw(float since, float stays, float calm, FlashGuard guard, bool isStill = false)
        {
            var length = Length(stays, _way);
            var leaveSeconds = Leaves(_way);
            var isOn = since >= 0 && since < length;
            _stands &= since >= -Ahead && since < length; // the next time it asks again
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
                        // Out of the sky and back into it: under it stand faces.
                        (g.X, g.Y, g.Turn) = (_aside[i] - 420 * far + 260 * goes * goes, _y - 240 * far - 180 * goes * goes, 300 * far - 120 * goes);
                        g.Scale = _size * (Math.Max(.2f, 1 - .7f * far - .5f * goes) + Lands(since - i * step - LetterSeconds) + .05f * Wave(since - AllSeconds - i * .07f));
                        break;
                    case WordWay.Strike:
                        // It strikes from before the glass, trembles for a moment, and at the end it flies apart.
                        // Its foot stays where it is: it is larger upwards.
                        var larger = .5f * far + .35f * goes;
                        var trembles = isStill || since < .18f ? 0 : 7 * (1 - Part((since - .18f) / .22f)) * (float)Math.Sin(since * 95 + i);
                        (g.X, g.Y) = (_aside[i] + (g.Box.MiddleX + _aside[i] - _band.Box.MiddleX) * (.5f * far + .55f * goes * goes), _y + trembles - larger * _size * _points * Cap / 2);
                        g.Scale = _size * (1 + larger);
                        break;
                    default:
                        (g.X, g.Y) = (_aside[i], _y - 90 * far);
                        g.Scale = _size;
                        break;
                }
                g.Alpha = Math.Min(Part(comes * 2.5f), 1 - goes);
            }
            if (_band.On != isOn) guard.Change(); // it goes across the whole glass
            if (!isOn) Array.Clear(_asked, 0, _asked.Length);
            _band.On = isOn;
            // A victory stands on its own light alone, and not on a bar.
            _band.Alpha = _way == WordWay.Spin ? 0 : .9f * Math.Min(Part(since / .12f), 1 - Part(leaves / (leaveSeconds * .6f)));
            Burst(isOn ? leaves : -1, leaveSeconds, calm);
            // Light when the struck word stands, when all of it is there, and when it goes its rays. A victory has its own, without any white: VictoryLight.
            var flash = !isOn || _way != WordWay.Strike ? 0 : Math.Max(Shine(0, since, guard), Shine(1, since - AllSeconds, guard));
            _light.On = flash > 0;
            _light.Alpha = .7f * flash * calm;
        }

        /// <summary>The struck word goes out in rays. They grow out of its middle and are gone with it: one light, and the gate has the word about it (Covers).</summary>
        private void Burst(float since, float seconds, float calm)
        {
            var part = since / seconds;
            for (var i = 0; i < _rays.Length; i++)
            {
                var ray = _rays[i];
                ray.On = part > 0 && part < 1;
                if (!ray.On) continue;
                ray.Turn = 360f / RayCount * i + 9 + 14 * part;
                ray.Scale = .25f + .75f * Soft(part);
                ray.Alpha = .8f * (calm < 1 ? .5f : 1) * Math.Min(1, part * 6) * (1 - part * part);
            }
        }

        /// <summary>A letter that has come knocks into its place.</summary>
        private static float Lands(float since) => since <= 0 || since >= .16f ? 0 : .14f * (float)Math.Sin(since / .16f * Math.PI);

        /// <summary>While the word stands, one wave goes through it from the first letter to the last.</summary>
        private static float Wave(float since) => since <= .12f || since >= .47f ? 0 : (float)Math.Sin((since - .12f) / .35f * Math.PI);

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
