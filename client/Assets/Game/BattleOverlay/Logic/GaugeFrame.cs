using System;
using System.Collections.Generic;
using System.Linq;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>
    /// The Arts gauge: the frame of a card. It grows from the middle of the foot on both sides round to the middle of the top. First metal, then
    /// gold over it. When it is full it is the frame of that Arts, with a form and a light of its own, and the next one grows over it.
    /// </summary>
    public sealed class GaugeFrame
    {
        /// <summary>How wide the frame is, and how much of the corner is under its stud.</summary>
        public const float Wide = 13, Corner = 20;

        private const float Beyond = 6, Stud = 28, Tip = 34, Star = 44;
        private const int Lights = 10;

        // What grows after so many full levels. The first one in two halves.
        private static readonly string[] Metals = { "metal", "gold", "ember", "crystal" };
        private static readonly string[] Frames = { "gauge_metal", "gauge_1", "gauge_2", "gauge_3" }, Glows = { "main", "danger", "crystal" }, LightTints = { "chosen", "new", "crystal" };
        private static readonly string[] Up = Names("_up"), Across = Names("_across"), Studs = Names("_stud");

        /// <summary>The small ones, of which each card has many: they are drawn together.</summary>
        public static IReadOnlyList<string> Pieces { get; } = Up.Concat(Across).Concat(Studs).Concat(new[] { "gauge_light", "gauge_star", "gauge_tip" }).ToArray();

        private readonly Box _box;
        private readonly Mark _empty, _frame, _glow, _tipLeft, _tipRight;
        private readonly Mark[] _pieces = new Mark[6], _studs = new Mark[4], _lights = new Mark[Lights];
        private readonly Box[] _small = new Box[Lights], _large = new Box[Lights];

        internal GaugeFrame(Group group, Box box)
        {
            _box = box;
            _glow = group.Picture("/Gauge/Glow", box.Grown(22), "gauge_glow", "main");
            _empty = group.Picture("/Gauge", box, "gauge_empty", "");
            _frame = group.Picture("/Gauge/Frame", box.Grown(Beyond), Frames[0], "");
            var names = new[] { "Foot left", "Foot right", "Left", "Right", "Top left", "Top right" };
            for (var i = 0; i < 6; i++) _pieces[i] = group.Picture("/Gauge/" + names[i], box, i == 2 || i == 3 ? Up[0] : Across[0], "");
            for (var i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? box.X + Wide / 2 + 1 : box.Right - Wide / 2 - 1, y = i < 2 ? box.Bottom - Wide / 2 - 1 : box.Y + Wide / 2 + 1;
                _studs[i] = group.Picture("/Gauge/Stud " + (i + 1), Round(x, y, Stud), Studs[0], "");
            }
            for (var i = 0; i < Lights; i++)
            {
                // From the foot to the top, the same on both sides.
                var step = i / 2;
                var (x, y) = step == 0 ? (box.X + box.Width * .25f, box.Bottom - Wide / 2) : (box.X + Wide / 2, box.Bottom - (step - .5f) * box.Height / 4);
                if (i % 2 == 1) x = 2 * box.MiddleX - x;
                (_small[i], _large[i]) = (Round(x, y, Tip), Round(x, y, Star));
                _lights[i] = group.Picture("/Gauge/Light " + (i + 1), _small[i], "gauge_light", "new");
            }
            _tipLeft = group.Picture("/Gauge/Tip left", box, "gauge_tip", "");
            _tipRight = group.Picture("/Gauge/Tip right", box, "gauge_tip", "");
        }

        /// <summary>What grows now: metal, gold, ember or crystal.</summary>
        public string Metal { get; private set; } = Metals[0];

        /// <summary>How much of the way to the next Arts is done, 0 to 1. The metal stands for the first half of the first one, the gold for the other.</summary>
        public float Share { get; private set; }

        /// <param name="level">So many Arts can be paid now.</param>
        /// <param name="share">Of the way to the next one. 1: there is none.</param>
        internal void Draw(int level, float share, bool isDead, float calm, float now)
        {
            Share = share;
            var half = level == 0 && share >= .5f ? 1 : 0;
            var metal = level == 0 ? half : Math.Min(level + 1, 3);
            Metal = Metals[metal];
            _frame.On = !isDead && (level > 0 || half > 0);
            _frame.Picture = Frames[level];
            Lay(metal, isDead || share >= 1 ? 0 : level == 0 ? share * 2 - half : share);
            Shine(isDead ? 0 : level, calm < 1, now);
        }

        /// <summary>The way round is the same for each of the three: across the foot, up, across the top.</summary>
        private void Lay(int metal, float share)
        {
            float across = _box.Width / 2 - Corner, up = _box.Height - 2 * Corner, way = share * (2 * (across + Corner) + up);
            float foot = Within(way, across), side = Within(way - across - Corner, up), top = Within(way - across - up - 2 * Corner, across);
            Put(0, Across[metal], _box.MiddleX - foot, _box.Bottom - Wide, foot, Wide);
            Put(1, Across[metal], _box.MiddleX, _box.Bottom - Wide, foot, Wide);
            Put(2, Up[metal], _box.X, _box.Bottom - Corner - side, Wide, side);
            Put(3, Up[metal], _box.Right - Wide, _box.Bottom - Corner - side, Wide, side);
            Put(4, Across[metal], _box.X + Corner, _box.Y, top, Wide);
            Put(5, Across[metal], _box.Right - Corner - top, _box.Y, top, Wide);
            for (var i = 0; i < 4; i++)
            {
                _studs[i].On = way >= (i < 2 ? across + Corner / 2 : across + up + 1.5f * Corner);
                _studs[i].Picture = Studs[metal];
            }
            // A gem at the end that grows, so that the eye finds how far it is.
            _tipLeft.On = _tipRight.On = share > .01f;
            if (!_tipLeft.On) return;
            var (x, y) = top > 0 ? (_box.X + Corner + top, _box.Y + Wide / 2) : side > 0 ? (_box.X + Wide / 2, _box.Bottom - Corner - side) : (_box.MiddleX - foot, _box.Bottom - Wide / 2);
            _tipLeft.Box = Round(x, y, Tip);
            _tipRight.Box = Round(2 * _box.MiddleX - x, y, Tip);
        }

        // In half units: it grows a little all the time, and nobody sees less than that.
        private static float Within(float way, float most) => (float)Math.Round(Math.Min(most, Math.Max(0, way)) * 2) / 2;

        private void Put(int piece, string picture, float x, float y, float width, float height)
        {
            var mark = _pieces[piece];
            mark.On = width > 0 && height > 0;
            if (!mark.On) return;
            (mark.Picture, mark.Box) = (picture, new Box(x, y, width, height));
        }

        /// <summary>
        /// Gold breathes. Embers run up both sides, one light after the other. Crystals twinkle, left and right in turn, over a glow that never
        /// goes. Only how solid it is changes, never a place, and no place gets brighter twice in a second. For a player who wants no flashes it stands still.
        /// </summary>
        private void Shine(int level, bool isStill, float now)
        {
            _glow.On = level > 0;
            if (level > 0)
            {
                _glow.Tint = Glows[level - 1];
                _glow.Alpha = isStill ? .7f : level == 1 ? .35f + .65f * CardPanel.Wave(now, 2.4f) : level == 2 ? .8f : .75f + .25f * CardPanel.Wave(now, 4);
            }
            for (var i = 0; i < Lights; i++)
            {
                var light = _lights[i];
                light.On = level > 1;
                if (!light.On) continue;
                light.Tint = LightTints[level - 1];
                light.Picture = level == 2 ? "gauge_light" : "gauge_star";
                light.Box = level == 2 ? _small[i] : _large[i];
                if (isStill) light.Alpha = level == 2 || i % 4 == 0 || i % 4 == 3 ? .7f : 0;
                else if (level == 2)
                {
                    var wave = CardPanel.Wave(now - (i / 2) * .3f, 1.5f);
                    light.Alpha = wave * wave;
                }
                else
                {
                    var wave = CardPanel.Wave(now + i * .77f, 2.2f);
                    light.Alpha = wave * wave * wave;
                }
            }
        }

        private static Box Round(float x, float y, float size) => new Box(x - size / 2, y - size / 2, size, size);
        private static string[] Names(string end) => Array.ConvertAll(Metals, m => "gauge_" + m + end);
    }
}
