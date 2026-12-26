using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using PieceKind = Game.UiKit.PieceKind;
using Desk = Game.BattleOverlay.Tests.Desk;

namespace Game.Impact.Tests
{
    /// <summary>
    /// A fight as a player has it before his eyes: the ground, the hits, the cut-ins and what the overlay lays over them, in one place. It counts
    /// flashes twice over: by the light that somebody switches on, and by how bright each place of the glass really is (WCAG 2.3.1). As there,
    /// only what changes together counts: a figure that moves changes one place after the other, and that is no flash.
    /// </summary>
    internal sealed class WholeScreen
    {
        /// <summary>A quarter of what the eye sees sharply at once, in square units of the canvas: 341 x 256 CSS pixels, scaled to 1080 units wide, and WCAG's own share of it.</summary>
        public const float LargeArea = 130_000;

        private const float Cell = 60;
        private const double Together = .05;

        private static readonly Dictionary<ImpactPicture, byte[]> Pictures = new Dictionary<ImpactPicture, byte[]>();
        private static readonly Dictionary<string, float> Tints = new Dictionary<string, float>();
        private static readonly float[] Gray = Enumerable.Range(0, 256).Select(v => Linear(v / 255f)).ToArray();

        private readonly float? _ground;
        private readonly FieldLayout _layout;
        private readonly List<Place> _places = new List<Place>();
        private readonly List<(double At, string Who)> _began = new List<(double, string)>();
        private readonly List<Piece> _over = new List<Piece>();
        private readonly List<(Piece Mark, float Alpha, bool IsOver)> _laid = new List<(Piece, float, bool)>();
        private readonly List<(int Place, int Way, double At)> _turns = new List<(int, int, double)>();
        private float _wasHit, _wasWord;
        private bool _shone;
        public Dictionary<int, string> WHO = new Dictionary<int, string>(); // DBG
        public List<(double At, string Who, int Way)> TURNS = new List<(double, string, int)>(); // DBG
        private string Best(float x, float y) // DBG
        {
            var best = (0f, "none");
            foreach (var sheet in new[] { Effects.Under, Effects.Over })
                for (var i = 0; i < sheet.Count; i++)
                {
                    ref var quad = ref sheet.Quads[i];
                    var (there, hot) = Attacks.At(quad, x - quad.X, (quad.Y - y) / quad.Flat);
                    var light = (there * quad.Light * Of(ImpactRows.TintOf(quad.Element))) + (hot * quad.Core);
                    if (light > best.Item1) best = (light, $"{quad.Element} {quad.Layer} {quad.Cell}");
                }
            return best.Item2;
        }
        public List<string> DBG = new List<string>();
        private int _wereEffects;

        /// <param name="ground">How bright the place is, linear: on a bright one the dark is the flash. Null: the placeholder one, which is dark.</param>
        public WholeScreen(Fight fight, bool isCalm, float? ground, SeenCutIns? seen = null)
        {
            Fight = fight;
            _ground = ground;
            Desk = new Desk(fight);
            _layout = Desk.Field;
            Show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, seen ?? new SeenCutIns(null, _ => { }), effects: Effects = Attacks.Of(fight));
            Show.Fit(_layout);
            (Show.ReducedFlashes, Show.ReducedShake) = (isCalm, isCalm);
            if (isCalm) Desk.Overlay.Calm = .25f;
            for (var x = Cell / 2; x < _layout.Width; x += Cell)
                for (var y = Cell / 2; y < _layout.FieldHeight; y += Cell) _places.Add(new Place(x, y));
        }

        public Fight Fight { get; }
        public Desk Desk { get; }
        public ImpactShow Show { get; }
        public EffectShow Effects { get; }
        public double Now { get; private set; }

        /// <summary>Lights that began within one second, the most there ever were, and which.</summary>
        public int MostBegan { get; private set; }
        public string WhichBegan { get; private set; } = "";

        /// <summary>The largest area that a flash after the second one within one second had, of all that began since the start.</summary>
        public (float Area, double At) LargestThrice()
        {
            // A change is one of many when a large area gets brighter, or darker, within a twentieth of a second.
            var together = new List<(int Place, int Way, double At)>();
            for (int i = 0, from = 0, to = 0; i < _turns.Count; i++)
            {
                while (_turns[from].At < _turns[i].At - Together) from++;
                while (to < _turns.Count && _turns[to].At <= _turns[i].At + Together) to++;
                var count = 0;
                for (var k = from; k < to; k++) if (_turns[k].Way == _turns[i].Way) count++;
                if (count * Cell * Cell >= LargeArea) together.Add(_turns[i]);
            }
            var flashes = new List<double>[_places.Count];
            for (var i = 0; i < flashes.Length; i++) flashes[i] = new List<double>();
            var ways = new int[_places.Count];
            (float, double) largest = (0, 0);
            foreach (var (place, way, at) in together)
            {
                if (ways[place] == way) continue; // the same change going on
                ways[place] = way;
                flashes[place].Add(at);
                if (!IsThrice(flashes[place], at)) continue;
                var area = flashes.Count(f => IsThrice(f, at)) * Cell * Cell;
                if (area > largest.Item1) largest = (area, at);
            }
            return largest;

            // Three times brighter and darker again: the sixth change from the end is still within the second.
            bool IsThrice(List<double> changes, double now) => changes.Count >= 6 && changes[changes.Count - 6] > now - 1;
        }

        /// <summary>How many times a word shone, and how many times the field did after a hit.</summary>
        public int WordsShone { get; private set; }
        public int HitsShone { get; private set; }

        public void Next()
        {
            const float picture = Stage.Picture;
            Fight.Pass(picture);
            Show.Draw(picture);
            Desk.Overlay.Draw(picture);
            while (Show.TakeSound(out _)) { }
            Now += picture;

            _laid.Clear();
            foreach (var group in Desk.Overlay.Sheet.Groups)
            {
                if (!group.On || !(group.Alpha > 0)) continue;
                var isUnder = group.Id == "Dark" || group.Id == "Way";
                if (!isUnder && group.Id != "End" && !group.Id.EndsWith("/Band", StringComparison.Ordinal) && !group.Id.EndsWith("/Light", StringComparison.Ordinal)) continue;
                foreach (var mark in group.Marks)
                    if (mark.On && mark.Kind == PieceKind.Picture && (group.Id != "Way" || mark.Id == "Way/Band"))
                        _laid.Add((new Piece { X = mark.Box.X, Y = mark.Box.Y, Width = mark.Box.Width, Height = mark.Box.Height, Tint = mark.Tint }, group.Alpha * mark.Alpha * Desk.Look.Color(mark.Tint).A, !isUnder));
            }
            _over.Clear();
            _over.AddRange(Show.Over.Where(p => p.Alpha > 0));
            for (var i = 0; i < _places.Count; i++)
                if (_places[i].Turn(BrightnessAt(_places[i].X, _places[i].Y)) is var way && way != 0)
                {
                    _turns.Add((i, way, Now));
                    TURNS.Add((Now, WHO[i] = way > 0 ? Best(_places[i].X, _places[i].Y) : WHO.TryGetValue(i, out var w) ? w : "?", way)); // DBG
                }

            DBG.Add($"DBG {Now:0.00} dark {Show.Field[0].Alpha:0.00} panel {Show.Over[0].Alpha:0.00} {Show.Over[0].Tint} white {Show.Over.Where(p => p.Picture == ImpactPicture.Disc).Sum(p => p.Alpha):0.00} band {Show.Over.Where(p => p.Picture == ImpactPicture.Square && p.Tint == "night" && p.Height < 200).Sum(p => p.Alpha):0.00} square {Show.Field[Show.Field.Length - 2].Alpha:0.00} fx {(Effects.HasScreen ? 1 : 0)} {Effects.Shone} quads {Effects.Over.Count} laid {string.Join(",", _laid.Select(l => l.Mark.Tint + l.Alpha.ToString("0.0")))} at {string.Join(" ", new[] { 200, 540, 900 }.SelectMany(x => new[] { 300, 800, 1200 }.Select(y => BrightnessAt(x, y).ToString("0.00"))))} ups {_turns.Count(t => t.At == Now && t.Way > 0)} downs {_turns.Count(t => t.At == Now && t.Way < 0)}");
            var hit = Show.Field.Concat(Show.Over).Where(p => p.Alpha > 0 && p.Tint != "night" && !p.IsGhost && (p.Picture is ImpactPicture.Burst or ImpactPicture.Edge or ImpactPicture.Disc
                || (p.Width * p.Height > _layout.Width * _layout.FieldHeight / 2 && p.Picture is ImpactPicture.Square or ImpactPicture.Panel))).Select(p => p.Alpha).DefaultIfEmpty(0).Max();
            var word = Desk.Overlay.Sheet.Groups.Where(g => g.On && (g.Id.EndsWith("/Light", StringComparison.Ordinal) || (g.Id == "Glow" && g.Alpha > .3f))).Select(g => g.Alpha).DefaultIfEmpty(0).Max();
            // The light of an element is new when the guard gave it one more.
            if (Effects.Shone != _wereEffects) hit = Math.Max(hit, 1);
            _wereEffects = Effects.Shone;
            if (hit > _wasHit + .05f) _began.Add((Now, "hit"));
            if (word > _wasWord + .05f)
            {
                _began.Add((Now, "word"));
                WordsShone++;
            }
            var screen = Show.Field.Where(p => p.Tint != "night" && p.Picture == ImpactPicture.Square).Sum(p => p.Alpha) + (Effects.HasScreen ? 1 : 0);
            if (screen > 0 && !_shone) HitsShone++;
            _shone = screen > 0;
            (_wasHit, _wasWord) = (hit, word);
            _began.RemoveAll(b => b.At <= Now - 1);
            if (_began.Count > MostBegan) (MostBegan, WhichBegan) = (_began.Count, string.Join(" ", _began.Select(b => $"{b.Who} {b.At:0.00}")));
        }

        private float BrightnessAt(float x, float y)
        {
            var light = _ground ?? (y > _layout.BandTop - 10 ? .078f : y > _layout.BandTop * .55f ? .058f : .035f);
            for (var i = 0; i < Show.Field.Length; i++)
            {
                if (i == ImpactShow.UnderTheFigures) light = Over(Over(light, Effects.Under, x, y), Effects.Over, x, y);
                if (Show.Field[i].Alpha > 0) light = Over(light, Show.Field[i], x, y);
            }
            light *= 1 - Fight.Moment.DarkAtTime(Fight.Clock.Time);
            foreach (var (mark, alpha, isOver) in _laid) if (!isOver && Holds(mark, x, y)) light += (Of(mark.Tint) - light) * alpha;
            foreach (var piece in _over) light = Over(light, piece, x, y);
            foreach (var (mark, alpha, isOver) in _laid) if (isOver && Holds(mark, x, y)) light += (Of(mark.Tint) - light) * alpha;
            return light;
        }

        private static bool Holds(in Piece mark, float x, float y) => x >= mark.X && x < mark.X + mark.Width && y >= mark.Y && y < mark.Y + mark.Height;

        private static float Over(float light, in Piece piece, float x, float y)
        {
            float right = x - piece.X, up = piece.Y - y;
            if (Math.Abs(right) + Math.Abs(up) > piece.Width + piece.Height) return light;
            if (piece.Turn != 0)
            {
                var turn = -piece.Turn * Math.PI / 180;
                (right, up) = ((float)((right * Math.Cos(turn)) - (up * Math.Sin(turn))), (float)((right * Math.Sin(turn)) + (up * Math.Cos(turn))));
            }
            float u = (right / piece.Width) + .5f, v = (up / piece.Height) + .5f;
            if (u < 0 || u >= 1 || v < 0 || v >= 1) return light;
            if (!Pictures.TryGetValue(piece.Picture, out var picture)) Pictures.Add(piece.Picture, picture = Painter.Paint(piece.Picture));
            var (width, height) = Painter.SizeOf(piece.Picture);
            var at = (((int)(v * height) * width) + (int)(u * width)) * 4;
            var alpha = picture[at + 3] / 255f * piece.Alpha;
            return light + (((Gray[picture[at]] * Of(piece.Tint)) - light) * alpha);
        }

        /// <summary>As the shader does it: light is added, and only the dark takes some away.</summary>
        private static float Over(float light, EffectSheet sheet, float x, float y)
        {
            for (var i = 0; i < sheet.Count; i++)
            {
                ref var quad = ref sheet.Quads[i];
                float right = x - quad.X, up = (quad.Y - y) / quad.Flat;
                if (Math.Abs(right) + Math.Abs(up) > quad.Width + quad.Height) continue;
                var (there, hot) = Attacks.At(quad, right, up);
                var tint = Of(ImpactRows.TintOf(quad.Element));
                light = (light * (1 - Math.Min(1, there * quad.Cover))) + (tint * quad.Light * there) + ((tint + ((1 - tint) * .65f)) * quad.Core * hot);
            }
            return light;
        }

        private static float Of(string tint)
        {
            if (Tints.TryGetValue(tint, out var known)) return known;
            var color = Desk.Look.Color(tint);
            return Tints[tint] = (.2126f * Linear(color.R)) + (.7152f * Linear(color.G)) + (.0722f * Linear(color.B));
        }

        private static float Linear(float value) => value <= .04045f ? value / 12.92f : (float)Math.Pow((value + .055f) / 1.055f, 2.4);

        /// <summary>One place of the glass. A turn: at least a tenth brighter or darker than where it last turned, and the darker one below .8.</summary>
        private sealed class Place
        {
            private float _far = -1;
            private int _way;

            public Place(float x, float y) => (X, Y) = (x, y);

            public float X { get; }
            public float Y { get; }

            /// <returns>1: it got brighter now, -1: darker, 0: neither.</returns>
            public int Turn(float light)
            {
                if (_far < 0)
                {
                    _far = light;
                    return 0;
                }
                if (_way >= 0 && light < _far - .1f && light < .8f) (_way, _far) = (-1, light);
                else if (_way <= 0 && light > _far + .1f && _far < .8f) (_way, _far) = (1, light);
                else
                {
                    _far = _way > 0 ? Math.Max(_far, light) : _way < 0 ? Math.Min(_far, light) : _far;
                    return 0;
                }
                return _way;
            }
        }
    }
}
