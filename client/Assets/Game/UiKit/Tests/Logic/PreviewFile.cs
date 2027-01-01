using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>What Preview~/preview.mjs draws, on a machine without Unity: client/Build/pieces/(look)/(screen)/(glass).json, which is not in the repo. With the largest words the look is called Largest: LargeTextTests writes it.</summary>
    public static class PreviewFile
    {
        /// <summary>Whoever wants to look at every page of the game, as LargeTextTests does.</summary>
        public static Action<string, string, IReadOnlyList<Piece>, Look, Glass>? Reader { get; set; }

        /// <param name="build">client/Build</param>
        public static void Write(string build, string screen, string glassName, IReadOnlyList<Piece> pieces, Look look, Glass glass)
        {
            // Every page of the game comes by here. A sign that nobody has painted would be an empty button in Unity.
            var signs = Path.Combine(KitFiles.LookFile(Look.Plain), "Pictures");
            var gone = pieces.Where(p => p.Kind == PieceKind.Picture && (p.Picture.StartsWith("icon_", System.StringComparison.Ordinal) || p.Picture.StartsWith("element_", System.StringComparison.Ordinal)))
                .Where(p => !File.Exists(Path.Combine(signs, p.Picture + ".png"))).Select(p => p.Id + ": " + p.Picture).ToArray();
            CollectionAssert.IsEmpty(gone, screen + " asks for a sign that is not there");
            Reader?.Invoke(screen, glassName, pieces, look, glass);
            foreach (var p in pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "")) Assert.That(look.Role(p).Size, Is.GreaterThanOrEqualTo(KitTests.Smallest), screen + " " + p.Id);
            // A page is for one thing. Every page of every feature comes by here.
            Assert.That(KitTests.Jewels(pieces.Skip(pieces.ToList().FindLastIndex(p => p.Counts == "scrim") + 1)).Length, Is.LessThanOrEqualTo(1), screen + " " + glassName + " calls twice");
            var file = Path.Combine(build, "pieces", look.LetterScale > 1 ? "Largest" : look.Name, screen, glassName + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, new JObject
            {
                ["pieces"] = new JArray(pieces.Select(p => new JObject
                {
                    ["id"] = p.Id,
                    ["kind"] = p.Kind.ToString(),
                    ["box"] = new JArray(p.Box.X, p.Box.Y, p.Box.Width, p.Box.Height),
                    ["picture"] = p.Picture,
                    ["tint"] = p.Tint == "" ? "" : look.Color(p.Tint).Hex,
                    ["alpha"] = p.Tint == "" ? 1 : look.Color(p.Tint).A,
                    ["share"] = p.Share,
                    ["turn"] = p.Turn,
                    ["cover"] = p.Cover,
                    ["align"] = p.Align,
                    ["text"] = p.Text,
                    ["color"] = p.Kind == PieceKind.Word ? look.Color(p.WordColor == "" ? look.Role(p.Role).Color : p.WordColor).Hex : "",
                    ["wrap"] = p.Lines,
                    ["window"] = p.Window is { } w ? new JArray(w.X, w.Y, w.Width, w.Height) : null,
                    ["slice"] = new JArray(look.SliceDown(p.Picture), look.Slice(p.Picture)),
                    ["role"] = p.Kind == PieceKind.Word ? Role(look, look.Role(p)) : null,
                })),
                ["layout"] = JObject.Parse(CaptureFile.Write(pieces, look, glass, _ => new Box[0], null, null)),
            }.ToString(Formatting.None));
            CollectionAssert.IsEmpty(TouchesTests.TooSmall(pieces, glass), screen + " " + glassName + ": smaller than a finger");
            // Words without an outline can be read, on every page. What still waits beside the glass is not seen.
            var bare = pieces.Where(p => p.Bare && p.Box.X < glass.Width && p.Box.Right > 0).Select(p => p.Id).ToHashSet();
            CollectionAssert.IsEmpty(ReadableWords.Of(pieces, look, withOver: false).Where(w => w.Contrast < 4.5f && bare.Contains(w.Id)).Select(w => w.Id + " " + w.Contrast), screen + " " + glassName + " has words that cannot be read");
        }

        private static JObject Role(Look look, Role r) => new JObject
        {
            ["file"] = r.FontFile,
            ["size"] = r.Size,
            ["outline"] = r.Outline == "" ? "" : look.Color(r.Outline).Hex,
            ["width"] = r.OutlineWidth,
            ["shadow"] = r.ShadowDown,
        };
    }
}
