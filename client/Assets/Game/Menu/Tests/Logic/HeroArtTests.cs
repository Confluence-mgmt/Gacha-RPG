using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.UiKit.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>T-215: every hero wears his own painted picture. Whether each page asks for it: HeroPagesTests in client/Dotnet/Tests.</summary>
    public sealed class HeroArtTests
    {
        private static readonly string Folder = Path.Combine(KitFiles.Assets, "Art/Heroes");
        private static readonly string Pictures = Path.Combine(Folder, "Resources/Looks/Plain/Pictures");
        private static readonly string[] TheTen = { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" };

        private static string[] Of(string unit) => new[] { Things.Figure(unit), Things.Face(unit), Things.Bust(unit), Things.Head(unit) };

        [Test]
        public void EveryHeroIsItself()
        {
            CollectionAssert.AreEquivalent(TheTen, HeroArt.Painted);
            var worn = new Dictionary<string, string>();
            foreach (var unit in Enumerable.Range(0, 100).SelectMany(n => new[] { "u" + n.ToString("00"), "e" + n.ToString("00") }))
                foreach (var picture in Of(unit))
                {
                    if (picture == HeroArt.Nobody || picture == HeroArt.NobodyWhole) continue; // nobody's face is no other hero's
                    CollectionAssert.Contains(TheTen, unit);
                    StringAssert.EndsWith("_" + unit, picture);
                    Assert.IsTrue(!worn.TryGetValue(picture, out var other), picture + " is worn by " + other + " too");
                    worn[picture] = unit;
                }
            Assert.AreEqual(4 * TheTen.Length, worn.Count);
        }

        /// <summary>A hero whom this app does not know yet, a new one before his painting, and no name at all.</summary>
        [Test]
        public void WithoutAPaintingItIsNobody()
        {
            foreach (var unit in new[] { "u06", "u99", "e01", "" })
            {
                CollectionAssert.AreEqual(new[] { HeroArt.NobodyWhole, HeroArt.Nobody, HeroArt.Nobody, HeroArt.Nobody }, Of(unit), unit);
                Assert.IsTrue(File.Exists(Path.Combine(Pictures, HeroArt.NobodyWhole + ".png")));
                Assert.IsTrue(File.Exists(Path.Combine(KitFiles.LookFile(Game.UiKit.Look.Plain), "Pictures", HeroArt.Nobody + ".png")));
            }
        }

        [Test]
        public void EachPictureIsThereWithItsRecord()
        {
            var files = Directory.GetFiles(Pictures, "*.png").Select(Path.GetFileNameWithoutExtension).ToArray();
            CollectionAssert.AreEquivalent(TheTen.SelectMany(Of).Append(HeroArt.NobodyWhole), files);
            // Law 8: out of which paid picture each came, and that one has its own record with prompt, terms and cost.
            var heroes = (JObject)JObject.Parse(File.ReadAllText(Path.Combine(Folder, "asset.json")))["heroes"]!;
            CollectionAssert.AreEquivalent(TheTen, heroes.Properties().Select(p => p.Name));
            foreach (var hero in heroes.Properties())
            {
                var from = Path.Combine(KitFiles.Repo, (string)hero.Value["from"]!);
                Assert.IsTrue(File.Exists(from), hero.Name);
                Assert.AreEqual((string)JObject.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(from)!, "asset.json")))["file"]!["sha256"]!, (string)hero.Value["sha256"]!, hero.Name);
            }
        }

        /// <summary>Resources.Load takes any one of two pictures with the same name, and says nothing.</summary>
        [Test]
        public void NoNameIsThereTwice()
        {
            const string looks = "/Resources/Looks/Plain/Pictures/";
            var twice = Directory.GetFiles(KitFiles.Assets, "*.png", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')).Where(f => f.Contains(looks))
                .GroupBy(f => f.Substring(f.IndexOf(looks, StringComparison.Ordinal) + looks.Length)).Where(g => g.Count() > 1).Select(g => string.Join(" and ", g)).ToArray();
            CollectionAssert.IsEmpty(twice);
        }

        /// <summary>One size for each kind, so that eyes stand at the same height, and all of them together stay under 25 MB on a phone.</summary>
        [Test]
        public void OneSizeForAKindAndSmallEnough()
        {
            StringAssert.Contains("\"/Art/Heroes/\"", File.ReadAllText(Path.Combine(KitFiles.Assets, "Game/UiKit/Editor/LookPictures.cs")), "packed for phones");
            long packed = 0;
            foreach (var file in Directory.GetFiles(Pictures, "*.png"))
            {
                var bytes = File.ReadAllBytes(file);
#if !UNITY_5_3_OR_NEWER
                // GitHub's check for every push fetches no pictures.
                if (!KitFiles.IsPicture(bytes) && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") return;
#endif
                Assert.IsTrue(KitFiles.IsPicture(bytes), file + ": git lfs pull");
                int wide = Number(bytes, 16), high = Number(bytes, 20);
                var name = Path.GetFileName(file);
                var size = name.StartsWith(HeroArt.Figure, StringComparison.Ordinal) ? (1050, 1694) : name.StartsWith(HeroArt.Face, StringComparison.Ordinal) ? (512, 512) : name.StartsWith(HeroArt.Bust, StringComparison.Ordinal) ? (448, 448) : (288, 288);
                Assert.AreEqual(size, (wide, high), name);
                packed += (wide + 5) / 6 * ((high + 5) / 6) * 16L; // ASTC 6x6: 16 bytes for each block
            }
            Assert.That(packed, Is.GreaterThan(5_000_000).And.LessThan(25_000_000));

            static int Number(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
        }
    }
}
