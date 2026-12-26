using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using PieceKind = Game.UiKit.PieceKind;
using Desk = Game.BattleOverlay.Tests.Desk;

namespace Game.Impact.Tests
{
    /// <summary>
    /// A fight as a player has it before his eyes: the ground, the hits, the cut-ins and what the overlay lays over them, in one place. It counts
    /// flashes twice over: by the light that somebody switches on, and by how bright each place of the glass really is (WCAG 2.3.1).
    /// </summary>
    internal sealed class WholeScreen
    {
        /// <summary>A quarter of what the eye sees sharply at once, in square units of the canvas: 341 x 256 CSS pixels, scaled to 1080 units wide, and WCAG's own share of it.</summary>
        public const float LargeArea = 130_000;

        private const float Cell = 60;

        private static readonly Dictionary<ImpactPicture, byte[]> Pictures = new Dictionary<ImpactPicture, byte[]>();

        private readonly bool _isBright;
        private readonly FieldLayout _layout;
        private readonly List<Place> _places = new List<Place>();
        private readonly List<(double At, string Who)> _began = new List<(double, string)>();
        private readonly List<(Piece Mark, float Alpha, bool IsOver)> _laid = new List<(Piece, float, bool)>();
        private float _wasHit, _wasWord;
        private bool _shone;

        /// <param name="isBright">On a bright ground, where the dark is the flash. The placeholder one is dark.</param>
        public WholeScreen(Fight fight, bool isCalm, bool isBright, SeenCutIns? seen = null)
        {
            Fight = fight;
            _isBright = isBright;
            Desk = new Desk(fight);
            _layout = Desk.Field;
            Show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, seen ?? new SeenCutIns(null, _ => { }));
            Show.Fit(_layout);
            (Show.ReducedFlashes, Show.ReducedShake) = (isCalm, isCalm);
            if (isCalm) Desk.Overlay.Calm = .25f;
            for (var x = Cell / 2; x < _layout.Width; x += Cell)
                for (var y = Cell / 2; y < _layout.FieldHeight; y += Cell) _places.Add(new Place(x, y));
        }

        public Fight Fight { get; }
        public Desk Desk { get; }
        public ImpactShow Show { get; }
        public double Now { get; private set; }

        /// <summary>Lights that began within one second, the most there ever were, and which.</summary>
        public int MostBegan { get; private set; }
        public string WhichBegan { get; private set; } = "";

        /// <summary>The largest area that was brighter and darker again three times within one second.</summary>
        public float LargestThrice { get; private set; }
        public double ThriceAt { get; private set; }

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
            foreach (var place in _places) place.Add(BrightnessAt(place.X, place.Y), Now);
            var thrice = _places.Count(p => p.Turns >= 6) * Cell * Cell;
            if (thrice > LargestThrice) (LargestThrice, ThriceAt) = (thrice, Now);

            var hit = Show.Field.Concat(Show.Over).Where(p => p.Alpha > 0 && p.Tint != "night" && !p.IsGhost && (p.Picture is ImpactPicture.Burst or ImpactPicture.Edge or ImpactPicture.Disc
                || (p.Width * p.Height > _layout.Width * _layout.FieldHeight / 2 && p.Picture is ImpactPicture.Square or ImpactPicture.Panel))).Select(p => p.Alpha).DefaultIfEmpty(0).Max();
            var word = Desk.Overlay.Sheet.Groups.Where(g => g.On && g.Id.EndsWith("/Light", StringComparison.Ordinal)).Select(g => g.Alpha).DefaultIfEmpty(0).Max();
            if (hit > _wasHit + .05f) _began.Add((Now, "hit"));
            if (word > _wasWord + .05f)
            {
                _began.Add((Now, "word"));
                WordsShone++;
            }
            var screen = Show.Field.Where(p => p.Tint != "night" && p.Picture == ImpactPicture.Square).Sum(p => p.Alpha);
            if (screen > 0 && !_shone) HitsShone++;
            _shone = screen > 0;
            (_wasHit, _wasWord) = (hit, word);
            _began.RemoveAll(b => b.At <= Now - 1);
            if (_began.Count > MostBegan) (MostBegan, WhichBegan) = (_began.Count, string.Join(" ", _began.Select(b => $"{b.Who} {b.At:0.00}")));
        }

        private float BrightnessAt(float x, float y)
        {
            var light = _isBright ? .45f : y > _layout.BandTop - 10 ? .078f : y > _layout.BandTop * .55f ? .058f : .035f;
            foreach (var piece in Show.Field) light = Over(light, piece, x, y);
            light *= 1 - Fight.Moment.DarkAtTime(Fight.Clock.Time);
            foreach (var (mark, alpha, isOver) in _laid) if (!isOver && Holds(mark, x, y)) light += (Of(mark.Tint) - light) * alpha;
            foreach (var piece in Show.Over) light = Over(light, piece, x, y);
            foreach (var (mark, alpha, isOver) in _laid) if (isOver && Holds(mark, x, y)) light += (Of(mark.Tint) - light) * alpha;
            return light;
        }

        private static bool Holds(in Piece mark, float x, float y) => x >= mark.X && x < mark.X + mark.Width && y >= mark.Y && y < mark.Y + mark.Height;

        private static float Over(float light, in Piece piece, float x, float y)
        {
            if (!(piece.Alpha > 0)) return light;
            float right = x - piece.X, up = piece.Y - y;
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
            return light + (((Linear(picture[at] / 255f) * Of(piece.Tint)) - light) * alpha);
        }

        private static float Of(string tint)
        {
            var color = Desk.Look.Color(tint);
            return (.2126f * Linear(color.R)) + (.7152f * Linear(color.G)) + (.0722f * Linear(color.B));
        }

        private static float Linear(float value) => value <= .04045f ? value / 12.92f : (float)Math.Pow((value + .055f) / 1.055f, 2.4);

        /// <summary>One place of the glass. A turn: at least a tenth brighter or darker than where it last turned, and the darker one below .8.</summary>
        private sealed class Place
        {
            private readonly Queue<double> _turns = new Queue<double>();
            private float _far = -1;
            private int _way;

            public Place(float x, float y) => (X, Y) = (x, y);

            public float X { get; }
            public float Y { get; }
            public int Turns => _turns.Count;

            public void Add(float light, double now)
            {
                while (_turns.Count > 0 && _turns.Peek() <= now - 1) _turns.Dequeue();
                if (_far < 0) _far = light;
                else if (_way >= 0 && light < _far - .1f && light < .8f) Turn(-1, light, now);
                else if (_way <= 0 && light > _far + .1f && _far < .8f) Turn(1, light, now);
                else if (_way > 0) _far = Math.Max(_far, light);
                else if (_way < 0) _far = Math.Min(_far, light);
            }

            private void Turn(int way, float light, double now)
            {
                _turns.Enqueue(now);
                (_way, _far) = (way, light);
            }
        }
    }
}
