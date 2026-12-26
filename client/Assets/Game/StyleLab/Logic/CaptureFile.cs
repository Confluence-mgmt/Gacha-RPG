using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.StyleLab
{
    /// <summary>layout.json, as tools/ui/README.md describes it. Everything counts from the top left, in units of the canvas.</summary>
    public static class CaptureFile
    {
        public static string Write(Placing placing, ScreenLayout layout, StyleTokens tokens, IReadOnlyDictionary<string, Role> roles,
            float width, float height, Box safe, Func<Element, IReadOnlyList<Box>> ink, byte[]? picture, byte[]? bare)
        {
            var elements = new JArray();
            foreach (var e in layout.Elements)
            {
                var o = new JObject { ["id"] = e.Id, ["kind"] = e.Kind, ["rect"] = Numbers(placing.Rect(e)) };
                var hit = placing.Hit(e);
                if (hit != null && e.Kind != "art") o["hit"] = Numbers(hit.Value);
                if (e.Part != null) o["part"] = e.Part;
                if (e.Kind == "text")
                {
                    var role = roles[e.Role!];
                    o["text"] = e.Text;
                    o["size"] = tokens.Size(role.Size);
                    o["font"] = tokens.Font(role.Font);
                    o["color"] = tokens.Color(role.Color).Hex;
                    o["lines"] = new JArray(ink(e).Select(Numbers));
                    o["tokens"] = new JObject { ["color"] = "color." + role.Color, ["size"] = "size." + role.Size, ["font"] = "font." + role.Font };
                }
                else if (e.Kind != "art") o["painted"] = true;
                elements.Add(o);
            }
            var file = new JObject { ["version"] = 1 };
            if (picture != null && bare != null) file["sha256"] = new JObject { ["picture.png"] = Sha(picture), ["bare.png"] = Sha(bare) };
            file["canvas"] = new JArray(width, height);
            file["safe"] = Numbers(safe);
            file["elements"] = elements;
            return file.ToString(Formatting.Indented);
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
