using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.UiKit
{
    /// <summary>layout.json, as tools/ui/README.md describes it. Everything counts from the top left, in units of the canvas.</summary>
    public static class CaptureFile
    {
        /// <summary>ink: the boxes of the letters of a word, one for each line. picture and bare are null when nothing could draw them.</summary>
        public static string Write(IEnumerable<Piece> pieces, Look look, Glass glass, Func<Piece, IReadOnlyList<Box>> ink, byte[]? picture, byte[]? bare)
        {
            var file = new JObject { ["version"] = 1 };
            if (picture != null && bare != null) file["sha256"] = new JObject { ["picture.png"] = Sha(picture), ["bare.png"] = Sha(bare) };
            file["canvas"] = new JArray(Short(glass.Width), Short(glass.Height));
            file["safe"] = Numbers(glass.Safe);
            file["elements"] = new JArray(pieces.Where(p => p.Box.Width > 0).Select(p => Describe(p, look, ink)));
            return file.ToString(Formatting.Indented);
        }

        private static JObject Describe(Piece p, Look look, Func<Piece, IReadOnlyList<Box>> ink)
        {
            var o = new JObject { ["id"] = p.Id, ["kind"] = p.Counts, ["rect"] = Numbers(p.Box) };
            if (p.Hit != null) o["hit"] = Numbers(p.Hit.Value);
            if (p.Window != null)
            {
                o["clip"] = Numbers(p.Window.Value);
                o["scroll"] = "y";
            }
            if (p.Part != null) o["part"] = p.Part;
            if (p.Kind != PieceKind.Word)
            {
                if (p.Counts == "box" || p.Counts == "mark") o["painted"] = true;
                return o;
            }
            var role = look.Role(p.Role);
            var color = p.WordColor == "" ? role.Color : p.WordColor;
            o["text"] = p.Text;
            o["size"] = role.Size;
            o["font"] = role.Family;
            o["color"] = look.Color(color).Hex;
            o["lines"] = new JArray(ink(p).Select(Numbers));
            o["tokens"] = new JObject { ["color"] = "color." + color, ["size"] = role.SizeName, ["font"] = "font." + (role.Family == look.Font("text") ? "text" : "heading") };
            return o;
        }

        private static JArray Numbers(Box b) => new JArray(Short(b.X), Short(b.Y), Short(b.Width), Short(b.Height));
        private static double Short(float value) => Math.Round(value, 2);

        private static string Sha(byte[] data)
        {
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(data).Select(b => b.ToString("x2")));
        }
    }
}
