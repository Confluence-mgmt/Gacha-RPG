using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>The way of one ball: out of the enemy and softly to rest, a moment in the air, then faster and faster on a curve and from above into its goal. Nothing but arithmetic.</summary>
    public readonly struct BallWay
    {
        public const float Leaves = .17f, Hangs = .13f, Flies = .36f, Seconds = Leaves + Hangs + Flies;

        /// <summary>How far it still drifts while it hangs, in parts of its first way.</summary>
        private const float Drifts = .06f;

        private readonly float _fromX, _fromY, _toX, _toY, _outX, _outY;

        /// <param name="turn">Where it leaves to, in degrees from straight up, to the right.</param>
        /// <param name="far">So far it goes before it hangs.</param>
        public BallWay(float fromX, float fromY, float toX, float toY, float turn, float far)
        {
            (_fromX, _fromY, _toX, _toY) = (fromX, fromY, toX, toY);
            (_outX, _outY) = ((float)Math.Sin(turn * Math.PI / 180) * far, -(float)Math.Cos(turn * Math.PI / 180) * far);
        }

        /// <param name="t">Seconds since it left. Before and after its time it stands at the ends.</param>
        public (float X, float Y) At(float t)
        {
            if (t <= Leaves + Hangs)
            {
                var left = 1 - Part(t / Leaves);
                var share = (1 - left * left * left) * (1 - Drifts) + Drifts * Part(t / (Leaves + Hangs));
                return (_fromX + _outX * share, _fromY + _outY * share);
            }
            float u = (float)Math.Pow(Part((t - Leaves - Hangs) / Flies), 1.7), v = 1 - u;
            float x = _fromX + _outX, y = _fromY + _outY;
            // First on in the direction in which it hangs, and at the end straight down.
            float a = v * v * v, b = 3 * v * v * u, c = 3 * v * u * u, d = u * u * u;
            return (a * x + b * (x + _outX * .2f) + c * (_toX + (x - _toX) * .12f) + d * _toX, a * y + b * (y + _outY * .3f) + c * (_toY - 330) + d * _toY);
        }

        private static float Part(float share) => Math.Min(1, Math.Max(0, share));
    }

    /// <summary>For tests: a ball that is on its way.</summary>
    public readonly struct Ball
    {
        internal Ball(int order, int from, int to, bool isRed, bool isSeen, float x, float y) => (Order, From, To, IsRed, IsSeen, X, Y) = (order, from, to, isRed, isSeen, x, y);

        public int Order { get; }

        /// <summary>UnitState.Index, both.</summary>
        public int From { get; }
        public int To { get; }
        public bool IsRed { get; }

        /// <summary>It has left. Those of one tick go one after another.</summary>
        public bool IsSeen { get; }
        public float X { get; }
        public float Y { get; }
    }

    /// <summary>
    /// What a hit does for the Arts: a spark in the color of the hero who gets an orb (<see cref="BattleEventType.EtherDropped"/>) flies from the enemy to his card, one for all of one hit, and a red one to the
    /// portrait of the boss when one of his is full. All of them are there from the start and only move. They fly under everything that can be read: over the field first, and from the strip of the boss
    /// on right over its ground (README.md, "Balls").
    /// </summary>
    public sealed class Balls
    {
        /// <summary>More are never on their way. What comes then has none: the gauge says it all the same.</summary>
        public const int Most = 20;

        /// <summary>So many of them over the strip at once: they are there for a tenth of a second.</summary>
        private const int MostLow = 10;

        private const float Apart = .034f, LastLeaves = .32f, PopSeconds = .3f, Size = 30, Halo = 66, Wide = 20, Longest = 105, Chest = .55f;

        /// <summary>That fly up where a ball arrives.</summary>
        private const int Sparks = 5;

        /// <summary>A card shines no more often than three times in a second, however many arrive (R85).</summary>
        private const float ShinesAgain = .35f;

        private readonly Fight _fight;
        private readonly int[] _cardOf;
        private readonly One[] _all = new One[Most];
        private readonly Group[] _glows = new Group[Most + MostLow], _balls = new Group[Most + MostLow];
        private readonly float[] _shone;
        private readonly string[] _tints;
        private readonly float[] _goalX, _goalY;
        private readonly Group?[] _edges, _splashes;
        private readonly Mark[]?[] _sparks;
        private FieldLayout _field = null!;
        private Box _strip;
        private int _born, _bornBefore, _inThisTick;

        /// <param name="mine">Whose cards these are, from left to right.</param>
        internal Balls(Fight fight, IReadOnlyList<Figure> mine)
        {
            _fight = fight;
            var units = fight.Figures.Count;
            (_cardOf, _shone, _goalX, _goalY, _edges, _splashes, _sparks) = (new int[units], new float[units], new float[units], new float[units], new Group?[units], new Group?[units], new Mark[units][]);
            for (var i = 0; i < units; i++) (_cardOf[i], _shone[i]) = (-1, float.PositiveInfinity);
            _tints = fight.Figures.Select(f => "element_" + f.Unit.Config.Element.ToString().ToLowerInvariant()).ToArray();
            for (var i = 0; i < mine.Count; i++) _cardOf[mine[i].Unit.Index] = i;
        }

        /// <summary>A gold one is there. Nobody waits for it: it may be another picture than that of its hit.</summary>
        public event Action? Arrived;

        /// <summary>For tests: all that are on their way, also those that have not left yet.</summary>
        public IEnumerable<Ball> Flying
        {
            get
            {
                foreach (var one in _all)
                    if (one.IsOn) yield return new Ball(one.Order, one.From, one.To, one.IsRed, one.Age >= 0 && one.IsPlaced, one.X, one.Y);
            }
        }

        internal void FitField(Sheet sheet, FieldLayout field)
        {
            _field = field;
            Array.Clear(_goalY, 0, _goalY.Length);
            Array.Clear(_edges, 0, _edges.Length);
            Array.Clear(_splashes, 0, _splashes.Length);
            for (var i = 0; i < Most; i++) _all[i].IsPlaced = false; // where it was is another place now
            Make(sheet, "Ball field ", 0, Most);
        }

        /// <param name="strip">From here on they fly over the ground of the strip.</param>
        internal void FitStrip(Sheet sheet, Box strip)
        {
            _strip = strip;
            Make(sheet, "Ball strip ", Most, MostLow);
        }

        /// <summary>Where the balls for this unit end, and what bursts there, under the card or the portrait.</summary>
        internal void Goal(Sheet sheet, int unit, Box box, bool isRed)
        {
            (_goalX[unit], _goalY[unit]) = (box.MiddleX, isRed ? box.MiddleY : box.Y + 6);
            var splash = _splashes[unit] = sheet.Add("Ball splash " + (unit + 1), new Box(-120, -105, 240, 210));
            (splash.X, splash.Y, splash.On) = (_goalX[unit], isRed ? box.MiddleY : box.Y - 4, false);
            splash.Picture("/Light", splash.Box, "gauge_light", isRed ? "danger" : "main");
            splash.Picture("/Hot", splash.Box.Grown(-62), "gauge_light", isRed ? "alarm" : "chosen");
            var sparks = _sparks[unit] = new Mark[Sparks];
            for (var i = 0; i < Sparks; i++) sparks[i] = splash.Picture("/Spark " + (i + 1), new Box(-11, -11, 22, 22), "gauge_star", isRed ? "alarm" : "chosen");
        }

        /// <summary>What shines round the card, over it: only its edge, so nothing on it is covered.</summary>
        internal void Edge(Sheet sheet, int unit, Box box)
        {
            var edge = _edges[unit] = sheet.Add("Fed " + (_cardOf[unit] + 1), box);
            edge.Picture("", box.Grown(7), "edge_chosen", "sign");
            edge.On = false;
        }

        /// <summary>After each tick of the sim.</summary>
        internal void Read()
        {
            (_inThisTick, _bornBefore) = (0, _born);
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Type == BattleEventType.EtherDropped && e.Source >= 0 && e.Target >= 0 && _cardOf[e.Target] >= 0)
                {
                    if (!HasLeft(e.Source, e.Target)) Drop(e.Source, e.Target, false);
                }
                else if (e.Type == BattleEventType.BossOrbFilled && e.Target >= 0 && _fight.Figures[e.Target].IsGiant && _fight.Figures[e.Target].Unit.Present) Drop(e.Target, e.Target, true);
            }
        }

        /// <summary>One hit drops several for the same hero, and together they were a swarm that hid the fighters (T-264).</summary>
        private bool HasLeft(int from, int to)
        {
            for (var i = 0; i < Most; i++)
                if (_all[i] is { IsOn: true, IsRed: false } one && one.Order >= _bornBefore && one.From == from && one.To == to) return true;
            return false;
        }

        /// <summary>One more, if the cap allows it. For Read, and for tests.</summary>
        internal void Drop(int from, int to, bool isRed)
        {
            for (var i = 0; i < Most; i++)
            {
                if (_all[i].IsOn) continue;
                _all[i] = new One { IsOn = true, From = from, To = to, IsRed = isRed, Order = _born++, Age = -Math.Min(LastLeaves, Apart * _inThisTick++) };
                return;
            }
        }

        /// <param name="seconds">They go on under a cut-in, as the cards do. Only what the player stops himself stops them.</param>
        internal void Draw(float seconds, float calm)
        {
            int high = 0, low = Most;
            for (var i = 0; i < Most; i++)
            {
                ref var one = ref _all[i];
                if (!one.IsOn) continue;
                one.Age += seconds;
                if (one.Age >= BallWay.Seconds || _goalY[one.To] <= 0)
                {
                    one.IsOn = false;
                    if (_shone[one.To] >= ShinesAgain) _shone[one.To] = 0;
                    if (!one.IsRed && one.Age >= BallWay.Seconds) Arrived?.Invoke();
                    continue;
                }
                if (one.Age < 0) continue;
                if (!one.IsPlaced) Place(ref one);
                (one.X, one.Y) = one.Way.At(one.Age);
                if (one.Y < _strip.Y - Size / 2)
                {
                    Paint(one, _glows[high], _balls[high]);
                    high++;
                }
                else if (low < _glows.Length)
                {
                    Paint(one, _glows[low], _balls[low]);
                    low++;
                }
            }
            for (; high < Most; high++) _glows[high].On = _balls[high].On = false;
            for (; low < _glows.Length; low++) _glows[low].On = _balls[low].On = false;
            for (var i = 0; i < _shone.Length; i++) Shine(i, seconds, calm);
        }

        private void Make(Sheet sheet, string name, int from, int count)
        {
            // First all light, then all balls: so the graphics card changes its picture twice and not forty times.
            for (var i = from; i < from + count; i++)
            {
                _glows[i] = sheet.Add(name + "light " + (i - from + 1), new Box(-Halo / 2, -Halo / 2, Halo, Halo));
                _glows[i].Picture("/Tail", new Box(-Wide / 2, -Wide / 2, Wide, Wide), "gauge_light", "skill");
                _glows[i].Picture("/Halo", _glows[i].Box, "gauge_light", "skill");
                _glows[i].Picture("/Hot", new Box(-Wide / 4, -Wide / 4, Wide / 2, Wide / 2), "gauge_light", "chosen");
                _glows[i].On = false;
            }
            for (var i = from; i < from + count; i++)
            {
                _balls[i] = sheet.Add(name + (i - from + 1), new Box(-Size / 2, -Size / 2, Size, Size));
                _balls[i].Picture("", _balls[i].Box, "gauge_star", "chosen");
                _balls[i].On = false;
            }
        }

        private void Place(ref One one)
        {
            var place = _fight.PlaceOnGlass(_field, _fight.Figures[one.From]);
            // To all sides, and never two in the same direction one after another: 67 and 37 have no divisor with the lengths.
            float turn = one.Order * 67 % 150 - 75, far = 95 + one.Order * 37 % 70;
            float x = Math.Min(_field.Width - 30, Math.Max(30, place.X + place.Width * (one.Order * 29 % 60 - 30) / 100));
            one.Way = new BallWay(x, place.FeetY - place.Height * Chest, _goalX[one.To], _goalY[one.To], turn, far);
            one.IsPlaced = true;
        }

        private void Paint(in One one, Group glow, Group ball)
        {
            glow.On = ball.On = true;
            (glow.X, glow.Y) = (ball.X, ball.Y) = (one.X, one.Y);
            // It comes out small, swells while it hangs, and is pulled long when it flies.
            float grows = Math.Min(1, one.Age / .1f), hangs = (one.Age - BallWay.Leaves) / BallWay.Hangs, flies = Math.Max(0, (one.Age - BallWay.Leaves - BallWay.Hangs) / BallWay.Flies);
            var swell = hangs > 0 && hangs < 1 ? .16f * (float)Math.Sin(hangs * Math.PI) : 0;
            ball.Scale = (.35f + .65f * grows + swell) * (1 - .15f * flies);
            glow.Scale = ball.Scale;
            var back = one.Way.At(Math.Max(0, one.Age - .016f));
            float dx = one.X - back.X, dy = one.Y - back.Y, way = (float)Math.Sqrt(dx * dx + dy * dy);
            var tail = Math.Min(Longest, way * 3.4f);
            glow.Turn = way < .5f ? 0 : (float)(Math.Atan2(-dx, -dy) * 180 / Math.PI); // the tail hangs down when it goes up
            Mark light = glow["/Tail"], hot = glow["/Hot"];
            light.On = hot.On = tail > 20;
            light.Box = new Box(-Wide / 2, -Wide / 2, Wide, Wide + (float)Math.Round(tail));
            hot.Box = new Box(-Wide / 3, -Wide / 3, Wide * .66f, Wide * .66f + (float)Math.Round(tail * .55f));
            (light.Tint, glow["/Halo"].Tint, hot.Tint) = one.IsRed ? ("danger", "danger", "alarm") : (_tints[one.To], _tints[one.To], "chosen");
            glow["/Halo"].Alpha = .8f;
            light.Alpha = .7f;
            ball[""].Tint = one.IsRed ? "alarm" : "chosen";
            ball.Turn = one.Order * 37 % 90 + one.Age * 200; // it twinkles
        }

        /// <summary>It is there: a burst behind the card, and its edge shines.</summary>
        private void Shine(int unit, float seconds, float calm)
        {
            if (!(_splashes[unit] is { } splash)) return;
            var part = _shone[unit] / PopSeconds;
            _shone[unit] += seconds;
            splash.On = part < 1;
            if (_edges[unit] is { } edge)
            {
                edge.On = part < 1;
                edge.Alpha = calm * (1 - Math.Min(1, part) * Math.Min(1, part));
                edge.Scale = 1 + .035f * (1 - Math.Min(1, part));
            }
            if (part >= 1) return;
            splash.Alpha = calm * (1 - part * part);
            var gone = 1 - (1 - part) * (1 - part);
            splash.Scale = .6f + .55f * gone;
            // Sparks spring up from the edge and grow small.
            for (var i = 0; i < Sparks; i++)
            {
                float aside = (i - (Sparks - 1) / 2f) / ((Sparks - 1) / 2f), size = 17 * (1 - .6f * part);
                _sparks[unit]![i].Box = new Box(aside * 112 * gone - size, (-40 - 52 * (1 - aside * aside)) * gone + 30 * part * part - size, 2 * size, 2 * size);
            }
        }

        private struct One
        {
            public bool IsOn, IsRed, IsPlaced;
            public int From, To, Order;
            public float Age, X, Y;
            public BallWay Way;
        }
    }
}
