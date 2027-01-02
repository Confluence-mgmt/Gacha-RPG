using System;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using Element = Game.Sim.Element;
using static Game.Impact.ImpactRows;

namespace Game.Impact
{
    /// <summary>
    /// What a hit does to the picture: the two stand still for a moment, the field shakes, light and sparks at the one who was hit. The times
    /// of the config pass with the clock of the fight, so at 2x all is twice as fast; only light runs on a real clock.
    /// </summary>
    internal sealed class HitShow
    {
        public const int Pieces = FirstSpark + MostSparks + 2;
        internal const int Shards = 12;

        /// <summary>The dark is the first one, and the light of whoever works on an Arts lies on it.</summary>
        internal const int CasterAt = 1;

        private const int FirstFloor = 2, MostFloors = 4, FirstBurst = FirstFloor + MostFloors, MostBursts = 6, FirstSpark = FirstBurst + MostBursts, MostSparks = 96;
        internal const int ScreenAt = FirstSpark + MostSparks;
        private const int EdgeAt = ScreenAt + 1;
        private const float TickMs = 1000f / SimInfo.TicksPerSecond, PushTicks = 7, ShardSeconds = .5f;
        private const string Light = "sign";

        private readonly Fight _fight;
        private readonly ImpactRules _rules;
        private readonly float[] _stop, _speed, _push;
        private readonly double[] _pushedAt;
        private readonly Spark[] _sparks = new Spark[MostSparks];
        private readonly Lit[] _bursts = new Lit[MostBursts], _floors = new Lit[MostFloors];
        private readonly Shard[] _shards = new Shard[Shards];
        private int _nextSpark, _nextBurst, _nextFloor;
        private double _time, _shakeAt = double.NegativeInfinity, _screenAt = double.NegativeInfinity, _shardsAt = double.NegativeInfinity;
        private StrikeRules _shake = new StrikeRules(), _screen = new StrikeRules();
        private Dice _dice = new Dice(0x2545F491);
        private (float X, float Y, string Tint) _shines = (0, 0, Light);
        private float _turnX = 1, _turnY = -.6f;
        private int _shakeStep;

        public HitShow(Fight fight, ImpactRules rules)
        {
            _fight = fight;
            _rules = rules;
            var count = fight.Figures.Count;
            (_stop, _speed, _push, _pushedAt) = (new float[count], new float[count], new float[count], new double[count]);
            _time = fight.Clock.Time;
        }

        public float ShakeX { get; private set; }
        public float ShakeY { get; private set; }
        public float Zoom { get; private set; } = 1;
        public float FocusX { get; private set; }
        public float FocusY { get; private set; }

        /// <param name="flashes">The guard allows it.</param>
        /// <param name="shines">It also allows light over the whole field.</param>
        /// <param name="sparks">Not when an effect brings its own.</param>
        /// <param name="floor">The same for the light on the floor.</param>
        public void Strike(StrikeKind kind, StrikeRules row, int source, int target, Element element, bool flashes, bool shines, bool sparks, bool floor, double now, FieldLayout layout)
        {
            var time = _fight.Clock.Time;
            if (kind == StrikeKind.Last)
                for (var i = 0; i < _stop.Length; i++) Stop(i, row);
            else
            {
                Stop(source, row);
                Stop(target, row);
            }
            if (row.ShakeMs > 0 && row.ShakeSize * Left(_time) >= _shake.ShakeSize * Left(_shakeAt)) (_shake, _shakeAt, _shakeStep) = (row, time, -1);
            if (shines) (_screen, _screenAt) = (row, now);
            if (kind == StrikeKind.Break) Shatter(now, layout);
            if (target < 0) return;

            var figure = _fight.Figures[target];
            var place = _fight.PlaceSeen(layout, figure);
            var middle = place.FeetY - (place.Height / 2);
            (FocusX, FocusY) = (place.X, middle);
            if (shines) _shines = (place.X, middle, element == Element.Neutral ? "gold" : TintOf(element)); // light without a color is a grey veil
            if (row.PushSize > 0) (_push[target], _pushedAt[target]) = ((figure.IsEnemy ? -row.PushSize : row.PushSize) * (figure.IsGiant ? GiantPush : 1), time + (row.FreezeMs / TickMs));
            if (flashes && row.FlashSize > 0) Next(_bursts, ref _nextBurst) = new Lit { X = place.X, Y = middle, Size = row.FlashSize, At = now, Lasts = row.FlashMs / 1000f, Turn = _dice.Between(0, 40), Tint = Light };
            if (floor && row.FloorMs > 0) Next(_floors, ref _nextFloor) = new Lit { X = place.X, Y = place.FeetY, Size = place.Width * 2.2f, At = time, Lasts = row.FloorMs / TickMs, Tint = TintOf(element) };
            if (sparks) Throw(row, target, element, layout);

            float Left(double since) => row.ShakeMs == 0 ? 0 : 1 - Part((float)(time - since) * TickMs / Math.Max(1, _shake.ShakeMs));
        }

        /// <summary>
        /// A flick: light at his feet, and lines that shoot up from him. Small, so it is no flash, and it is there in the picture of the flick. On a real clock: that of the fight may stand.
        /// </summary>
        public void Answer(int source, string tint, double now, FieldLayout layout)
        {
            var place = _fight.PlaceSeen(layout, _fight.Figures[source]);
            Next(_floors, ref _nextFloor) = new Lit { X = place.X, Y = place.FeetY, Size = place.Width * 2.4f, At = now, Lasts = AnswerSeconds, Tint = tint, IsReal = true };
            for (var i = 0; i < AnswerLines; i++)
                Next(_sparks, ref _nextSpark) = new Spark
                {
                    X = place.X + (place.Width * ((i + .5f) / AnswerLines - .5f) * 1.2f),
                    Y = place.FeetY - (place.Height * _dice.Between(.1f, .5f)),
                    At = now,
                    Way = (float)Math.PI / 2,
                    Tint = i % 3 == 1 ? Light : tint,
                    Far = place.Height * _dice.Between(.6f, .9f),
                    Long = _dice.Between(90, 170),
                    Lasts = AnswerSeconds * _dice.Between(.7f, 1),
                    IsReal = true,
                };
        }

        /// <summary>Whoever stood for a hit is late, and runs so much faster until he is not. Twice as fast was a jerk for everybody to see (T-258).</summary>
        private const float CatchesUp = .25f;

        /// <summary>Whose film was made with his pauses: he is as quickly back in it as it was planned, or he would be behind his own fire (ruling R98).</summary>
        public Func<int, bool>? Hurries { get; set; }

        /// <summary>A giant is three times as tall as the others: the same step back would not be seen on him.</summary>
        private const float GiantPush = 2;

        /// <summary>So far the light of a heavy blow reaches, in widths of the glass.</summary>
        private const float Shines = .7f;

        private const float AnswerSeconds = .3f;
        private const int AnswerLines = 7;

        /// <summary>The plain sparks of a hit.</summary>
        public void Throw(StrikeRules row, int target, Element element, FieldLayout layout)
        {
            var place = _fight.PlaceSeen(layout, _fight.Figures[target]);
            var count = row.SparksMin + (int)(_dice.Next() * (row.SparksMax - row.SparksMin + 1));
            for (var i = 0; i < count; i++)
            {
                var way = _dice.Between(0, 2 * (float)Math.PI);
                Next(_sparks, ref _nextSpark) = new Spark
                {
                    X = place.X,
                    Y = place.FeetY - (place.Height / 2),
                    At = _fight.Clock.Time,
                    Way = way,
                    Tint = i % 3 == 0 ? Light : TintOf(element),
                    Far = place.Width * _dice.Between(.5f, 1.3f),
                    Long = _dice.Between(60, 130),
                    Lasts = _rules.SparksStayMs / TickMs * _dice.Between(.75f, 1),
                };
            }
        }

        /// <summary>
        /// Who throws has to have caught up before the next one leaves his hand, but for a tick. With eight blows in a row one hold came on top of the other, until what he threw was seen in one picture, still in his hand,
        /// and had struck in the next (T-264).
        /// </summary>
        private float LongestFor(int figure, float loses)
        {
            var unit = _fight.Figures[figure].Unit;
            if (unit.Config.Movement.Style is MovementStyle.Melee or MovementStyle.Dash || unit.Action.Phase != ActionPhase.Performing || unit.RunningAction is not { } does || unit.Action.NextHit >= does.Hits.Length) return float.PositiveInfinity;
            var left = does.Hits[unit.Action.NextHit].AtTick - (_fight.State.Tick - unit.Action.StartTick);
            return Math.Max(0, ((left * CatchesUp) + 1 - _fight.Figures[figure].Late) / (loses + CatchesUp));
        }

        /// <summary>The time of the clock has passed: who lags, catches up. Before the figures are drawn.</summary>
        public void Pass()
        {
            var time = _fight.Clock.Time;
            var passed = (float)(time - _time);
            _time = time;
            var figures = _fight.Figures;
            for (var i = 0; i < _stop.Length; i++)
            {
                var stands = Math.Min(passed, _stop[i]);
                _stop[i] -= stands;
                var late = figures[i].Late + (stands * (1 - _speed[i]));
                if (_speed[i] == 0) late = Math.Min(late, Math.Max(figures[i].Late, _rules.LatestMs / TickMs));
                figures[i].Late = Math.Max(0, late - ((passed - stands) * (Hurries?.Invoke(i) == true ? 1 : CatchesUp))); // it runs a little faster until it is there
                if (_push[i] == 0) continue;
                var back = 1 - Part((float)(time - _pushedAt[i]) / PushTicks);
                figures[i].AsideX = _push[i] * back * back;
                if (back == 0) _push[i] = 0;
            }
        }

        /// <param name="calmFlash">1, or less when the player wants no flashes.</param>
        public void Draw(Piece[] field, Piece[] over, int shards, double now, float calmFlash, float calmShake, FieldLayout layout)
        {
            var time = _fight.Clock.Time;
            Shake(time, calmShake);
            for (var i = 0; i < MostFloors; i++)
            {
                ref var lit = ref _floors[i];
                ref var piece = ref field[FirstFloor + i];
                piece.Alpha = 0;
                if (lit.Lasts == 0 || Age(lit.IsReal ? now : time, lit.At, lit.Lasts) is var age && age >= 1) continue;
                Put(ref piece, ImpactPicture.Glow, lit.X, lit.Y, lit.Size, lit.Size * .3f, 0, .8f * (1 - age) * Math.Max(.5f, calmFlash), lit.Tint);
            }
            for (var i = 0; i < MostBursts; i++)
            {
                ref var lit = ref _bursts[i];
                ref var piece = ref field[FirstBurst + i];
                piece.Alpha = 0;
                if (lit.Lasts == 0 || Age(now, lit.At, lit.Lasts) is var age && age >= 1) continue;
                var size = lit.Size * (.75f + (.25f * age));
                Put(ref piece, ImpactPicture.Burst, lit.X, lit.Y, size, size, lit.Turn, (1 - (.6f * age)) * calmFlash, lit.Tint);
            }
            for (var i = 0; i < MostSparks; i++)
            {
                ref var spark = ref _sparks[i];
                ref var piece = ref field[FirstSpark + i];
                piece.Alpha = 0;
                if (spark.Lasts == 0 || Age(spark.IsReal ? now : time, spark.At, spark.Lasts) is var age && age >= 1) continue;
                var gone = spark.Far * (.25f + (.75f * Settle(age)));
                Put(ref piece, ImpactPicture.Spark, spark.X + ((float)Math.Cos(spark.Way) * gone), spark.Y - ((float)Math.Sin(spark.Way) * gone),
                    spark.Long * (1 - (.6f * age)), 14 * (1 - (.5f * age)), spark.Way * 180 / (float)Math.PI, 1 - (age * age), spark.Tint);
            }
            Quiet(field);
            var left = calmFlash < 1 ? 0 : 1 - Age(now, _screenAt, Math.Max(1, _screen.FlashMs) / 1000f);
            // Light belongs to the blow, in its color: a white sheet over the whole field took the colors out of everything (T-264).
            Put(ref field[ScreenAt], ImpactPicture.Glow, _shines.X, _shines.Y, layout.Width * Shines, layout.Width * Shines, 0, _screen.ScreenBp / 10_000f * left, _shines.Tint);
            Put(ref field[EdgeAt], ImpactPicture.Edge, layout.Width / 2, layout.FieldHeight / 2, layout.Width * EdgeLarge, layout.FieldHeight * EdgeLarge, 0, _screen.EdgeBp / 10_000f * EdgeMost * left, _shines.Tint);
            for (var i = 0; i < Shards; i++)
            {
                ref var piece = ref over[shards + i];
                var t = (float)(now - _shardsAt);
                piece.Alpha = 0;
                if (!(t < ShardSeconds)) continue;
                var shard = _shards[i];
                Put(ref piece, ImpactPicture.Shard, shard.X + (shard.Right * t), shard.Y - (shard.Up * t) + (1500 * t * t), shard.Size, shard.Size, shard.Turn + (shard.Spin * t), 1 - Part((t / ShardSeconds * 2) - 1), "skill");
            }
        }

        /// <summary>The glass has another size, and every place in it other numbers.</summary>
        public void Move(FieldLayout from, FieldLayout to)
        {
            for (var i = 0; i < MostBursts; i++) (_bursts[i].X, _bursts[i].Y) = to.From(from, _bursts[i].X, _bursts[i].Y);
            for (var i = 0; i < MostFloors; i++) (_floors[i].X, _floors[i].Y) = to.From(from, _floors[i].X, _floors[i].Y);
            for (var i = 0; i < MostSparks; i++) (_sparks[i].X, _sparks[i].Y) = to.From(from, _sparks[i].X, _sparks[i].Y);
            for (var i = 0; i < Shards; i++) (_shards[i].X, _shards[i].Y) = to.From(from, _shards[i].X, _shards[i].Y);
            (FocusX, FocusY) = to.From(from, FocusX, FocusY);
            (_shines.X, _shines.Y) = to.From(from, _shines.X, _shines.Y);
        }

        internal const int FirstTarget = FirstFloor, LastTarget = FirstSpark - 1, FirstFlash = ScreenAt, LastFlash = EdgeAt;

        /// <summary>What covers the whole field. It gives way when there would be too much of it.</summary>
        public static bool HasLight(Piece[] field) => field[ScreenAt].Alpha > 0 || field[EdgeAt].Alpha > 0;

        /// <summary>For good: light that came back later would be one more flash.</summary>
        public void NoLight(Piece[] field)
        {
            field[ScreenAt].Alpha = field[EdgeAt].Alpha = 0;
            _screenAt = double.NegativeInfinity;
        }

        /// <summary>The light round the rim reaches past the glass on every side: the camera shakes and comes near, and no strip stays free (T-264).</summary>
        internal const float EdgeLarge = 1.16f, EdgeMost = .45f;

        /// <summary>So much of what flies and shines after a hit is away, 0 to 1: a large picture comes before it. At 1 it is over for good.</summary>
        public float Hush { private get; set; }

        private void Quiet(Piece[] field)
        {
            if (!(Hush > 0)) return;
            // What answers a finger is of now, and not of before: a flick during the cut-in of another one is seen at once.
            for (var i = FirstTarget; i < ScreenAt; i++)
                if (!(i < FirstBurst ? _floors[i - FirstFloor].IsReal : i >= FirstSpark && _sparks[i - FirstSpark].IsReal)) field[i].Alpha *= 1 - Hush;
            if (Hush < 1) return;
            NoStars();
            for (var i = 0; i < MostFloors; i++) if (!_floors[i].IsReal) _floors[i] = default;
            for (var i = 0; i < MostSparks; i++) if (!_sparks[i].IsReal) _sparks[i] = default;
        }

        /// <summary>The light on whoever was hit goes at once.</summary>
        public void NoStars() => Array.Clear(_bursts, 0, _bursts.Length);

        public void Clear()
        {
            Array.Clear(_stop, 0, _stop.Length);
            Array.Clear(_push, 0, _push.Length);
            Array.Clear(_sparks, 0, _sparks.Length);
            Array.Clear(_bursts, 0, _bursts.Length);
            Array.Clear(_floors, 0, _floors.Length);
            _shakeAt = _screenAt = _shardsAt = double.NegativeInfinity;
            _time = _fight.Clock.Time;
            (ShakeX, ShakeY, Zoom) = (0, 0, 1);
            foreach (var figure in _fight.Figures) (figure.Late, figure.AsideX, figure.AsideY) = (0, 0, 0);
        }

        internal static void Put(ref Piece piece, ImpactPicture picture, float x, float y, float width, float height, float turn, float alpha, string tint)
        {
            (piece.Picture, piece.X, piece.Y, piece.Width, piece.Height) = (picture, x, y, width, height);
            (piece.Turn, piece.Alpha, piece.Tint, piece.Shade, piece.IsGhost) = (turn, alpha, tint, 0, false);
        }

        private void Stop(int figure, StrikeRules row)
        {
            if (figure < 0) return;
            _stop[figure] = Math.Max(_stop[figure], Math.Min(row.FreezeMs / TickMs, LongestFor(figure, 1 - (row.SlowBp / 10_000f))));
            _speed[figure] = row.SlowBp / 10_000f;
        }

        /// <summary>Measured: a new point about every fifteenth of a second, right and up, then left and down, smaller and smaller.</summary>
        private void Shake(double time, float calm)
        {
            var ms = (float)(time - _shakeAt) * TickMs;
            (ShakeX, ShakeY, Zoom) = (0, 0, 1);
            if (!(ms < _shake.ShakeMs) || calm == 0 || _fight.Clock.IsHeld) return;
            var step = (int)(ms / _rules.ShakeStepMs);
            if (step != _shakeStep)
            {
                _shakeStep = step;
                var way = (step % 2 == 0 ? 1 : -1) * _dice.Between(.45f, .9f);
                (_turnX, _turnY) = ((float)Math.Cos(way) * (step % 2 == 0 ? 1 : -1), -(float)Math.Sin(Math.Abs(way)) * (step % 2 == 0 ? 1 : -1));
            }
            var size = _shake.ShakeSize * calm * (1 - Part(step * _rules.ShakeStepMs / (float)_shake.ShakeMs));
            (ShakeX, ShakeY) = (_turnX * size, _turnY * size);
            Zoom = 1 + (_shake.ZoomBp / 10_000f * calm * (1 - Part((2 * ms / _shake.ShakeMs) - 1)));
        }

        /// <summary>The Break bar is the strip under the field. Its pieces fly up from there.</summary>
        private void Shatter(double now, FieldLayout layout)
        {
            _shardsAt = now;
            for (var i = 0; i < Shards; i++)
                _shards[i] = new Shard
                {
                    X = layout.Width * (.08f + (.84f * (i + _dice.Next()) / Shards)),
                    Y = layout.FieldHeight - FieldLayout.BossStripHeight,
                    Size = _dice.Between(26, 58),
                    Right = _dice.Between(-160, 160),
                    Up = _dice.Between(380, 760),
                    Turn = _dice.Between(0, 360),
                    Spin = _dice.Between(-500, 500),
                };
        }

        private static float Age(double now, double since, float lasts) => Part((float)((now - since) / lasts));

        private static ref T Next<T>(T[] ring, ref int next) where T : struct
        {
            ref var one = ref ring[next];
            next = (next + 1) % ring.Length;
            return ref one;
        }

        private struct Spark
        {
            public float X, Y, Way, Far, Long, Lasts;
            public double At;
            public string Tint;
            public bool IsReal;
        }

        private struct Lit
        {
            public float X, Y, Size, Lasts, Turn;
            public double At;
            public string Tint;
            public bool IsReal;
        }

        private struct Shard
        {
            public float X, Y, Size, Right, Up, Turn, Spin;
        }
    }
}
