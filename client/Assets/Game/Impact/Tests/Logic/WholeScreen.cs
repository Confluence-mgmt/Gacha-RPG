using System;
using System.Collections.Concurrent;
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

        private static readonly ConcurrentDictionary<ImpactPicture, byte[]> Pictures = new ConcurrentDictionary<ImpactPicture, byte[]>();
        private static readonly ConcurrentDictionary<string, float> Tints = new ConcurrentDictionary<string, float>();
        private static readonly float[] Gray = Enumerable.Range(0, 256).Select(v => Linear(v / 255f)).ToArray();

        private readonly float?[] _grounds;
        private readonly FieldLayout _layout;
        private readonly List<Place[]> _places = new List<Place[]>(); // each one on every ground
        private readonly List<(double At, string Who)> _began = new List<(double, string)>();
        private readonly List<Piece> _over = new List<Piece>();
        private readonly List<(Piece Mark, float Alpha, bool IsOver)> _laid = new List<(Piece, float, bool)>();
        private readonly List<(int Place, int Way, double At)>[] _turns; // on every ground
        private readonly float[] _black, _part, _blackBefore, _partBefore;
        private readonly float[] _x, _y; // where in the field each place looks, while the camera is near
        private bool _isOver;
        private readonly int _rows;
        private float _wasHit, _wasWord;
        private bool _shone;
        private Game.BattleOverlay.Sheet? _sheet;
        private Game.BattleOverlay.Group[] _covering = Array.Empty<Game.BattleOverlay.Group>(), _shining = Array.Empty<Game.BattleOverlay.Group>();
        private int _wereEffects;

        /// <param name="ground">How bright the place is, linear: on a bright one the dark is the flash. Null: the placeholder one, which is dark.</param>
        public WholeScreen(Fight fight, bool isCalm, float? ground, SeenCutIns? seen = null) : this(fight, isCalm, new[] { ground }, seen) { }

        /// <param name="grounds">The same fight on several ones at once.</param>
        public WholeScreen(Fight fight, bool isCalm, float?[] grounds, SeenCutIns? seen = null)
        {
            Fight = fight;
            _grounds = grounds;
            _turns = grounds.Select(_ => new List<(int, int, double)>()).ToArray();
            Desk = new Desk(fight);
            _layout = Desk.Field;
            Show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, seen ?? new SeenCutIns(null, _ => { }), effects: Effects = Attacks.Of(fight));
            Show.Fit(_layout);
            (Show.ReducedFlashes, Show.ReducedShake) = (isCalm, isCalm);
            if (isCalm) Desk.Overlay.Calm = .25f;
            for (var x = Cell / 2; x < _layout.Width; x += Cell)
                for (var y = Cell / 2; y < _layout.FieldHeight; y += Cell) _places.Add(grounds.Select(_ => new Place(x, y)).ToArray());
            _rows = _places.Count(p => p[0].X == _places[0][0].X);
            (_black, _part) = (new float[_places.Count], new float[_places.Count]);
            (_x, _y) = (new float[_places.Count], new float[_places.Count]);
            (_blackBefore, _partBefore) = (Enumerable.Repeat(-1f, _places.Count).ToArray(), new float[_places.Count]);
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
        /// <param name="most">So many changes are one too many. Six are the end of the third flash, seven the begin of the fourth.</param>
        public (float Area, double At) LargestThrice(int ground = 0, int most = 6)
        {
            var turns = _turns[ground];
            // A change is one of many when a large area gets brighter, or darker, within a twentieth of a second.
            var together = new List<(int Place, int Way, double At)>();
            for (int i = 0, from = 0, to = 0; i < turns.Count; i++)
            {
                while (turns[from].At < turns[i].At - Together) from++;
                while (to < turns.Count && turns[to].At <= turns[i].At + Together) to++;
                var count = 0;
                for (var k = from; k < to; k++) if (turns[k].Way == turns[i].Way) count++;
                if (count * Cell * Cell >= LargeArea) together.Add(turns[i]);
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
            bool IsThrice(List<double> changes, double now) => changes.Count >= most && changes[changes.Count - most] > now - 1;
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
            if (_sheet != Desk.Overlay.Sheet)
            {
                _sheet = Desk.Overlay.Sheet;
                _covering = _sheet.Groups.Where(g => g.Id is "Dark" or "Way" or "End" || g.Id.EndsWith("/Band", StringComparison.Ordinal) || g.Id.EndsWith("/Light", StringComparison.Ordinal)).ToArray();
                _shining = _sheet.Groups.Where(g => g.Id == "Glow" || g.Id.EndsWith("/Light", StringComparison.Ordinal)).ToArray();
            }
            foreach (var group in _covering)
            {
                if (!group.On || !(group.Alpha > 0)) continue;
                var isUnder = group.Id == "Dark" || group.Id == "Way";
                foreach (var mark in group.Marks)
                    if (mark.On && mark.Kind == PieceKind.Picture && (group.Id != "Way" || mark.Id == "Way/Band"))
                        _laid.Add((new Piece { X = mark.Box.X, Y = mark.Box.Y, Width = mark.Box.Width, Height = mark.Box.Height, Tint = mark.Tint }, group.Alpha * mark.Alpha * Desk.Look.Color(mark.Tint).A, !isUnder));
            }
            _over.Clear();
            foreach (var piece in Show.Over)
                if (piece.Alpha > 0) _over.Add(piece);
            // Everything that lies over the ground takes a part of it away and adds something, so one look is enough for all grounds.
            Look();
            for (var i = 0; i < _places.Count; i++)
            {
                // The same light as in the picture before cannot turn.
                if (_black[i] == _blackBefore[i] && _part[i] == _partBefore[i] && Fight.Gate.View.Is(_viewBefore)) continue;
                (_blackBefore[i], _partBefore[i]) = (_black[i], _part[i]);
                for (var g = 0; g < _grounds.Length; g++)
                    if (_places[i][g].Turn(_black[i] + (_part[i] * (_grounds[g] ?? Placeholder(Fight.Gate.View.InField(0, _places[i][g].Y).Y)))) is var way && way != 0) _turns[g].Add((i, way, Now));
            }

            _viewBefore = Fight.Gate.View;
            float hit = 0, word = 0, screen = Effects.HasScreen ? 1 : 0;
            foreach (var piece in Show.Field)
            {
                if (IsLight(piece)) hit = Math.Max(hit, piece.Alpha);
                if (piece.Alpha > 0 && piece.Picture == ImpactPicture.Square && piece.Tint != "night") screen += piece.Alpha;
            }
            foreach (var piece in _over)
                if (IsLight(piece)) hit = Math.Max(hit, piece.Alpha);
            foreach (var group in _shining)
                if (group.On && (group.Id != "Glow" || group.Alpha > .3f)) word = Math.Max(word, group.Alpha);
            // The light of an element is new when the guard gave it one more.
            if (Effects.Shone != _wereEffects) hit = Math.Max(hit, 1);
            _wereEffects = Effects.Shone;
            if (hit > _wasHit + .05f) _began.Add((Now, "hit"));
            if (word > _wasWord + .05f)
            {
                _began.Add((Now, "word"));
                WordsShone++;
            }
            if (screen > 0 && !_shone) HitsShone++;
            _shone = screen > 0;
            (_wasHit, _wasWord) = (hit, word);
            _began.RemoveAll(b => b.At <= Now - 1);
            if (_began.Count > MostBegan) (MostBegan, WhichBegan) = (_began.Count, string.Join(" ", _began.Select(b => $"{b.Who} {b.At:0.00}")));
        }

        private FieldView _viewBefore;

        /// <summary>The enemy himself, for whoever is struck gets dark, and what is laid round him: with his real shape, as Glass has it. A figure alone does not count here: it moves.</summary>
        private void Struck()
        {
            foreach (var figure in Fight.Figures)
            {
                var look = Show.LookOf(figure.Unit.Index);
                if (look.IsNothing) continue;
                var place = Fight.PlaceSeen(_layout, figure);
                float middle = place.FeetY - (place.Height / 2), size = StruckShow.HaloLarge;
                if (look.Halo > 0) Lay(new Piece { Picture = ImpactPicture.Glow, X = place.X, Y = middle, Width = place.Width * size, Height = place.Height * size, Alpha = look.Halo, Shade = StruckShow.HaloShade, Tint = "night" });
                var shape = figure.IsGiant ? .75f : 1; // his frame is wider than he is
                Lay(new Piece { Picture = ImpactPicture.Square, X = place.X, Y = middle, Width = place.Width * shape, Height = place.Height, Alpha = look.Dark, Shade = StruckShow.DarkShade, Tint = "night" });
            }
        }

        /// <summary>Heroes with score sheets play them here, as in the game.</summary>
        public WholeScreen WithSheets()
        {
            var motion = new Game.Motion.MotionShow(Fight, Fights.Config, SheetStage.SheetsOf, text => throw new InvalidOperationException(text));
            Bodies = new Game.Motion.BodyShow(Fight, motion, SheetStage.SheetsOf) { ReducedFlashes = Show.ReducedFlashes };
            Bodies.Fit(_layout, 1);
            Show.Follow(motion, Bodies);
            return this;
        }

        /// <summary>And her cut-ins are painted, all three.</summary>
        public WholeScreen WithPaintings()
        {
            Show.Hang("u01", Paintings.AllThree());
            return this;
        }

        public Game.Motion.BodyShow? Bodies { get; private set; }

        private bool IsLight(in Piece p) => p.Alpha > 0 && !p.IsGhost && p.Layer == null && p.Tint != "night" && (p.Picture is ImpactPicture.Burst or ImpactPicture.Edge or ImpactPicture.Disc
            || (p.Width * p.Height > _layout.Width * _layout.FieldHeight / 2 && p.Picture is ImpactPicture.Square or ImpactPicture.Panel));

        private float Placeholder(float y) => y > _layout.BandTop - 10 ? .078f : y > _layout.BandTop * .55f ? .058f : .035f;

        /// <summary>For each place what is there on a black ground, and how much of a brighter one comes through. Each piece only where it reaches.</summary>
        private void Look()
        {
            var view = Fight.Gate.View;
            for (var i = 0; i < _places.Count; i++)
            {
                (_black[i], _part[i]) = (0, 1);
                (_x[i], _y[i]) = view.InField(_places[i][0].X, _places[i][0].Y);
            }
            for (var i = 0; i < Show.Field.Length; i++)
            {
                if (i == ImpactShow.UnderTheFigures)
                {
                    Lay(Effects.Under);
                    Lay(Effects.Over);
                }
                if (Show.Field[i].Alpha > 0) Lay(Show.Field[i]);
            }
            Struck();
            var stays = 1 - Fight.WayDark; // as BattleStage draws it
            for (var i = 0; i < _places.Count; i++) (_black[i], _part[i]) = (_black[i] * stays, _part[i] * stays);
            foreach (var (mark, alpha, isOver) in _laid) if (!isOver) LayMark(mark, alpha);
            for (var i = 0; i < _places.Count; i++) (_x[i], _y[i]) = (_places[i][0].X, _places[i][0].Y); // these lie over the field
            _isOver = true;
            foreach (var piece in _over) Lay(piece);
            _isOver = false;
            foreach (var (mark, alpha, isOver) in _laid) if (isOver) LayMark(mark, alpha);
        }

        private void Mix(int i, float light, float alpha)
        {
            _black[i] += (light - _black[i]) * alpha;
            _part[i] *= 1 - alpha;
        }

        private void LayMark(in Piece mark, float alpha)
        {
            var light = Of(mark.Tint);
            for (var i = 0; i < _places.Count; i++)
            {
                var place = _places[i][0];
                if (place.X >= mark.X && place.X < mark.X + mark.Width && place.Y >= mark.Y && place.Y < mark.Y + mark.Height) Mix(i, light, alpha);
            }
        }

        /// <summary>The columns and rows of places that something of this size can reach.</summary>
        private (int Left, int Right, int Top, int Bottom) Reach(float x, float y, float width, float height)
        {
            if (!_isOver) ((x, y), width, height) = (Fight.Gate.View.OnGlass(x, y), width * Fight.Gate.View.Zoom, height * Fight.Gate.View.Zoom);
            // The middle of a place is half a cell away from its edge. A little more, for what floats round off.
            var far = ((float)Math.Sqrt((width * width) + (height * height)) / 2) + .01f;
            return (Math.Max(0, (int)Math.Ceiling(((x - far) / Cell) - .5f)), Math.Min((_places.Count / _rows) - 1, (int)Math.Floor(((x + far) / Cell) - .5f)),
                Math.Max(0, (int)Math.Ceiling(((y - far) / Cell) - .5f)), Math.Min(_rows - 1, (int)Math.Floor(((y + far) / Cell) - .5f)));
        }

        private void Lay(in Piece piece)
        {
            var (left, right, top, bottom) = Reach(piece.X, piece.Y, piece.Width, piece.Height);
            if (left > right || top > bottom) return; // a spark between the places
            if (piece.Layer != null)
            {
                LayPainting(piece, left, right, top, bottom);
                return;
            }
            var picture = Pictures.GetOrAdd(piece.Picture, one => Painter.Paint(one));
            var (width, height) = Painter.SizeOf(piece.Picture);
            var tint = piece.Shade == 0 ? Of(piece.Tint) : ImpactRows.LightOf(piece.Shade);
            var turn = -piece.Turn * Math.PI / 180;
            double cos = Math.Cos(turn), sin = Math.Sin(turn);
            for (var c = left; c <= right; c++)
                for (var r = top; r <= bottom; r++)
                {
                    var i = (c * _rows) + r;
                    float along = _x[i] - piece.X, up = piece.Y - _y[i];
                    float u = ((float)((along * cos) - (up * sin)) / piece.Width) + .5f, v = ((float)((along * sin) + (up * cos)) / piece.Height) + .5f;
                    if (!(u >= 0) || u >= 1 || !(v >= 0) || v >= 1) continue;
                    var at = (((int)(v * height) * width) + (int)(u * width)) * 4;
                    Mix(i, Gray[picture[at]] * tint, picture[at + 3] / 255f * piece.Alpha);
                }
        }

        /// <summary>As coarse as its light is written, which is finer than the places here.</summary>
        private void LayPainting(in Piece piece, int left, int right, int top, int bottom)
        {
            if (!piece.Shows(out var box, out _)) return;
            const int fine = ShowcaseLayer.Fine;
            for (var c = left; c <= right; c++)
                for (var r = top; r <= bottom; r++)
                {
                    var i = (c * _rows) + r;
                    if (_x[i] < box.Left || _x[i] >= box.Right || _y[i] < box.Top || _y[i] >= box.Bottom) continue;
                    int across = (int)((((_x[i] - piece.X) / piece.Width) + .5f) * fine), up = (int)((((piece.Y - _y[i]) / piece.Height) + .5f) * fine);
                    var at = ((Math.Min(fine - 1, up) * fine) + Math.Min(fine - 1, across)) * 2;
                    var there = piece.Layer!.Light[at];
                    if (there > 0) Mix(i, piece.Layer.Light[at + 1] / there * ImpactRows.LightOf(piece.Shade), there * piece.Alpha);
                }
        }

        /// <summary>As the shader does it: light is added, and the dark and the stone of the earth take some away.</summary>
        private void Lay(EffectSheet sheet)
        {
            for (var q = 0; q < sheet.Count; q++)
            {
                ref var quad = ref sheet.Quads[q];
                var (left, right, top, bottom) = Reach(quad.X, quad.Y, quad.Width, quad.Height);
                if (left > right || top > bottom) continue;
                var tint = Of(ImpactRows.TintOf(quad.Element));
                var angle = -quad.Turn * (float)Math.PI / 180;
                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                for (var c = left; c <= right; c++)
                    for (var r = top; r <= bottom; r++)
                    {
                        var i = (c * _rows) + r;
                        var (there, hot) = Attacks.At(quad, _x[i] - quad.X, (quad.Y - _y[i]) / quad.Flat, cos, sin);
                        if (there <= 0 && hot <= 0) continue;
                        var stays = 1 - Math.Min(EffectSheet.HidesAtMost, there * quad.Cover);
                        _black[i] = (_black[i] * stays) + (tint * quad.Light * there) + ((tint + ((1 - tint) * .65f)) * quad.Core * hot);
                        _part[i] *= stays;
                    }
            }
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
