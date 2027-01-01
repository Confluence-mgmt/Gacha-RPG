using System;
using System.Collections.Generic;

namespace Game.FramePlayer
{
    public enum PlayEase { Out, In, Even, Both }

    /// <summary>A way out of the glass: over its upper edge, or at the side of the enemy, or at his own side.</summary>
    public enum PlayExit { None, Up, Left, Right }

    /// <summary>How much room there is, in pixels of the art, from where the fight has him.</summary>
    public readonly struct PlayRoom
    {
        /// <summary>He is never so close that a blow has no way at all.</summary>
        private const float Least = 24;

        public PlayRoom(float near, float deep, float ahead, float behind, float over, float tall = 110) =>
            (Near, Deep, Ahead, Behind, Over, Tall) = (Math.Max(Least, near), Math.Max(0, deep), ahead, behind, over, tall);

        /// <summary>To the edge of whom he strikes, and how wide that one is from there.</summary>
        public float Near { get; }
        public float Deep { get; }

        /// <summary>To the edge of the glass on the side of the enemy, to the other one, and from his soles to its upper edge.</summary>
        public float Ahead { get; }
        public float Behind { get; }
        public float Over { get; }

        /// <summary>How tall the one is whom he strikes.</summary>
        public float Tall { get; }

        /// <summary>Before anybody knows the fight, and for whoever aims at nobody.</summary>
        public static readonly PlayRoom Usual = new PlayRoom(40, 60, 300, 120, 420);
    }

    /// <summary>What he shows at one moment of a play, and where. From his place in the fight, in pixels of the art: X below 0 is to the enemy.</summary>
    public readonly struct PlayShot
    {
        public PlayShot(int pose, float x, float up, float turn, bool looksBack, float wide, float high, int ghosts) =>
            (Pose, X, Up, Turn, LooksBack, Wide, High, Ghosts) = (pose, x, up, turn, looksBack, wide, high, ghosts);

        /// <summary>The picture, from 1, of the action "play".</summary>
        public int Pose { get; }
        public float X { get; }
        public float Up { get; }

        /// <summary>In degrees, forward: where he looks.</summary>
        public float Turn { get; }
        public bool LooksBack { get; }
        public float Wide { get; }
        public float High { get; }
        public int Ghosts { get; }

        /// <summary>The point about which he leans, over his soles: they themselves while he stands, and the middle of his body in the air.</summary>
        public static float MiddleAt(float up) => Math.Min(Middle, up);
        private const float Middle = 55;
    }

    /// <summary>A thing of light on its way from him to whom he strikes: the action "bolt", which looks to the enemy. From his place, as in PlayShot.</summary>
    public readonly struct BoltShot
    {
        public BoltShot(float x, float up, float turn) => (X, Up, Turn) = (x, up, turn);

        public float X { get; }
        public float Up { get; }
        public float Turn { get; }
    }

    /// <summary>
    /// One ability of a hero who moves by code, as art-src/units/plays.py writes it (T-259): from tick `at` he shows a pose and goes somewhere. The ticks are those of the fight, the ways
    /// are laid on whatever place he has there, so he lands at the edge of a hound and of a giant, and is never cut off by the glass.
    /// </summary>
    public sealed class PlaySheet
    {
        /// <summary>A body that was pressed or drawn out is itself again after so many ticks.</summary>
        private const float Springs = 4;

        /// <summary>With less movement: this part of each way and lean, nobody behind the enemy, nobody out of the glass.</summary>
        public const float CalmShare = .3f, CalmWay = .5f;

        private const float Somersault = 45;
        private const float Chest = .5f, Aside = 30; // of whom he strikes; and how far to the side goes what goes up
        private const float Beyond = 20; // pixels behind the edge, for who is out

        private readonly Line[] _lines;
        private readonly double[] _hits;
        private readonly double _lasts;
        private readonly Bolt[] _bolts;
        private readonly Extent[] _sizes;

        private PlaySheet(Line[] lines, double[] hits, double lasts, Extent[] sizes, Bolt[] bolts) => (_lines, _hits, _lasts, _sizes, _bolts) = (lines, hits, lasts, sizes, bolts);

        /// <summary>At which ticks he strikes, as the config was when the file was written.</summary>
        public IReadOnlyList<double> Hits => _hits;

        /// <summary>False: the rules have another number of hits by now. Then he moves as somebody without plays, and by_code.py has to run again.</summary>
        public bool Fits(int hits) => hits == _hits.Length;

        /// <param name="ticks">Since the action began.</param>
        /// <param name="hits">Those of the config. When a tick of it moved, the play stretches with it: the picture of a blow is always there in the tick of its hit.</param>
        public PlayShot At(double ticks, int[] hits, int lasts, in PlayRoom room, bool isCalm)
        {
            return ShotAt(OwnTime(Math.Max(0, ticks), hits, lasts), room, isCalm);
        }

        private PlayShot ShotAt(double now, in PlayRoom room, bool isCalm)
        {
            var i = _lines.Length - 1;
            while (i > 0 && _lines[i].At > now + 1e-6) i--;
            var line = _lines[i];
            var (x, up) = Place(i, room, isCalm);
            float fromX = 0, fromUp = 0, fromTurn = 0;
            if (i > 0)
            {
                (fromX, fromUp) = Place(i - 1, room, isCalm);
                fromTurn = _lines[i - 1].Turn % 360; // once round is as before
            }
            var age = (float)(now - line.At);
            var share = line.Go > 0 ? Math.Min(1, age / line.Go) : 1;
            var (goes, springs, much) = (Ease(line.Ease, share), Math.Max(0, 1 - (age / Springs)), isCalm ? CalmShare : 1);
            var turn = isCalm && (Math.Abs(line.Turn) > Somersault || Math.Abs(fromTurn) > Somersault) ? 0 : (fromTurn + ((line.Turn - fromTurn) * goes)) * much;
            (x, up) = (fromX + ((x - fromX) * goes), fromUp + ((up - fromUp) * goes) + (4 * share * (1 - share) * line.Arc * much));
            if (line.Exit == PlayExit.None && (i == 0 || _lines[i - 1].Exit == PlayExit.None || share >= 1))
            {
                var size = _sizes[line.Pose - 1].Turned(turn, up, line.LooksBack); // on his way he leans otherwise than at its end
                (x, up) = (Inside(x, size, room), Math.Min(up, Math.Max(0, room.Over - size.Top)));
            }
            return new PlayShot(line.Pose, x, up, turn, line.LooksBack,
                1 + ((line.Wide - 1) * springs * much), 1 + ((line.High - 1) * springs * much), isCalm || share >= 1 ? 0 : line.Ghosts);
        }

        /// <summary>How many things of light leave him.</summary>
        public int Bolts => _bolts.Length;

        /// <summary>Null: it has not left him yet, or it is there.</summary>
        public BoltShot? BoltAt(int bolt, double ticks, int[] hits, int lasts, in PlayRoom room, bool isCalm)
        {
            var one = _bolts[bolt];
            var share = (float)((OwnTime(Math.Max(0, ticks), hits, lasts) - one.At) / one.Go);
            if (!(share >= 0) || share > 1) return null;
            var him = ShotAt(one.At, room, isCalm);
            float x = him.X + (him.LooksBack ? -one.X : one.X), up = him.Up + one.Up;
            float toX = one.IsUp ? x - Aside : -(room.Near + (room.Deep / 2)), toUp = one.IsUp ? room.Over + Beyond : room.Tall * Chest;
            var turn = (float)(Math.Atan2(up - toUp, x - toX) * 180 / Math.PI); // it points to the left, as he does
            return new BoltShot(x + ((toX - x) * share), up + ((toUp - up) * share), turn);
        }

        /// <summary>Evenly between two hits.</summary>
        private double OwnTime(double ticks, int[] hits, int lasts)
        {
            double from = 0, ownFrom = 0;
            for (var i = 0; i < _hits.Length; i++)
            {
                if (ticks < hits[i]) return ownFrom + ((ticks - from) / (hits[i] - from) * (_hits[i] - ownFrom));
                (from, ownFrom) = (hits[i], _hits[i]);
            }
            return lasts <= from ? ownFrom + (ticks - from) : ownFrom + ((ticks - from) / (lasts - from) * (_lasts - ownFrom));
        }

        private (float X, float Up) Place(int at, in PlayRoom room, bool isCalm)
        {
            var line = _lines[at];
            var size = _sizes[line.Pose - 1].Turned(line.Turn, line.Up, line.LooksBack);
            float ahead = Math.Min(1, line.Way), through = Math.Max(0, line.Way - 1);
            var x = Inside(isCalm ? -(room.Near * ahead * CalmWay) + (line.X * CalmShare) : line.X - (room.Near * ahead) - (room.Deep * through), size, room);
            // He goes where the picture that comes next fits in too: a long sword may not push him aside in the moment of the blow.
            var top = size.Top;
            if (at + 1 < _lines.Length && _lines[at + 1] is { Go: 0, Exit: PlayExit.None } next)
            {
                var follows = _sizes[next.Pose - 1].Turned(next.Turn, next.Up, next.LooksBack);
                (x, top) = (Inside(x, follows, room), Math.Max(top, follows.Top));
            }
            if (isCalm) return (x, line.Exit == PlayExit.None ? line.Up * CalmShare : 0);
            return line.Exit switch
            {
                PlayExit.Up => (x, room.Over - size.Low + Beyond),
                PlayExit.Left => (-room.Ahead - size.Right - Beyond, line.Up),
                PlayExit.Right => (room.Behind - size.Left + Beyond, line.Up),
                _ => (x, Math.Min(line.Up, Math.Max(0, room.Over - top))),
            };
        }

        /// <summary>His whole picture on the glass. But where the fight has put him he may always be.</summary>
        private static float Inside(float x, in Extent size, in PlayRoom room) => Math.Max(Math.Min(0, -room.Ahead - size.Left), Math.Min(Math.Max(0, room.Behind - size.Right), x));

        private static float Ease(PlayEase how, float share) => how switch
        {
            PlayEase.Out => 1 - ((1 - share) * (1 - share)),
            PlayEase.In => share * share,
            PlayEase.Both => share * share * (3 - (2 * share)),
            _ => share,
        };

        internal static PlaySheet Read(Reading row, IReadOnlyList<FramePicture> poses)
        {
            var (hits, rows) = (row.List("hits"), row.List("lines"));
            if (rows.Length == 0) throw row.Fault("there is no line in it");
            var sizes = new Extent[poses.Count];
            for (var i = 0; i < sizes.Length; i++)
                sizes[i] = new Extent((float)(-poses[i].PivotX * poses[i].Width), (float)((1 - poses[i].PivotX) * poses[i].Width), (float)(-poses[i].PivotY * poses[i].Height), (float)((1 - poses[i].PivotY) * poses[i].Height));
            var lines = new Line[rows.Length];
            for (var i = 0; i < lines.Length; i++)
            {
                var r = rows[i];
                lines[i] = new Line(r.Number("at"), r.Whole("pose", 1, poses.Count), r.Number("way", 0), r.Number("x", 0), r.Number("up", 0), r.Number("go", 0), r.Number("rot", 0), r.Has("ghosts") ? r.Whole("ghosts", 0, 4) : 0,
                    r.Has("flip") && r.Flag("flip"), r.Number("arc", 0), r.Number("wide", 1), r.Number("high", 1), r.Has("out") ? Word<PlayExit>(r, "out") : PlayExit.None, r.Has("ease") ? Word<PlayEase>(r, "ease") : PlayEase.Out);
                if (i > 0 && lines[i].At < lines[i - 1].At) throw r.Fault("comes before the line above it");
                if (i > 0 && lines[i - 1].At + lines[i - 1].Go > lines[i].At + .02) throw r.Fault("begins while the line above it is still on its way");
            }
            if (lines[0].At != 0) throw rows[0].Fault("the first line has to begin at 0");
            var bolts = row.Has("bolts") ? Array.ConvertAll(row.List("bolts"), ReadBolt) : Array.Empty<Bolt>();
            return new PlaySheet(lines, Array.ConvertAll(hits, h => (double)h.Whole(0, 10_000)), row.Whole("lasts", 1, 10_000), sizes, bolts);
        }

        private static Bolt ReadBolt(Reading row)
        {
            var from = row.Numbers("from", 2);
            var go = row.Number("go");
            if (!(go > 0)) throw row.Fault("it needs time for its way");
            return new Bolt(row.Number("at"), go, (float)from[0], (float)from[1], row.Text("to") switch { "up" => true, "enemy" => false, _ => throw row.Fault($"nobody knows the way '{row.Text("to")}'") });
        }

        private static T Word<T>(Reading row, string name) where T : struct, Enum =>
            Enum.TryParse<T>(row.Text(name), true, out var word) && Enum.IsDefined(typeof(T), word) ? word : throw row.Fault($"nobody knows the word '{row.Text(name)}' for '{name}'");

        /// <summary>A picture seen from the soles.</summary>
        private readonly struct Extent
        {
            public Extent(float left, float right, float low, float top) => (Left, Right, Low, Top) = (left, right, low, top);

            public float Left { get; }
            public float Right { get; }
            public float Low { get; }
            public float Top { get; }

            /// <summary>The same when he leans. Forward is to the left here, as the files look.</summary>
            public Extent Turned(float degrees, float up, bool looksBack)
            {
                var radians = degrees * Math.PI / 180;
                float c = (float)Math.Cos(radians), s = (float)Math.Sin(radians), middle = PlayShot.MiddleAt(up);
                float left = float.MaxValue, right = float.MinValue, low = float.MaxValue, top = float.MinValue;
                for (var corner = 0; corner < 4; corner++)
                {
                    float x = (corner & 1) == 0 ? Left : Right, y = ((corner & 2) == 0 ? Low : Top) - middle, atX = (c * x) - (s * y), atY = (s * x) + (c * y) + middle;
                    (left, right, low, top) = (Math.Min(left, atX), Math.Max(right, atX), Math.Min(low, atY), Math.Max(top, atY));
                }
                return looksBack ? new Extent(-right, -left, low, top) : new Extent(left, right, low, top);
            }
        }

        private readonly struct Line
        {
            public Line(float at, int pose, float way, float x, float up, float go, float turn, int ghosts, bool looksBack, float arc, float wide, float high, PlayExit exit, PlayEase ease) =>
                (At, Pose, Way, X, Up, Go, Turn, Ghosts, LooksBack, Arc, Wide, High, Exit, Ease) = (at, pose, way, x, up, go, turn, ghosts, looksBack, arc, wide, high, exit, ease);

            public float At { get; }
            public int Pose { get; }
            public float Way { get; }
            public float X { get; }
            public float Up { get; }
            public float Go { get; }
            public float Turn { get; }
            public int Ghosts { get; }
            public bool LooksBack { get; }
            public float Arc { get; }
            public float Wide { get; }
            public float High { get; }
            public PlayExit Exit { get; }
            public PlayEase Ease { get; }
        }

        private readonly struct Bolt
        {
            public Bolt(float at, float go, float x, float up, bool isUp) => (At, Go, X, Up, IsUp) = (at, go, x, up, isUp);

            public float At { get; }
            public float Go { get; }
            public float X { get; }
            public float Up { get; }
            public bool IsUp { get; }
        }
    }
}
