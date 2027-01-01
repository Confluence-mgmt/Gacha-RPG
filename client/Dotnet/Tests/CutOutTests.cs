using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-265, ruling R120: no leftover ground in a cut-out, no light that ends in an edge, in steps or as a line round a body, no glowing seams behind who fights. tools/art/post/cutouts.py measures it in the
    /// pixels and writes what it found into cutouts.json. This test needs neither Python nor Git LFS: EVERY picture in scope has to stand there with the fingerprint that it has now, so none comes in unmeasured.
    /// </summary>
    public sealed class CutOutTests
    {
        private const string Run = ": look at it on green, enlarged, then tools/art/post/run.sh --cutouts --write (its first lines say how)";
        private static readonly string Assets = Path.Combine(ClientFolder.Path, "Assets");
        private static readonly string Repo = Path.GetFullPath(Path.Combine(ClientFolder.Path, ".."));
        private static readonly Lazy<JObject> Book = new(() => JObject.Parse(File.ReadAllText(Path.Combine(Repo, "tools/art/post/cutouts.json"))));

        private static bool Fits(string name, string pattern) => Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$");

        private static Dictionary<string, string> InScope()
        {
            var not = Book.Value["not_here"]!.Select(o => (string)o["pictures"]!).ToArray();
            return Directory.GetFiles(Assets, "*.png", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(Assets, f).Replace('\\', '/'), f => f)
                .Where(p => ("/" + p.Key).Contains("/Resources/") && !p.Key.Contains('~') && !p.Key.Contains("/Tests/") && !not.Any(n => Fits(p.Key, n))).ToDictionary(p => p.Key, p => p.Value);
        }

        private static string Print(string file)
        {
            var bytes = File.ReadAllBytes(file);
            var pointer = bytes.Length < 400 ? Regex.Match(Encoding.ASCII.GetString(bytes), "oid sha256:([0-9a-f]{64})") : Match.Empty;
            return pointer.Success ? pointer.Groups[1].Value : Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        }

        [Test]
        public void EveryPictureWasMeasuredAsItIsNow()
        {
            var written = ((JObject)Book.Value["pictures"]!).Properties().ToDictionary(p => p.Name, p => (string)p.Value["sha256"]!);
            var files = InScope();
            Assert.Greater(files.Count, 100);
            foreach (var hero in new[] { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" })
                foreach (var kind in new[] { "figure_", "face_", "bust_", "head_" }) CollectionAssert.Contains(files.Keys, "Art/Heroes/Resources/Looks/Plain/Pictures/" + kind + hero + ".png");
            CollectionAssert.IsEmpty(files.Where(f => !written.TryGetValue(f.Key, out var print) || print != Print(f.Value)).Select(f => f.Key + Run));
            CollectionAssert.IsEmpty(written.Keys.Where(k => !files.ContainsKey(k)).Select(k => k + " is gone" + Run));
        }

        /// <summary>A number put into the book by hand does not help either: each is held against the limits here as well.</summary>
        [Test]
        public void NothingIsOverALimit()
        {
            var limits = ((JObject)Book.Value["limits"]!).Properties().ToDictionary(p => p.Name, p => (double)p.Value);
            CollectionAssert.AreEquivalent(new[] { "edge", "rings", "halo", "rim", "line", "seams" }, limits.Keys);
            var excepted = Book.Value["excepted"]!.Select(e => (Picture: (string)e["picture"]!, Fault: (string)e["fault"]!, Why: (string)e["why"]!)).ToArray();
            var pictures = ((JObject)Book.Value["pictures"]!).Properties().ToArray();
            CollectionAssert.IsEmpty(pictures.SelectMany(p => limits.Where(l => (double?)p.Value[l.Key] > ((double?)Book.Value["most"]![Path.GetFileNameWithoutExtension(p.Name)]?[l.Key] ?? l.Value) && !excepted.Any(e => e.Fault == l.Key && Fits(p.Name, e.Picture))).Select(l => p.Name + ": " + l.Key + " " + p.Value[l.Key])));
            // No figure of a hero and no ground of a fight is ever excepted from what this ticket is about, and no exception is left over.
            foreach (var e in excepted)
            {
                Assert.IsNotEmpty(e.Why);
                Assert.IsFalse(Fits("Art/Heroes/Resources/Looks/Plain/Pictures/figure_u01.png", e.Picture) || e.Fault == "seams" || Fits("Art/Banners/Resources/Looks/Plain/Pictures/town_forge.png", e.Picture), e.Picture);
                Assert.IsTrue(pictures.Any(p => Fits(p.Name, e.Picture) && (double?)p.Value[e.Fault] > limits[e.Fault]), e.Picture + " " + e.Fault + " is not needed any more, take it out");
            }
            // The burning sword keeps its light and its warmth, as they were before the gray ground between its flames went.
            foreach (var fire in ((JObject)Book.Value["fire"]!).Properties())
                foreach (var least in ((JObject)fire.Value["least"]!).Properties())
                    Assert.GreaterOrEqual((double)pictures.Single(p => Path.GetFileNameWithoutExtension(p.Name) == fire.Name).Value[least.Name]!, (double)least.Value, fire.Name + " " + least.Name);
            // What may stay although it has the color of the old ground says why, group by group.
            foreach (var p in pictures.Where(p => p.Value["pale"] != null)) Assert.IsTrue(p.Value["pale"] is JObject groups && groups.Properties().All(g => g.Name.Length > 5 && g.Value.Any()), p.Name);
            Assert.AreEqual(2, pictures.Count(p => p.Value["seams"] != null), "both grounds");
        }

        /// <summary>The houses of the town: nobody and no sign pasted before them, all lit from one side, and each stands on its rock with a shadow.</summary>
        [Test]
        public void NothingIsPastedBeforeAHouse()
        {
            var script = File.ReadAllText(Path.Combine(Assets, "Art/Banners/Paint~/town.py"));
            var houses = script[script.IndexOf("def evening(", StringComparison.Ordinal)..script.IndexOf("def save(", StringComparison.Ordinal)];
            StringAssert.DoesNotMatch("SIGNS|keeper|figure_|Heroes|sign\\(|things", houses);
            StringAssert.DoesNotMatch("transpose|turned", houses, "a house turned round has its light on the other side");
            var made = Regex.Matches(houses, "save\\('(town_\\w+)', (isle\\()?").Select(m => (Name: m.Groups[1].Value, Isle: m.Groups[2].Success)).ToArray();
            CollectionAssert.AreEquivalent(new[] { "town_forge", "town_alchemist", "town_arena", "town_guild", "town_shrine" }, made.Select(m => m.Name));
            Assert.AreEqual(4, made.Count(m => m.Isle), "the shrine is one painting, with its own shadows");
            // And the five pictures are what this script made, as it is now. Whoever pastes something onto one, or changes the script without running it, is seen.
            var record = JObject.Parse(File.ReadAllText(Path.Combine(Assets, "Art/Banners/asset.json")))["town_made"]!;
            foreach (var by in ((JObject)record["by"]!).Properties()) Assert.AreEqual((string)by.Value!, Print(Path.Combine(Assets, "Art/Banners/Paint~", by.Name)), by.Name + " has changed: run town.py houses");
            var pictures = ((JObject)record["pictures"]!).Properties().ToDictionary(p => p.Name, p => (string)p.Value!);
            CollectionAssert.AreEquivalent(made.Select(m => m.Name), pictures.Keys);
            foreach (var (name, print) in pictures) Assert.AreEqual(print, Print(Path.Combine(Assets, "Art/Banners/Resources/Looks/Plain/Pictures", name + ".png")), name + " is not what town.py made");
            StringAssert.Contains("fall = [dark]", houses);
            StringAssert.Contains("onto(o, r, (w - r.width) / 2, foot - sinks, *fall)", houses);
        }
    }
}
