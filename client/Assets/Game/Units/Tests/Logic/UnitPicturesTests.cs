using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Menu;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.Units.Tests
{
    /// <summary>The pictures of the heroes in the menus: art-src/units/portraits.py cuts them (T-212).</summary>
    public sealed class UnitPicturesTests
    {
        private static readonly string[] Ten = { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" };

        private static string Folder => Path.Combine(PaperMenu.Repo, "client/Assets/Game/Units/Resources/Looks/Plain/Pictures");
        private static string[] InTheConfig => ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(PaperMenu.Repo, "config"))).Tables.UnitTable.All.Select(u => u.Id).ToArray();

        /// <summary>Every hero that the game has, in every size, and no two of them the same picture.</summary>
        [Test]
        public void EveryHeroHasAFace()
        {
            var units = InTheConfig.Union(Ten).ToArray();
            CollectionAssert.AreEquivalent(units, Things.WithPictures, "a new hero needs his pictures, and a line in Things.WithPictures");
            foreach (var kind in new System.Func<string, string>[] { Things.Face, Things.Head, Things.Bust, Things.Figure })
            {
                var seen = new Dictionary<string, string>();
                foreach (var unit in units.Append("u99"))
                {
                    var name = kind(unit);
                    var file = Path.Combine(Folder, name + ".png");
                    Assert.IsTrue(File.Exists(file), name);
                    var bytes = System.Convert.ToBase64String(File.ReadAllBytes(file)); // the picture, or the note of Git LFS with its sum
                    Assert.IsFalse(seen.TryGetValue(bytes, out var other), $"{unit} and {other} have the same picture");
                    seen.Add(bytes, unit);
                }
            }
        }

        /// <summary>Whoever comes later than this app has a hood, and nobody's face.</summary>
        [Test]
        public void SomebodyNewBorrowsNoFace()
        {
            Assert.AreEqual(Things.Face("u99"), Things.Face("e01"));
            foreach (var unit in Things.WithPictures) Assert.AreNotEqual(Things.Face(unit), Things.Face("u99"));
        }

        /// <summary>A place of the menus stretches a picture into its shape: so all of a kind have one, a whole figure 5 to 6.</summary>
        [Test]
        public void AllOfAKindHaveOneShape()
        {
            foreach (var unit in Things.WithPictures.Append("u99"))
                foreach (var (name, size) in new[] { (Things.Face(unit), (512, 512)), (Things.Bust(unit), (512, 512)), (Things.Head(unit), (320, 320)), (Things.Figure(unit), (800, 960)) })
                {
                    var bytes = File.ReadAllBytes(Path.Combine(Folder, name + ".png"));
                    if (bytes[0] != 0x89) Assert.Ignore("the pictures are not fetched: git lfs pull");
                    Assert.AreEqual(size, ((bytes[18] << 8) | bytes[19], (bytes[22] << 8) | bytes[23]), name);
                }
        }
    }
}
