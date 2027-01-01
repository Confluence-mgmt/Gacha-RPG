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
                    if (picture.EndsWith("_" + HeroArt.Nobody, StringComparison.Ordinal)) continue; // nobody's face is no other hero's
                    if (unit != "u06") CollectionAssert.Contains(TheTen, unit);
                    StringAssert.EndsWith("_" + unit, picture);
                    Assert.IsTrue(!worn.TryGetValue(picture, out var other), picture + " is worn by " + other + " too");
                    worn[picture] = unit;
                }
            Assert.AreEqual(4 * TheTen.Length + 2, worn.Count, "four for each, and the shadow of Tamsin, whole and her face");
        }

        /// <summary>A hero whom this app does not know yet, a new one before his painting, and no name at all.</summary>
        [Test]
        public void WithoutAPaintingItIsNobody()
        {
            foreach (var unit in new[] { "u09", "u99", "e01", "" })
            {
                CollectionAssert.AreEqual(new[] { "figure_nobody", "face_nobody", "bust_nobody", "head_nobody" }, Of(unit), unit);
            }
        }

        [Test]
        public void EachPictureIsThereWithItsRecord()
        {
            var files = Directory.GetFiles(Pictures, "*.png").Select(Path.GetFileNameWithoutExtension).ToArray();
            CollectionAssert.AreEquivalent(TheTen.Append(HeroArt.Nobody).SelectMany(Of), files);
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

        /// <summary>The picture of one hero laid there under the name of another one is seen by its fingerprint. Of a file that Git LFS did not bring, its pointer says the same one.</summary>
        [Test]
        public void EachFileIsWhatItsNameSays()
        {
            var made = (JObject)JObject.Parse(File.ReadAllText(Path.Combine(Folder, "asset.json")))["made"]!;
            foreach (var file in Directory.GetFiles(Pictures, "*.png"))
            {
                var bytes = File.ReadAllBytes(file);
                var pointer = KitFiles.IsPicture(bytes) ? null : System.Text.RegularExpressions.Regex.Match(System.Text.Encoding.ASCII.GetString(bytes), "oid sha256:([0-9a-f]{64})").Groups[1].Value;
                using var sha = System.Security.Cryptography.SHA256.Create();
                Assert.AreEqual((string?)made[Path.GetFileNameWithoutExtension(file)], pointer ?? BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(), file + ": run Paint~/frame.py after a change");
            }
            Assert.AreEqual(made.Count, made.Properties().Select(p => (string)p.Value!).Distinct().Count(), "two names for one picture");
        }

        /// <summary>The light round a hero is gone before the edge of his picture: one that ends there is cut in a straight line (R120, the long play of 1 January 2027). What is painted may come nearer.</summary>
        [Test]
        public void NoLightEndsInALine()
        {
            foreach (var unit in TheTen.Append(HeroArt.Nobody))
            {
                var file = File.ReadAllBytes(Path.Combine(Pictures, Things.Figure(unit) + ".png"));
                if (!KitFiles.IsPicture(file)) Assert.Ignore("the pictures are not here, only their pointers (Git LFS)");
                var (wide, step, rows) = ReadableWords.Rows(file);
                int At(int x, int y) => rows[y][x * step + 3];
                const int Deep = 24, Beside = 30;
                // along: a place on the edge. into: how far from it. What is painted there has its own rim of light, and that may be near.
                void Side(string side, int length, Func<int, int, int> at)
                {
                    var painted = Enumerable.Range(0, length).Select(along => Enumerable.Range(0, Deep + Beside).Any(into => at(along, into) >= 200)).ToArray();
                    var cut = Enumerable.Range(0, length).Count(along => at(along, Deep) is > 3 and < 60 && !painted.Skip(along - Beside).Take((2 * Beside) + 1).Any(p => p));
                    Assert.That(cut / (float)length, Is.LessThan(.05f), unit + " " + side);
                }
                Side("top", wide, (along, into) => At(along, into));
                Side("foot", wide, (along, into) => At(along, rows.Length - 1 - into));
                Side("left", rows.Length, (along, into) => At(into, along));
                Side("right", rows.Length, (along, into) => At(wide - 1 - into, along));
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
            // As they come to a phone: that Unity does so is seen only there, that nobody switches it off is seen here.
            var rule = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(KitFiles.Assets, "Game/UiKit/Editor/LookPictures.cs")), @"//[^\n]*|\s+", " ");
            StringAssert.Contains("if (!assetPath.Contains(\"/Art/Heroes/\")) return; foreach (var phone in new[] { \"iPhone\", \"Android\" }) { var settings = importer.GetPlatformTextureSettings(phone); settings.overridden = true; "
                + "settings.maxTextureSize = 2048; settings.format = TextureImporterFormat.ASTC_6x6; settings.compressionQuality = 100; importer.SetPlatformTextureSettings(settings); }", System.Text.RegularExpressions.Regex.Replace(rule, " +", " "));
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
