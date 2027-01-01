using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.FramePlayer
{
    /// <summary>A point in pixels of the art, seen from the ground between the feet: X to the right, Y up.</summary>
    public readonly struct ArtPoint : IEquatable<ArtPoint>
    {
        public ArtPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }
        public double Y { get; }

        public bool Equals(ArtPoint other) => X == other.X && Y == other.Y;
        public override bool Equals(object? obj) => obj is ArtPoint other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X}, {Y})";
    }

    /// <summary>One atlas picture as animation.json names it.</summary>
    public sealed class AtlasFile
    {
        internal AtlasFile(string file, int width, int height)
        {
            File = file;
            Width = width;
            Height = height;
        }

        public string File { get; }
        public int Width { get; }
        public int Height { get; }

        /// <summary>What is wrong with a picture of this size, or null.</summary>
        public string? Fault(int width, int height) => width == Width && height == Height ? null
            : $"{File} is {width} x {height}, animation.json says {Width} x {Height}. A picture of another pack, or Unity made it smaller";
    }

    /// <summary>
    /// Where one frame lies in its atlas, in Unity's own way of counting: from the bottom left, y up. The files count from the top
    /// left. Equal frames of the packer (held poses) are one and the same object here, so that they become one sprite.
    /// </summary>
    public sealed class FramePicture
    {
        internal FramePicture(int atlas, int x, int y, int width, int height, double pivotX, double pivotY)
        {
            Atlas = atlas;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            PivotX = pivotX;
            PivotY = pivotY;
        }

        public int Atlas { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }

        /// <summary>The ground between the feet, in shares of this picture. Often outside of 0 to 1, when the feet are cut away.</summary>
        public double PivotX { get; }

        public double PivotY { get; }
    }

    /// <summary>An effect that starts on a frame: which one, and where.</summary>
    public sealed class FrameEffect
    {
        internal FrameEffect(int frame, string id, string at, ArtPoint place)
        {
            Frame = frame;
            Id = id;
            At = at;
            Place = place;
        }

        /// <summary>From 1.</summary>
        public int Frame { get; }

        public string Id { get; }

        /// <summary>The name of the anchor, such as "weapon". "pivot" is the ground between the feet.</summary>
        public string At { get; }

        public ArtPoint Place { get; }
    }

    /// <summary>One action of one set. Frames count from 1 (ruling R26).</summary>
    public sealed class SetAction
    {
        internal SetAction(string name, FramePicture[] pictures, bool loop, int loopFrom, int? smear, int[] hits, FrameEffect[] effects, ArtPoint[] path, double[] shade)
        {
            Name = name;
            Pictures = pictures;
            Loop = loop;
            LoopFrom = loopFrom;
            Smear = smear;
            Hits = hits;
            Effects = effects;
            Path = path;
            Shade = shade;
        }

        public string Name { get; }

        /// <summary>One for each frame: frame 1 is Pictures[0].</summary>
        public IReadOnlyList<FramePicture> Pictures { get; }

        public bool Loop { get; }
        public int LoopFrom { get; }
        public int? Smear { get; }
        public IReadOnlyList<int> Hits { get; }
        public IReadOnlyList<FrameEffect> Effects { get; }

        /// <summary>
        /// One for each frame: how far his feet are from his place, X to the right as the files look, Y up. The pictures have it in them already. It is for whoever draws his
        /// shadow or hangs something on him. Empty: he stays where he is.
        /// </summary>
        public IReadOnlyList<ArtPoint> Path { get; }

        /// <summary>One for each frame: so far to the right of his feet's place lies the middle of his shadow, for whoever stands beside the middle of his canvas. Empty: 0.</summary>
        public IReadOnlyList<double> Shade { get; }
    }

    /// <summary>One animation.json: what the packer of tools/art/post wrote for a unit, or for one part of a boss.</summary>
    public sealed class FrameSet
    {
        public const string FileName = "animation.json";

        private FrameSet(string name, int fps, int width, int height, AtlasFile[] atlases, Dictionary<string, SetAction> actions, bool isPixels, Dictionary<string, PlaySheet> plays)
        {
            Plays = plays;
            IsPixels = isPixels;
            Name = name;
            Fps = fps;
            Width = width;
            Height = height;
            Atlases = atlases;
            Actions = actions;
        }

        public string Name { get; }
        public int Fps { get; }

        /// <summary>"pixels": true. True pixel art (ruling R66), so its atlases go to the phone without loss.</summary>
        public bool IsPixels { get; }

        /// <summary>Of the canvas every frame was drawn on: 384 x 384, a boss 768 x 768.</summary>
        public int Width { get; }

        public int Height { get; }
        public IReadOnlyList<AtlasFile> Atlases { get; }
        public IReadOnlyDictionary<string, SetAction> Actions { get; }

        /// <summary>The action whose pictures the lines of Plays name. Nobody plays it by itself.</summary>
        public const string PlayAction = "play";

        /// <summary>The action with the one picture of what flies from him to whom he strikes.</summary>
        public const string BoltAction = "bolt";

        /// <summary>For a hero who moves by code: what he shows when and where he goes, for each of his abilities. Empty for everybody else.</summary>
        public IReadOnlyDictionary<string, PlaySheet> Plays { get; }

        /// <summary>Throws FormatException with the place and the reason. name: for these words, such as "u01".</summary>
        public static FrameSet Read(string json, string name)
        {
            var file = Reading.Of(json, $"{name}/{FileName}");
            var size = file.Wholes("frame_size", 2);
            if (size[0] < 1 || size[1] < 1) throw file.Fault("'frame_size' is empty");
            var pivot = file.Numbers("pivot", 2);
            var atlases = file.List("atlases").Select(a => (Row: a, File: a.Text("file"), Size: a.Wholes("size", 2))).Select(a =>
                a.Size[0] > 0 && a.Size[1] > 0 && IsPlainName(a.File) ? new AtlasFile(a.File, a.Size[0], a.Size[1]) : throw a.Row.Fault("needs a plain file name and a size")).ToArray();

            ArtPoint FromPivot(double[] p) => new ArtPoint(p[0] - pivot[0], pivot[1] - p[1]);
            var places = new Dictionary<string, ArtPoint> { ["pivot"] = new ArtPoint(0, 0) };
            if (file.Has("anchors"))
                foreach (var (anchor, _) in file.Entries("anchors"))
                    places[anchor] = FromPivot(file.Get("anchors").Numbers(anchor, 2));

            var known = new Dictionary<(int, int, int, int, int, int, int), FramePicture>();
            FramePicture Picture(Reading sprite)
            {
                var atlas = sprite.Whole("atlas", 0, atlases.Length - 1);
                int[] r = sprite.Wholes("rect", 4), o = sprite.Wholes("offset", 2);
                if (r[0] < 0 || r[1] < 0 || r[2] < 1 || r[3] < 1 || r[0] + r[2] > atlases[atlas].Width || r[1] + r[3] > atlases[atlas].Height)
                    throw sprite.Fault("'rect' does not lie in its atlas");
                var key = (atlas, r[0], r[1], r[2], r[3], o[0], o[1]);
                return known.TryGetValue(key, out var picture) ? picture : known[key] = new FramePicture(atlas, r[0], atlases[atlas].Height - r[1] - r[3], r[2], r[3],
                    (pivot[0] - o[0]) / r[2], (o[1] + r[3] - pivot[1]) / r[3]);
            }

            SetAction Action(string action, Reading row)
            {
                var pictures = row.List("sprites").Select(Picture).ToArray();
                var frames = row.Whole("frames", 1, 10_000);
                if (pictures.Length != frames) throw row.Fault($"{frames} frames, but {pictures.Length} sprites");
                var loop = row.Flag("loop");
                var path = row.Has("path") ? row.List("path").Select(p => p.Numbers(2)).Select(p => new ArtPoint(p[0], p[1])).ToArray() : Array.Empty<ArtPoint>();
                if (path.Length > 0 && path.Length != frames) throw row.Fault($"{frames} frames, but 'path' has {path.Length}");
                var shade = row.Has("shade") ? row.Numbers("shade", frames) : Array.Empty<double>();
                return new SetAction(action, pictures, loop, loop && row.Has("loop_from") ? row.Whole("loop_from", 1, frames) : 1,
                    row.Has("smear") ? row.Whole("smear", 1, frames) : (int?)null,
                    row.List("hits").Select(h => h.Whole(1, frames)).Distinct().OrderBy(h => h).ToArray(),
                    row.List("effects").Select(e => new FrameEffect(e.Whole("frame", 1, frames), e.Text("id"), e.Text("at"),
                        places.TryGetValue(e.Text("at"), out var place) ? place : throw e.Fault($"nobody knows the place '{e.Text("at")}'"))).ToArray(), path, shade);
            }

            var actions = file.Entries("actions").ToDictionary(a => a.Name, a => Action(a.Name, a.Value), StringComparer.Ordinal);
            if (actions.Count == 0) throw file.Fault("there is no action in it");
            var plays = new Dictionary<string, PlaySheet>(StringComparer.Ordinal);
            if (file.Has("plays"))
            {
                if (!actions.TryGetValue(PlayAction, out var poses)) throw file.Fault($"there are plays, but no action '{PlayAction}' with their pictures");
                var shapes = Array.ConvertAll(file.List("shapes"), r => r.List("outline").SelectMany(p => p.Numbers(2)).Select(n => (float)n).ToArray());
                if (shapes.Length != poses.Pictures.Count) throw file.Fault($"{poses.Pictures.Count} pictures of plays, but {shapes.Length} 'shapes'");
                foreach (var (play, row) in file.Entries("plays"))
                {
                    plays[play] = PlaySheet.Read(row, poses.Pictures, shapes);
                    if (plays[play].Bolts > 0 && !actions.ContainsKey(BoltAction)) throw row.Fault($"something flies, but there is no action '{BoltAction}' with its picture");
                }
            }
            return new FrameSet(name, file.Whole("fps", 1, 120), size[0], size[1], atlases, actions, file.Has("pixels") && file.Flag("pixels"), plays);
        }

        /// <summary>A name in the same folder, not a way out of it.</summary>
        internal static bool IsPlainName(string name) => name.Length > 0 && name[0] != '.' && name.IndexOfAny(new[] { '/', '\\', ':' }) < 0;
    }
}
