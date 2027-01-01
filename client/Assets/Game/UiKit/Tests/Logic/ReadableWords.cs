using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// How well the words of a page stand out, without Unity and wherever its list was pushed to: WCAG 2.2, 1.4.3, as tools/ui measures it in a picture.
    /// An outline counts as the ground, as there. Without one it is the plate below, in the color of its token (it is painted darker), and where there is
    /// none the brightest place a painting can have: white. Then comes what lies over the words, such as the dark at the end of a list.
    /// </summary>
    public static class ReadableWords
    {
        private static readonly Dictionary<string, float[]?> Fades = new Dictionary<string, float[]?>();

        /// <summary>Each word that can be seen, and its contrast in the weakest row of its letters.</summary>
        /// <param name="pieces">From the back to the front.</param>
        /// <param name="up">How far the list is pushed up, in units of the glass.</param>
        /// <param name="withOver">Also what lies over them. Not for a page whose lights and lids come and go: the pieces do not say how much of them is there.</param>
        public static IEnumerable<(string Id, float Contrast)> Of(IReadOnlyList<Piece> pieces, Look look, float up = 0, bool withOver = true)
        {
            Box Place(Piece p) => p.Window == null ? p.Box : p.Box.Moved(0, -up);
            Box? Seen(Piece p) => p.Window is { } w ? Place(p).Within(w) : Place(p);
            var sheet = pieces.ToList().FindLastIndex(p => p.Counts == "scrim"); // nobody has to read what is under it
            for (var i = sheet + 1; i < pieces.Count; i++)
            {
                var word = pieces[i];
                if (word.Kind != PieceKind.Word || !word.Text.Any(char.IsLetterOrDigit)) continue;
                var role = look.Role(word);
                var box = Place(word);
                var high = role.Size * .75f; // the capitals
                var ink = word.Lines ? box : new Box(box.X, box.MiddleY - high / 2, box.Width, high);
                if (!((word.Window is { } window ? ink.Within(window) : ink) is { } letters)) continue;
                var ground = role.Outline != "" ? Light(look.Color(role.Outline)) : Ground(pieces.Take(i).Where(p => Seen(p) is { } b && (Holds(b, letters) || IsSign(p) && b.Within(Written(word, letters, role)) != null)), look);
                var fill = Light(look.Color(word.WordColor == "" ? role.Color : word.WordColor));
                // What is sliced is a frame around something, hollow in its middle.
                var over = pieces.Skip(i + 1).Where(p => withOver && p.Kind == PieceKind.Picture && p.Counts == "art" && look.Slice(p.Picture) == 0 && p.Box.Width >= letters.Width && Seen(p)?.Within(letters) != null).ToArray();
                var worst = float.MaxValue;
                for (var y = letters.Y + .5f; y < letters.Bottom; y++)
                {
                    var (a, b) = (fill, ground);
                    foreach (var p in over.Where(p => Seen(p) is { } s && y >= s.Y && y < s.Bottom))
                    {
                        var paint = p.Tint == "" ? new Paint(1, 1, 1) : look.Color(p.Tint);
                        var alpha = paint.A * Alpha(p.Picture, (y - Place(p).Y) / p.Box.Height);
                        (a, b) = (a + (Light(paint) - a) * alpha, b + (Light(paint) - b) * alpha); // light adds up, as in Unity
                    }
                    worst = Math.Min(worst, (Math.Max(a, b) + .05f) / (Math.Min(a, b) + .05f));
                }
                yield return (word.Id, worst);
            }
        }

        private static bool IsSign(Piece p) => p.Kind == PieceKind.Picture && (p.Picture.StartsWith("icon_", StringComparison.Ordinal) || p.Picture.StartsWith("orb", StringComparison.Ordinal) || p.Picture.StartsWith("element_", StringComparison.Ordinal));

        /// <summary>Where the letters surely are, in a box that can be much wider: no letter of ours is narrower than a quarter of its size but i and l.</summary>
        private static Box Written(Piece word, Box box, Role role)
        {
            var wide = word.Lines ? box.Width : Math.Min(box.Width, word.Text.Length * role.Size * .25f);
            return new Box(word.Align == "left" ? box.X : word.Align == "right" ? box.Right - wide : box.MiddleX - wide / 2, box.Y, wide, box.Height);
        }

        private static bool Holds(Box a, Box b) => a.X <= b.X && a.Right >= b.Right && a.Y <= b.Y && a.Bottom >= b.Bottom;

        /// <summary>The light of the last thing painted there whose color is known. A painting can be white anywhere.</summary>
        private static float Ground(IEnumerable<Piece> below, Look look)
        {
            var light = 1f;
            foreach (var p in below.Where(p => p.Kind == PieceKind.Picture && p.Picture != "clear")) // an empty place
            {
                // What a plate is called after and how bright it is: KitTests.NoPlateIsBrighterThanItsColorSays holds that against the pictures.
                if (IsSign(p)) light = 1; // a star is as bright as gold, an orb as what it says
                else if (look.PlateOf(p) is { } plate) light += (Light(plate) - light) * plate.A;
                else if (p.Picture == "ground" && p.Tint != "") light += (Light(look.Color(p.Tint)) - light) * look.Color(p.Tint).A; // a veil
                else if (p.Counts == "box" || p.Tint == "") light = 1; // a line, a sign or a fade is not all of the ground
            }
            return light;
        }

        /// <summary>How much a picture hides, so far down from its top. All, when nobody knows: then the words under it are red and not forgotten.</summary>
        private static float Alpha(string picture, float down)
        {
            if (!Fades.TryGetValue(picture, out var rows))
            {
                var file = Directory.GetDirectories(Path.Combine(KitFiles.Assets, "Game")).Select(d => Path.Combine(d, "Resources/Looks/Plain"))
                    .Prepend(KitFiles.LookFile(Look.Plain)).Select(d => Path.Combine(d, "Pictures", picture + ".png")).FirstOrDefault(File.Exists);
                var bytes = file == null ? Array.Empty<byte>() : File.ReadAllBytes(file);
                Fades[picture] = rows = KitFiles.IsPicture(bytes) ? AlphaRows(bytes) : null;
            }
            return rows == null ? 1 : rows[Math.Min(rows.Length - 1, Math.Max(0, (int)(down * rows.Length)))];
        }

        /// <summary>The strongest alpha of each row.</summary>
        private static float[] AlphaRows(byte[] file)
        {
            var (wide, step, rows) = Rows(file);
            return rows.Select(r => step < 4 ? 1 : Enumerable.Range(0, wide).Max(x => r[x * 4 + 3]) / 255f).ToArray();
        }

        /// <summary>The rows of a PNG file, the uppermost first. Eight bits a color, not interlaced. https://www.w3.org/TR/png-3/#9Filters</summary>
        public static (int Wide, int Step, byte[][] Rows) Rows(byte[] file)
        {
            int Four(int at) => file[at] << 24 | file[at + 1] << 16 | file[at + 2] << 8 | file[at + 3];
            int wide = Four(16), high = Four(20), step = file[25] == 6 ? 4 : file[25] == 2 ? 3 : throw new NotSupportedException("color type " + file[25]);
            Assert.AreEqual((8, 0), ((int)file[24], (int)file[28]));
            using var packed = new MemoryStream();
            for (var at = 8; at < file.Length; at += Four(at) + 12)
                if (file[at + 4] == 'I' && file[at + 5] == 'D') packed.Write(file, at + 8, Four(at));
            packed.Position = 2; // the head of zlib
            using var plain = new MemoryStream();
            using (var unzip = new DeflateStream(packed, CompressionMode.Decompress)) unzip.CopyTo(plain);
            var data = plain.ToArray();
            var rows = new byte[high][];
            var above = new byte[wide * step];
            for (var y = 0; y < high; y++)
            {
                var row = rows[y] = new byte[wide * step];
                var from = y * (wide * step + 1);
                for (var i = 0; i < row.Length; i++)
                {
                    int left = i < step ? 0 : row[i - step], up = above[i], corner = i < step ? 0 : above[i - step], guess = left + up - corner;
                    int a = Math.Abs(guess - left), b = Math.Abs(guess - up), c = Math.Abs(guess - corner);
                    row[i] = (byte)(data[from + 1 + i] + (data[from] switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, _ => a <= b && a <= c ? left : b <= c ? up : corner }));
                }
                above = row;
            }
            return (wide, step, rows);
        }

        private static float Light(Paint c)
        {
            float One(float v) => v <= .04045f ? v / 12.92f : (float)Math.Pow((v + .055) / 1.055, 2.4);
            return .2126f * One(c.R) + .7152f * One(c.G) + .0722f * One(c.B);
        }
    }
}
