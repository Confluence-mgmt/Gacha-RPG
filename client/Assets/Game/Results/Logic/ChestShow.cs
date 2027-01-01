using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Contracts;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>One picture of the show. It is made once and then only told what is new: nothing of it leaves garbage.</summary>
    public sealed class ChestSpot
    {
        internal ChestSpot(string id, string picture, string tint) => (Id, Picture, Tint) = (id, picture, tint);

        public string Id { get; }
        public string Picture { get; internal set; }

        /// <summary>A name of the look. "": as it is painted.</summary>
        public string Tint { get; }

        /// <summary>In the measures of a page, from its top as it is drawn.</summary>
        public Box Box { get; internal set; }

        /// <summary>0: nobody sees it.</summary>
        public float Alpha { get; internal set; }

        /// <summary>Degrees around its middle, clockwise.</summary>
        public float Turn { get; internal set; }

        /// <summary>It is light, and no thing: then the gate of light says whether it may be as it wants to be.</summary>
        public bool IsLight { get; internal set; }
        internal Box Wants { get; set; }
        internal float WantsAlpha { get; set; }
    }

    /// <summary>Who paints the show: in Unity ChestCanvas.</summary>
    public interface IChestCanvas
    {
        /// <summary>With every picture. ground: the part of the page it lies on, whose corner is so far below our zero.</summary>
        void Draw(string ground, float below, ChestSpot[] spots);

        /// <summary>Nobody draws any more. What was drawn goes with the page.</summary>
        void Drop();
    }

    /// <summary>
    /// The chests of the drops (T-223): they fall one after the other, land with their weight, hop once, duck and burst open. What was in them springs out onto its card, and what is counted flies in a bow
    /// down to its counter, which lights up and counts. A rare thing waits for the others: its chest trembles and glows, and opens with rays. Plain numbers over time, so a test sees every moment.
    /// </summary>
    public sealed class ChestShow
    {
        /// <summary>After the page has come: the first chest falls, each next one a little later.</summary>
        public const float FirstMs = 350, EachMs = 100, FallMs = 240;

        /// <summary>One thing flies so long after the other, and so long it flies.</summary>
        public const float FlyEachMs = 50, FlyMs = 400;

        private const float Fall = 210, FallLower = 110, ChestSize = 148;
        private const float RestMs = 180, WaveMs = 55, WaveMost = 330; // from the last landing to the first lid, from lid to lid
        private const float DuckMs = 170, TrembleMs = 520, RareMs = 950, RareEachMs = 120; // a rare one waits until what was common has been collected
        private const float ShownMs = 190, RollMs = 200, LightMs = 340, RareLightMs = 1300, ReadMs = 650;
        private const float HoldMs = 900, BackMs = 240, KnockMs = 260; // so long a rare thing stands large before all, goes to its place, and knocks there
        private const int MostFlights = 12;
        private const float Tall = 2340;

        /// <summary>The middle of a thing that stands large, and where its name begins under it.</summary>
        public const float StageY = 900, NameY = StageY + 84 * Foremost + 28;
        private const float Foremost = 1.85f;

        /// <summary>So long it took before there was anything to see (T-206): all chests have opened by then.</summary>
        private static float Before(int chests) => 600 + (chests - 1) * 90 + 260 + 1200;

        private readonly Chest[] _chests;
        private readonly Flight[] _flights;
        private readonly Counter[] _counters;
        private readonly LightGate _gate = new LightGate();
        private readonly ChestSpot[] _lights;
        private readonly Curve _way;
        private readonly bool _calm, _still;
        private readonly float _foot, _end, _dimFrom = float.PositiveInfinity, _dimTo = float.PositiveInfinity;
        private readonly ChestSpot _dim = new ChestSpot("Dim", "ground", "shade") { IsLight = true };

        /// <param name="own">The upper row, and where the card of each stands.</param>
        /// <param name="counters">The things that are counted at the foot, with the places of their pictures.</param>
        /// <param name="calm">The player wants fewer flashes.</param>
        /// <param name="still">He wants less movement: nothing trembles or hops.</param>
        /// <param name="foot">Where the counters begin, which stay bright when all else goes dark.</param>
        public ChestShow(Look look, (DropThing Thing, Box Card, bool IsRare)[] own, (DropThing Thing, Box Card, bool IsRare)[] luck, (string Thing, Box Picture)[] counters, bool calm = false, bool still = false, float foot = 1893)
        {
            (_calm, _still, _foot, _way) = (calm, still, foot, look.Ease("leave"));
            _counters = counters.Select(c => new Counter(c.Thing, c.Picture)).ToArray();
            var all = own.Select((t, i) => new Chest("Drop/" + i, i, t, look)).Concat(luck.Select((t, i) => new Chest("Luck/" + i, i, t, look))).ToArray();
            _chests = all;
            var longest = Math.Max(own.Length, luck.Length);
            LastLandsAt = FirstMs + Math.Max(0, longest - 1) * EachMs + FallMs;
            var by = Before(longest);
            var common = 0f;
            // One wave, and the Luck bonus comes at its end.
            var wave = all.Where(c => !c.IsRare).ToArray();
            for (var i = 0; i < wave.Length; i++) common = wave[i].OpensAt = LastLandsAt + RestMs + Math.Min(WaveMs, WaveMost / Math.Max(1, wave.Length - 1)) * i;
            var rare = all.Where(c => c.IsRare).ToArray();
            var each = Math.Min(RareEachMs, 300f / Math.Max(1, rare.Length));
            var first = Math.Min((common > 0 ? common : LastLandsAt) + RareMs, by - ShownMs - each * Math.Max(0, rare.Length - 1));
            for (var i = 0; i < rare.Length; i++) (rare[i].OpensAt, rare[i].Large) = (first + each * i, rare.Length == 1 ? Foremost : 1.2f);
            _flights = Flights(common, by).ToArray();
            // What is still on its way is seen to its end, if there is time for that.
            if (rare.Length > 0) (_dimFrom, _dimTo) = (Math.Min(first - 120, Math.Max(first - TrembleMs, common + ShownMs + FlyMs + (_flights.Count(f => f.At < first) - 1) * FlyEachMs)), rare[rare.Length - 1].OpensAt + HoldMs);
            foreach (var f in _flights) f.To.Expect(f.At + FlyMs);
            _end = all.Select(c => c.OpensAt + (c.IsRare ? HoldMs + BackMs + KnockMs : LightMs)).Concat(_flights.Select(f => f.At + FlyMs + Math.Max(RollMs, ReadMs))).DefaultIfEmpty(0).Max();
            _gate.Fit(new FieldLayout(1080, Tall + FieldLayout.ControlsHeight, 0, 1, 1)); // the whole page is its field
            IEnumerable<ChestSpot> Of(IEnumerable<Chest> chests)
            {
                var some = chests.ToArray();
                return some.Select(c => c.Shadow).Concat(some.Select(c => c.Rays)).Concat(some.Select(c => c.Glow)).Concat(some.Select(c => c.Dust)).Concat(some.Select(c => c.Body)).Concat(some.SelectMany(c => c.Card.Select(p => p.Spot)))
                    .Concat(some.Select(c => c.Flash));
            }
            // What is rare stands before the dark, and everything else behind it.
            Spots = Of(wave).Append(_dim).Concat(Of(rare)).Concat(_counters.SelectMany(c => new[] { c.Light, c.Picture })).Concat(_flights.SelectMany(f => f.Spots)).ToArray();
            _lights = Spots.Where(s => s.IsLight).ToArray();
        }

        /// <summary>All of it, the first one at the back.</summary>
        public ChestSpot[] Spots { get; }
        public float Now { get; private set; }
        public float LastLandsAt { get; }

        /// <summary>Everything is where it belongs.</summary>
        public bool Over => Now >= _end;

        /// <summary>So many chests stand on the ground, of the longer row.</summary>
        public int Landed => Now < FirstMs + FallMs ? 0 : Math.Min((int)Math.Round((LastLandsAt - FirstMs - FallMs) / EachMs), (int)((Now - FirstMs - FallMs) / EachMs)) + 1;

        public int Chests => _chests.Length;
        public string IdOf(int chest) => _chests[chest].Id;
        public bool IsRare(int chest) => _chests[chest].IsRare;
        public float FallsAt(int chest) => _chests[chest].FallsAt;
        public float OpensAt(int chest) => _chests[chest].OpensAt;

        /// <summary>What was in it can be read.</summary>
        public bool IsShown(int chest) => Now >= _chests[chest].OpensAt + ShownMs;

        /// <summary>Its card stands where it will stay, so the count on it can come.</summary>
        public bool IsInPlace(int chest) => _chests[chest].IsRare ? Now >= _chests[chest].OpensAt + HoldMs + BackMs : IsShown(chest);

        /// <summary>The one rare thing that stands before all others now, large enough for its name. -1: none.</summary>
        public int Large
        {
            get
            {
                for (var i = 0; i < _chests.Length; i++)
                    if (_chests[i].Large > 1.5f && IsShown(i) && Now < _chests[i].OpensAt + HoldMs) return i;
                return -1;
            }
        }

        /// <summary>It stands before the others, or is on its way back to its place over them.</summary>
        public bool Covers
        {
            get
            {
                for (var i = 0; i < _chests.Length; i++)
                    if (_chests[i].Large > 1.5f && IsShown(i) && !IsInPlace(i)) return true;
                return false;
            }
        }

        public int FlightCount => _flights.Length;
        public float FliesAt(int flight) => _flights[flight].At;
        public Box FlightAt(int flight) => _flights[flight].Spots[2].Box;

        /// <summary>How much of this thing has arrived.</summary>
        public long Arrived(int counter) => _counters[counter].Shown;

        public void Advance(float milliseconds)
        {
            if (!(milliseconds > 0)) return;
            Now += milliseconds;
            _gate.Pass(milliseconds / 1000);
            foreach (var c in _chests) Move(c);
            foreach (var f in _flights) Move(f);
            foreach (var c in _counters) Move(c);
            if (Now > _dimFrom) (_dim.Wants, _dim.WantsAlpha) = (new Box(-400, -200, 1880, _foot + 200), .62f * Share(Now - _dimFrom, 300) * (1 - Share(Now - _dimTo, BackMs)));
            Light();
        }

        /// <summary>
        /// Every light goes through the last gate (ruling R85), the same one as in a fight: it knows the last second as it was really shown, and a fourth flash does not get by. If it says no, all lights
        /// stay as they are in this picture.
        /// </summary>
        private void Light()
        {
            var map = _gate.Paint(LightSheet.Flash);
            foreach (var s in _lights)
            {
                if (s.WantsAlpha <= 0) continue;
                if (s == _dim)
                {
                    map.Lay(new LightBox(s.Wants.X, s.Wants.Y, s.Wants.Right, s.Wants.Bottom), 0, s.WantsAlpha);
                    continue;
                }
                float x = s.Wants.MiddleX, y = s.Wants.MiddleY, half = s.Wants.Width / 2;
                var ((left, right), (top, bottom)) = (map.Across(x - half, x + half), map.Down(y - half, y + half));
                for (var row = top; row <= bottom; row++)
                    for (var column = left; column <= right; column++)
                    {
                        var (atX, atY) = map.MiddleOf(column, row);
                        var far = (float)Math.Sqrt((atX - x) * (atX - x) + (atY - y) * (atY - y)) / half;
                        if (far < 1) map.Lay(column, row, s.WantsAlpha * (1 - far), s.WantsAlpha * (1 - far) * Bright);
                    }
            }
            if (!_gate.Shows()) return;
            foreach (var s in _lights) (s.Box, s.Alpha) = (s.Wants, s.WantsAlpha);
        }

        /// <summary>How bright the lights are, of 1: a pale gold.</summary>
        private const float Bright = .85f;

        /// <summary>In the order of the rows, one after the other. What is common goes when the common chests are open, what is rare after its own moment. More than there is time for fly together.</summary>
        private IEnumerable<Flight> Flights(float common, float by)
        {
            foreach (var rare in new[] { false, true })
            {
                var counted = _chests.Where(c => c.IsRare == rare).Select(c => (Chest: c, To: Array.Find(_counters, n => n.Thing == c.Thing.Id))).Where(c => c.To != null).ToArray();
                if (counted.Length == 0) continue;
                var at = rare ? counted.Max(c => c.Chest.OpensAt) + HoldMs + BackMs : common + ShownMs;
                var most = rare ? MostFlights : Math.Min(MostFlights, Math.Max(_counters.Length, (int)((by - at - FlyMs - RollMs) / FlyEachMs) + 1));
                // Each counter has one at least, then the rest as they lie there.
                var fly = counted.GroupBy(c => c.To).Select(g => g.First()).Concat(counted).Distinct().Take(most).OrderBy(c => Array.IndexOf(counted, c)).ToArray();
                for (var i = 0; i < fly.Length; i++)
                {
                    var (chest, to) = fly[i];
                    var brings = (long)chest.Thing.Count;
                    if (Array.FindIndex(fly, f => f.To == to) == i) brings += counted.Except(fly).Where(c => c.To == to).Sum(c => (long)c.Chest.Thing.Count);
                    yield return new Flight((rare ? "Fly/Rare " : "Fly/") + i, chest, to!, brings, at + i * FlyEachMs);
                }
            }
        }

        private static float Share(float since, float length) => Math.Min(1, Math.Max(0, since / length));

        /// <summary>There at once, and softly to its end.</summary>
        private static float Soft(float share) => 1 - (1 - share) * (1 - share) * (1 - share);

        private static float Ease(float share) => share * share * (3 - 2 * share);

        /// <summary>Over its goal and back to it.</summary>
        private static float Spring(float share, float over)
        {
            var left = share - 1;
            return 1 + (over + 1) * left * left * left + over * left * left;
        }

        private void Move(Chest c)
        {
            float since = Now - c.FallsAt, open = Now - c.OpensAt;
            if (since <= 0) return;
            float wide = 1, tall = 1, up = 0, side = 0, turn = 0;
            if (since < FallMs)
            {
                var way = since / FallMs; // as everything falls: slow, then fast
                up = c.Fall * (1 - way * way);
                if (!_still) (wide, tall) = (1 - .08f * way, 1 + .13f * way);
            }
            else
            {
                if (!_still) Land(since - FallMs, ref wide, ref tall, ref up);
                // Dust to both sides where it came down.
                var dust = Share(since - FallMs, 260);
                if (!_still) (c.Dust.Wants, c.Dust.WantsAlpha) = (new Box(c.Stands.MiddleX - 60 - 55 * Soft(dust), c.Stands.Bottom - 34, 120 + 110 * Soft(dust), 40), _calm ? 0 : .42f * (1 - dust));
            }
            var tremble = c.IsRare ? TrembleMs : DuckMs;
            if (open < 0 && open > -tremble && !_still)
            {
                var way = 1 + open / tremble;
                if (c.IsRare)
                {
                    side = 5.5f * way * (float)Math.Sin(Now * .085f);
                    turn = 3.2f * way * (float)Math.Sin(Now * .085f + 1);
                }
                // It ducks, and springs up into the moment in which it opens.
                var down = c.IsRare ? Share(way - .72f, .28f) : way;
                var duck = down < .65f ? (float)Math.Sin(down / .65f * Math.PI / 2) : 1 - 2 * Share(down - .65f, .35f);
                wide *= 1 + .13f * duck;
                tall *= 1 - .17f * duck;
            }
            var goes = 0f;
            if (open >= 0)
            {
                c.Body.Picture = c.IsRare ? Chest.RareOpen : Chest.Open;
                var pop = _still ? 0 : 1 - Soft(Share(open, 160));
                wide *= 1 + .2f * pop;
                tall *= 1 + .28f * pop;
                goes = Share(open - (c.IsRare ? 200 : 70), c.IsRare ? 180 : 120);
            }
            float size = ChestSize * (1 - .35f * goes), foot = c.Stands.Bottom - 12;
            c.Body.Box = new Box(c.Stands.MiddleX + side - size * wide / 2, foot - up - size * tall, size * wide, size * tall);
            c.Body.Turn = turn;
            c.Body.Alpha = Share(since, c.Fall < Fall ? 90 : 50) * (1 - goes);
            var near = 1 - .75f * up / c.Fall;
            c.Shadow.Box = new Box(c.Stands.MiddleX - 66 * near * wide, foot - 22, 132 * near * wide, 30);
            c.Shadow.Alpha = .75f * near * near * (1 - goes);
            Show(c, open - (c.IsRare ? 130 : 30));
            Shine(c, open);
        }

        /// <summary>It lands: flat under its own weight, one small hop, and flat once more, but less.</summary>
        private static void Land(float since, ref float wide, ref float tall, ref float up)
        {
            const float Flat = 80, Hop = 170, Again = 90;
            float flat;
            if (since < Flat) flat = .24f * (float)Math.Cos(since / Flat * Math.PI / 2);
            else if (since < Flat + Hop)
            {
                var way = (since - Flat) / Hop;
                up = 20 * 4 * way * (1 - way);
                flat = -.07f * (float)Math.Sin(way * Math.PI);
            }
            else if (since < Flat + Hop + Again) flat = .09f * (float)Math.Sin((since - Flat - Hop) / Again * Math.PI);
            else return;
            wide = 1 + flat * .8f;
            tall = 1 - flat;
        }

        /// <summary>The card springs up where the chest was, and the thing rises out of it.</summary>
        private void Show(Chest c, float since)
        {
            if (since <= 0) return;
            var share = Share(since, c.IsRare ? 380 : 220);
            var size = _still ? 1 : .35f + .65f * Spring(share, c.IsRare ? 3.2f : 2f);
            var rises = _still ? 0 : 46 * (1 - Soft(share));
            var large = (c.Large - 1) * (1 - Ease(Share(Now - c.OpensAt - HoldMs, BackMs)));
            size *= 1 + large;
            // It comes to the middle of the page, and goes back to where its chest stood. Of several each stays at its place.
            var away = c.Large > 1.5f ? large / (c.Large - 1) * Soft(share) : 0;
            var (inward, down) = ((540 - c.Stands.MiddleX) * away, (StageY - c.Stands.MiddleY) * away);
            if (c.IsRare && !_still) size *= 1 + .16f * (float)Math.Sin(Share(Now - c.OpensAt - HoldMs - BackMs, KnockMs * .7f) * Math.PI);
            c.Light = c.Stands.Moved(inward, down); // its light goes along
            foreach (var (spot, box, isThing) in c.Card) // an array: nothing is made
            {
                float x = c.Stands.MiddleX, y = c.Stands.MiddleY;
                spot.Box = new Box(x + inward + (box.X - x) * size, y + down + (box.Y - y) * size + (isThing ? rises : 0), box.Width * size, box.Height * size);
                spot.Alpha = Share(since, 30);
            }
        }

        /// <summary>One flash for each chest, hardly larger than its card, so that it does not add up with the one beside it. Whoever wants fewer flashes gets none, and a soft light for what is rare.</summary>
        private void Shine(Chest c, float open)
        {
            if (c.IsRare && open > -TrembleMs)
            {
                // From the first trembling on it only grows, until the lid is open: one light and not many.
                var grows = Share(open + TrembleMs, TrembleMs);
                var goes = 1 - Ease(Share(open - 450, RareLightMs - 500)); // it stays as long as the thing stands large
                var strong = (_calm ? .3f : .8f) * grows * grows * goes;
                Lay(c.Glow, c.Light, 210 + 130 * c.Large * Soft(Share(open + TrembleMs, TrembleMs + 200)), strong);
                if (!_calm) Lay(c.Rays, c.Light, 200 + 230 * c.Large * Soft(Share(open + 60, 420)), .95f * Share(open + 60, 110) * goes);
                c.Rays.Turn = _still ? 0 : open * .03f;
            }
            if (open < 0) return;
            // A second, smaller one where it knocks into its place.
            var knocks = open - HoldMs - BackMs;
            if (!_calm && c.IsRare && knocks > 0) Lay(c.Flash, c.Stands, 210 + 60 * Soft(Share(knocks, KnockMs)), .5f * (1 - Soft(Share(knocks, KnockMs))));
            else if (!_calm) Lay(c.Flash, c.Stands, c.IsRare ? 250 : 130 + 70 * Soft(Share(open, 200)), (c.IsRare ? .95f : .85f) * Share(open + 17, 34) * (1 - Soft(Share(open - 34, c.IsRare ? 330 : 230))));
        }

        private static void Lay(ChestSpot spot, Box around, float size, float alpha)
        {
            var box = new Box(around.MiddleX - size / 2, around.MiddleY - size / 2, size, size);
            if (spot.IsLight) (spot.Wants, spot.WantsAlpha) = (box, alpha);
            else (spot.Box, spot.Alpha) = (box, alpha);
        }

        private void Move(Flight f)
        {
            var since = Now - f.At;
            if (since < 0) return;
            if (since >= FlyMs)
            {
                foreach (var s in f.Spots) s.Alpha = 0;
                if (f.IsThere) return;
                f.IsThere = true;
                f.To.Take(f.Brings, Now);
                return;
            }
            // Two pale ones follow it, so that the eye keeps hold of the way.
            for (var i = 0; i < f.Spots.Length; i++)
            {
                var late = (f.Spots.Length - 1 - i) * 32;
                var way = Share(since - late, FlyMs);
                var (x, y, size) = f.Along(_way.At(way));
                if (!_still) size *= 1 + .22f * (float)Math.Sin(Math.Min(1, way / .35f) * Math.PI); // it takes a breath before it goes
                f.Spots[i].Box = new Box(x - size / 2, y - size / 2, size, size);
                f.Spots[i].Alpha = since < late ? 0 : (i == f.Spots.Length - 1 ? 1 : i == 1 ? .38f : .18f) * Share(since - late, 40);
            }
        }

        private void Move(Counter c)
        {
            if (Now < c.FirstAt) return;
            c.Roll(Now);
            // It stays bright until the last one is there. Going out between two of them it would flicker.
            var light = Share(Now - c.FirstAt + 17, 60) * (1 - Soft(Share(Now - c.LastAt - 40, LightMs - 40)));
            Lay(c.Light, c.Place, 168, (_calm ? .25f : .7f) * light);
            var hit = _still ? 0 : .3f * (1 - Soft(Share(Now - c.HitAt, 190)));
            Lay(c.Picture, c.Place, c.Place.Width * (1 + hit), light > 0 ? 1 : 0);
        }

        private sealed class Chest
        {
            public const string Open = "icon_chest", RareOpen = "chest_rare_open";

            public Chest(string id, int place, (DropThing Thing, Box Card, bool IsRare) what, Look look)
            {
                (Id, Place, Thing, Stands, Light, IsRare) = (id, place, what.Thing, what.Card, what.Card, what.IsRare);
                FallsAt = FirstMs + place * EachMs;
                Fall = place < DropsPage.Row ? ChestShow.Fall : FallLower; // not through those that stand above it
                ChestSpot New(string name, string picture, string tint, bool isLight = false) => new ChestSpot(id + name, picture, tint) { IsLight = isLight };
                Shadow = New("/Shadow", "chest_glow", "shade");
                Rays = New("/Rays", "burst", "chosen", true);
                Glow = New("/Glow", "chest_glow", "star", true);
                Body = New("/Chest", IsRare ? "chest_rare" : "chest_closed", "");
                Dust = New("/Dust", "chest_glow", "quiet", true);
                Flash = New("/Flash", "chest_glow", "chosen", true);
                Card = DropsPage.Pictures(id, what.Thing, what.Card, look).Select(p => (new ChestSpot(p.Id, p.Picture, p.Tint), p.Box, p.Id.EndsWith(DropsPage.ThingEnd, StringComparison.Ordinal)))
                    .Concat(IsRare ? new[] { (new ChestSpot(id + "/Edge", DropsPage.RareEdge, DropsPage.RareTint), what.Card.Grown(8), false) } : Array.Empty<(ChestSpot, Box, bool)>()).ToArray();
            }

            public string Id { get; }

            /// <summary>The how manieth of its row.</summary>
            public int Place { get; }
            public DropThing Thing { get; }
            public Box Stands { get; }
            public Box Light { get; set; }
            public bool IsRare { get; }

            /// <summary>So many times as large as its card it stands at first, when it is rare.</summary>
            public float Large { get; set; } = 1;
            public float FallsAt { get; }
            public float Fall { get; }
            public float OpensAt { get; set; }
            public ChestSpot Shadow { get; }
            public ChestSpot Rays { get; }
            public ChestSpot Glow { get; }
            public ChestSpot Dust { get; }
            public ChestSpot Body { get; }
            public ChestSpot Flash { get; }
            public (ChestSpot Spot, Box Box, bool IsThing)[] Card { get; }
        }

        private sealed class Flight
        {
            private readonly float _x, _y, _size, _bowX, _bowY;

            public Flight(string id, Chest from, Counter to, long brings, float at)
            {
                (To, Brings, At) = (to, brings, at);
                var thing = from.Card.Last(p => p.IsThing);
                (_x, _y, _size) = (thing.Box.MiddleX, thing.Box.MiddleY, thing.Box.Width);
                // The bow goes to the side on which it starts, and up before it goes down.
                _bowX = _x + (_x < 540 ? -1 : 1) * 130 + (to.Place.MiddleX - _x) * .2f;
                _bowY = _y + (to.Place.MiddleY - _y) * .3f - 60;
                Spots = Enumerable.Range(0, 3).Select(i => new ChestSpot(id + "/" + i, thing.Spot.Picture, thing.Spot.Tint)).ToArray();
            }

            public Counter To { get; }
            public long Brings { get; }
            public float At { get; }
            public bool IsThere { get; set; }

            /// <summary>The last one is the thing itself.</summary>
            public ChestSpot[] Spots { get; }

            public (float X, float Y, float Size) Along(float t)
            {
                float a = (1 - t) * (1 - t), b = 2 * t * (1 - t), c = t * t;
                return (a * _x + b * _bowX + c * To.Place.MiddleX, a * _y + b * _bowY + c * To.Place.MiddleY, _size + (To.Place.Width - _size) * t);
            }
        }

        private sealed class Counter
        {
            private long _from, _to;

            public Counter(string thing, Box place)
            {
                (Thing, Place) = (thing, place);
                Light = new ChestSpot("Total/" + thing + "/Light", "chest_glow", "chosen") { IsLight = true };
                Picture = new ChestSpot("Total/" + thing + "/Hit", "icon_" + Game.Menu.Things.Icon(thing), Game.Menu.Things.Tint(thing));
            }

            public string Thing { get; }
            public Box Place { get; }
            public ChestSpot Light { get; }
            public ChestSpot Picture { get; }
            public float FirstAt { get; private set; } = float.PositiveInfinity;
            public float LastAt { get; private set; }
            public float HitAt { get; private set; } = float.NegativeInfinity;
            public long Shown { get; private set; }

            public void Expect(float at) => (FirstAt, LastAt) = (Math.Min(FirstAt, at), Math.Max(LastAt, at));

            public void Take(long count, float now) => (_from, _to, HitAt) = (Shown, _to + count, now);

            public void Roll(float now) => Shown = _from + (long)((_to - _from) * (double)Soft(Share(now - HitAt, RollMs)));
        }
    }
}
