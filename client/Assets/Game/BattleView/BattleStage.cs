using System;
using Game.App;
using Game.Sim;
using UnityEngine;

namespace Game.BattleView
{
    /// <summary>Puts the figures of a Fight in front of the camera. Where, how large and in which pose is decided in BattleView/Logic.</summary>
    internal sealed class BattleStage : IDisposable
    {
        private const float StrikeTicks = 7, FarMilli = 4_000;
        private const float BarWidth = 140, GiantBarWidth = 260, BarHeight = 14, BarGap = 22, WalkIn = 150;
        // The way to the next battle, docs/REFERENCE_TOUR.md: START on the right, the last battle on the left.
        private const float LineAt = 0.56f, LineFrom = 990, LineTo = 90;
        // sortingOrder is a short: 32,767 is the end. A figure has FigurePlace.Sorting, up to 10,019.
        private const int BehindAll = -10, Shadows = 0, Hits = 15_000, Bars = 16_000, Dark = 20_000, Way = 21_000, Under = 25_000;

        private static readonly Color Sky = new Color(0.17f, 0.21f, 0.31f), Far = new Color(0.23f, 0.27f, 0.36f), Ground = new Color(0.29f, 0.31f, 0.34f);
        private static readonly Color Below = new Color(0.07f, 0.09f, 0.14f);
        private static readonly Color BarBack = new Color(0.05f, 0.06f, 0.09f), Ours = new Color(0.45f, 0.86f, 0.46f), Theirs = new Color(0.93f, 0.36f, 0.32f);

        private readonly PlainPictures _pictures;
        private readonly Material _pixels;
        private readonly Camera _camera;
        private readonly Transform _root;
        private readonly SpriteRenderer _far, _ground, _below, _dark, _line, _start, _last, _mark;
        private readonly Shown[] _shown;
        private readonly (SpriteRenderer Dot, SpriteRenderer Line)[] _hits = new (SpriteRenderer, SpriteRenderer)[Fight.MostStrikes];
        private readonly Fight _fight;
        private readonly PlacePainter _place;
        private FieldLayout _layout = null!;

        public BattleStage(SceneFrame frame, Fight fight, PlainPictures pictures, Place place, bool hasCaptain)
        {
            _fight = fight;
            _pictures = pictures;
            _camera = frame.Camera;
            _camera.backgroundColor = Sky;
            _root = new GameObject("Stage").transform;
            _root.SetParent(frame.transform, false);
            _far = pictures.Put("Far", _root, pictures.Bar, BehindAll);
            _ground = pictures.Put("Ground", _root, pictures.Bar, BehindAll + 1);
            _dark = pictures.Put("Dark", _root, pictures.Bar, Dark);
            _line = pictures.Put("Way", _root, pictures.Bar, Way);
            _start = pictures.Put("Start", _root, pictures.Dot, Way + 1);
            _last = pictures.Put("Last battle", _root, pictures.Dot, Way + 1);
            _mark = pictures.Put("Mark", _root, pictures.Dot, Way + 2);
            _below = pictures.Put("Below", frame.transform, pictures.Bar, Under); // it stands still when the field shakes
            _place = PlacePainter.Make(place, fight, pictures, frame.transform, _root); // it lies over the plain far side and ground, which stay when it has no pictures
            _far.color = Far;
            _ground.color = Ground;
            _below.color = Below;
            _dark.enabled = false; // as it is made, it is a white sheet over the whole field: Draw says when it is there, and how dark
            // Lies in Resources, so every build has it.
            _pixels = new Material(Resources.Load<Shader>("Figures"));
            _shown = new Shown[fight.Figures.Count];
            for (var i = 0; i < _shown.Length; i++) _shown[i] = new Shown(fight, fight.Figures[i], hasCaptain, pictures, _pixels, _root);
            foreach (var figure in fight.Figures) figure.Veiled += DrawAgain;
            for (var i = 0; i < _hits.Length; i++) _hits[i] = (pictures.Put("Hit", _root, pictures.Dot, Hits), pictures.Put("Line", _root, pictures.Bar, Hits));
        }

        /// <summary>The small bars over the figures, and the line between two battles.</summary>
        public bool WithPlainSigns { get; set; } = true;

        /// <summary>The lights and lines of the hits.</summary>
        public bool WithPlainHits { get; set; } = true;

        /// <summary>Everything in the field. Its zero is the middle of the screen.</summary>
        public Transform Root => _root;

        /// <summary>What one figure is drawn under.</summary>
        public Transform HolderOf(int figure) => _shown[figure].Holder;

        /// <summary>For a new size of the screen.</summary>
        public void Fit(FieldLayout layout)
        {
            _layout = layout;
            _camera.orthographicSize = layout.Height / 2 / PlainPictures.PixelsPerUnit;
            Fill(_far, layout.BandTop * 0.55f, layout.BandTop);
            Fill(_ground, layout.BandTop - 10, layout.FieldHeight + FieldLayout.GoesOnBelow);
            Fill(_dark, -FieldLayout.GoesOnAbove, layout.FieldHeight + FieldLayout.GoesOnBelow);
            Fill(_below, layout.FieldHeight, layout.Height);
            _place.Fit(layout);
        }

        public void Draw()
        {
            var time = _fight.Clock.Time;
            foreach (var one in _shown) Draw(one, time);
            var strikes = _fight.Strikes;
            for (var i = 0; i < _hits.Length; i++)
            {
                var age = WithPlainHits && i < strikes.Count ? (float)(time - strikes[i].Since) / StrikeTicks : 1;
                _hits[i].Dot.enabled = age < 1;
                _hits[i].Line.enabled = false;
                if (age < 1) Draw(strikes[i], age, _hits[i].Dot, _hits[i].Line);
            }
            DrawWay(time);
        }

        public void Dispose()
        {
            foreach (var figure in _fight.Figures) figure.Veiled -= DrawAgain;
            _pictures.Dispose();
            UnityEngine.Object.Destroy(_pixels);
        }

        private void DrawAgain(Figure figure)
        {
            if (_layout != null) Draw(_shown[figure.Unit.Index], _fight.Clock.Time);
        }

        private void Draw(Shown one, double time)
        {
            var figure = one.Figure;
            var late = time - figure.Late;
            var opacity = figure.OpacityAt(late) * (1 - figure.Veil);
            var visible = opacity > 0;
            if (one.Holder.gameObject.activeSelf != visible) one.Holder.gameObject.SetActive(visible);
            var arrival = figure.ArrivalAt(time);
            var withLight = !figure.IsEnemy && arrival >= 0 && arrival < 1;
            var withBar = visible && WithPlainSigns && figure.Unit.Alive;
            one.Light.enabled = withLight;
            one.BarBack.enabled = one.BarFill.enabled = withBar;
            // The party walks in from its own side. Only here: whoever asks Fight.Place gets where it really stands.
            var place = _fight.Place(_layout, figure);
            var (feetX, feetY) = FieldLayout.OnPixels(place.X + figure.AsideX + (withLight ? WalkIn * (1 - arrival) * (1 - arrival) : 0), place.FeetY + figure.AsideY, _camera.pixelHeight / _layout.Height);
            var feet = At(feetX, feetY);
            one.Holder.localPosition = feet;
            one.Holder.localScale = new Vector3(place.Flipped ? -place.Scale : place.Scale, place.Scale, 1);
            one.Shadow.transform.localPosition = feet;
            // He is where he stands also while nobody sees him: behind a cut-in he kept the place of before.
            if (!visible && !withLight)
            {
                one.Shadow.enabled = false;
                return;
            }
            var (pose, ticks) = figure.ShownAt(late);
            one.Look.Show(new FigureShot(withLight ? Pose.Move : pose, ticks, figure.IsHelpless, opacity, place.Sorting));

            var (shadowWide, shadowHigh, dark) = PlaceView.ShadowOf(place, opacity, one.Look is IOwnShadow);
            one.Shadow.enabled = dark > 0;
            one.Shadow.transform.localScale = Size(shadowWide, shadowHigh);
            one.Shadow.color = new Color(0, 0, 0, dark);
            if (withLight)
            {
                one.Light.transform.localPosition = At(place.X, place.FeetY);
                one.Light.transform.localScale = Size(place.Height * (0.4f + arrival), place.Height * (0.4f + arrival) * 0.35f);
                one.Light.color = new Color(1, 0.96f, 0.8f, 0.9f * (1 - arrival));
            }
            if (!withBar) return;

            place = _fight.PlaceSeen(_layout, figure); // the look has just been drawn, and may have led him somewhere
            var width = figure.IsGiant ? GiantBarWidth : BarWidth;
            one.BarBack.transform.localPosition = At(place.X - (width / 2) - 3, place.HeadY - BarGap);
            one.BarBack.transform.localScale = Size(width + 6, BarHeight + 6);
            one.BarBack.color = Clear(BarBack, opacity);
            one.BarFill.transform.localPosition = At(place.X - (width / 2), place.HeadY - BarGap);
            one.BarFill.transform.localScale = Size(width * figure.HealthShare, BarHeight);
            one.BarFill.color = Clear(figure.IsEnemy ? Theirs : Ours, opacity);
        }

        private void Draw(in Strike strike, float age, SpriteRenderer dot, SpriteRenderer line)
        {
            Figure source = _fight.Figures[strike.Source], target = _fight.Figures[strike.Target];
            FigurePlace from = _fight.PlaceSeen(_layout, source), to = _fight.PlaceSeen(_layout, target);
            Vector3 start = At(from.X, from.FeetY - (from.Height / 2)), end = At(to.X, to.FeetY - (to.Height / 2));
            var tint = PlainLooks.Flashed(PlainLooks.Of(strike.Element), 0.5f);
            var missed = (strike.Flags & HitFlags.Missed) != 0;
            var color = new Color(tint.R, tint.G, tint.B, (missed ? 0.3f : 0.9f) * (1 - age));
            var size = ((strike.Flags & HitFlags.Critical) != 0 ? 190 : 120) * (0.5f + (0.7f * age));
            dot.transform.localPosition = end;
            dot.transform.localScale = Size(size, size);
            dot.color = color;

            // Somebody far away: a line says who it was.
            var blend = _fight.Clock.Blend;
            line.enabled = Mathf.Abs(source.XAt(blend) - target.XAt(blend)) > FarMilli;
            if (!line.enabled) return;
            var way = end - start;
            line.transform.localPosition = start;
            line.transform.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
            line.transform.localScale = new Vector3(way.magnitude, 0.12f * (1 - age), 1);
            line.color = color;
        }

        private void DrawWay(double time)
        {
            var moment = _fight.Moment;
            var dark = _fight.WayDark;
            _dark.enabled = dark > 0;
            _dark.color = new Color(0, 0, 0, dark);
            var solid = WithPlainSigns ? moment.LineAtTime(time) : 0;
            _line.enabled = _start.enabled = _last.enabled = _mark.enabled = solid > 0;
            if (solid <= 0) return;
            // On a tablet it stays in the middle, as wide as on a phone.
            // 298 under the top at 1871 high. A taller phone has more field, and a notch, over it.
            var y = _layout.BandTop * LineAt;
            var left = (_layout.Width - SceneFrame.CanvasSize.x) / 2;
            _line.transform.localPosition = At(left + LineTo, y);
            _line.transform.localScale = Size(LineFrom - LineTo, 6);
            _line.color = Clear(new Color(0.6f, 0.7f, 0.85f), solid);
            Dot(_start, left + LineFrom, y, 64, Clear(new Color(0.45f, 0.75f, 0.95f), solid));
            Dot(_last, left + LineTo, y, 84, Clear(new Color(0.93f, 0.3f, 0.28f), solid));
            Dot(_mark, left + LineFrom + ((LineTo - LineFrom) * moment.MarkAtTime(time)), y, 44, Clear(Color.white, solid));
        }

        private void Dot(SpriteRenderer dot, float x, float y, float size, Color color)
        {
            dot.transform.localPosition = At(x, y);
            dot.transform.localScale = Size(size, size);
            dot.color = color;
        }

        private static Color Clear(Color color, float opacity) => new Color(color.r, color.g, color.b, color.a * opacity);

        /// <summary>From the top left of the canvas to the space of the camera, whose middle is the middle of the screen.</summary>
        private Vector3 At(float x, float y) => new Vector3(x - (_layout.Width / 2), (_layout.Height / 2) - y, 0) / PlainPictures.PixelsPerUnit;

        private static Vector3 Size(float width, float height) => new Vector3(width / PlainPictures.PixelsPerUnit, height / PlainPictures.PixelsPerUnit, 1);

        private void Fill(SpriteRenderer area, float top, float bottom)
        {
            area.transform.localPosition = At(-FieldLayout.GoesOnBeside, (top + bottom) / 2);
            area.transform.localScale = Size(_layout.Width + (2 * FieldLayout.GoesOnBeside), bottom - top);
        }

        private sealed class Shown
        {
            public Shown(Fight fight, Figure figure, bool hasCaptain, PlainPictures pictures, Material pixels, Transform root)
            {
                Figure = figure;
                Holder = new GameObject(figure.Id).transform;
                Holder.SetParent(root, false);
                var art = BattleLooks.Art == null ? null : BattleLooks.Art.Make(figure, Holder) ?? BattleLooks.Second?.Make(figure, Holder);
                if (art != null)
                    foreach (var part in Holder.GetComponentsInChildren<SpriteRenderer>(true)) part.sharedMaterial = pixels;
                Look = art ?? EnemyLook.Make(fight, figure, hasCaptain, pictures, Holder, pixels) ?? GiantLook.Make(figure, pictures, Holder) ?? new PlainFigure(pictures, figure, Holder);
                Shadow = pictures.Put("Shadow", root, pictures.Dot, Shadows);
                Light = pictures.Put("Light", root, pictures.Dot, Shadows + 1);
                BarBack = pictures.Put("Bar", root, pictures.Bar, Bars);
                BarFill = pictures.Put("Health", root, pictures.Bar, Bars + 1);
            }

            public Figure Figure { get; }
            public Transform Holder { get; }
            public IFigureLook Look { get; }
            public SpriteRenderer Shadow { get; }
            public SpriteRenderer Light { get; }
            public SpriteRenderer BarBack { get; }
            public SpriteRenderer BarFill { get; }
        }
    }
}
