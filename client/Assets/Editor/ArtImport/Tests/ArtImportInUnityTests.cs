using System;
using System.IO;
using System.Linq;
using Game.FramePlayer;
using Game.FramePlayer.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.ArtImport.Tests
{
    /// <summary>
    /// Needs Unity: edit mode. A unit folder that nobody announced is imported, found, and taken into a build. The plain C# of it:
    /// Game/FramePlayer/Tests/Logic/ArtImportTests.cs.
    /// </summary>
    public sealed class ArtImportInUnityTests
    {
        private const string Name = "zz_test_boss", Folder = UnitFolder.Root + "/" + Name;

        private string _made = "";

        [SetUp]
        public void ANewUnitFolder()
        {
            if (Directory.Exists(Folder)) AssetDatabase.DeleteAsset(Folder); // Left from a run that was cut off.
            // The highest folder that is not there yet: all of it goes away again.
            _made = new[] { "Assets/Art", UnitFolder.Root, Folder }.First(f => !Directory.Exists(f));
            DrawnUnits.CopyTo(DrawnUnits.Boss, Folder);
            foreach (var part in Directory.GetDirectories(Folder).Select(p => p.Replace('\\', '/')))
                File.WriteAllBytes(part + "/atlas_0.png", Png(DrawnSource.Atlas(part, "atlas_0.png")));
            File.WriteAllBytes(Folder + "/contact_sheet.png", Png(new Texture2D(8, 8)));
            AssetDatabase.Refresh();
            UnitLibrary.Use(null);
        }

        [TearDown]
        public void GoneAgain()
        {
            UnitLibrary.Use(null);
            UnitsIntoTheBuild.Remove();
            AssetDatabase.DeleteAsset(_made);
        }

        [Test]
        public void NoCodeChange()
        {
            CollectionAssert.Contains(UnitLibrary.Names, Name);
            var pictures = UnitLibrary.Load(Name)!;
            foreach (var part in pictures.Figure.Parts)
            {
                var texture = pictures.SpriteOf(part, "idle", 1)!.texture;
                Assert.AreEqual($"{Folder}/{part.Set.Name}/atlas_0.png", AssetDatabase.GetAssetPath(texture));
                Assert.AreEqual((2040, 1620), (texture.width, texture.height), "neither made smaller nor to a power of two");
            }
            var atlas = pictures.SpriteOf(pictures.Figure.Parts[0], "idle", 1)!.texture;
            UnitLibrary.Clear();
            Assert.IsTrue(atlas != null, "an asset of the project belongs to the editor");
        }

        [Test]
        public void EveryAtlasIsAstc6x6OnPhones()
        {
            foreach (var part in new[] { "boss_drawn_body", "boss_drawn_arm" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath($"{Folder}/{part}/atlas_0.png");
                foreach (var phone in UnitTextures.Phones)
                {
                    var settings = importer.GetPlatformTextureSettings(phone);
                    Assert.AreEqual((true, TextureImporterFormat.ASTC_6x6, 2048), (settings.overridden, settings.format, settings.maxTextureSize), phone);
                }
                Assert.IsFalse(importer.mipmapEnabled, "a third more memory for nothing");
                Assert.IsFalse(importer.isReadable, "twice the memory for nothing");
            }
            var other = (TextureImporter)AssetImporter.GetAtPath(Folder + "/contact_sheet.png");
            Assert.IsFalse(other.GetPlatformTextureSettings("Android").overridden, "not one of ours");
        }

        /// <summary>Kaeda's own file: true pixels bear no loss.</summary>
        [Test]
        public void TheDrawingsOfAHeroStayAsTheyAre()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(UnitFolder.Root + "/u01/Resources/Motion/u01/motion_drawings_0.png");
            foreach (var phone in UnitTextures.Phones) Assert.AreEqual((true, TextureImporterFormat.RGBA32, 2048), (importer.GetPlatformTextureSettings(phone).overridden, importer.GetPlatformTextureSettings(phone).format, importer.GetPlatformTextureSettings(phone).maxTextureSize), phone);
            Assert.AreEqual(TextureImporterShape.Texture2D, importer.textureShape);
            Assert.AreEqual((FilterMode.Point, false, false, TextureImporterNPOTScale.None), (importer.filterMode, importer.mipmapEnabled, importer.isReadable, importer.npotScale));
        }

        [Test]
        public void ABuildTakesEveryUnitAlong()
        {
            UnitsIntoTheBuild.Write();
            UnitLibrary.Use(new UnitLibrary.FromTheBuild());
            CollectionAssert.Contains(UnitLibrary.Names, Name);
            Assert.AreEqual(UnitFolder.All(UnitFolder.Root).Select(u => u.Name).ToArray(), UnitLibrary.Names.ToArray());
            var pictures = UnitLibrary.Load(Name)!;
            Assert.AreEqual(2, pictures.Figure.Parts.Count);
            Assert.AreEqual($"{Folder}/boss_drawn_arm/atlas_0.png", AssetDatabase.GetAssetPath(pictures.SpriteOf(pictures.Figure.Parts[0], "basic_1", 3)!.texture));
            Assert.IsNull(UnitLibrary.Load("nobody"));
            var atlas = pictures.SpriteOf(pictures.Figure.Parts[0], "idle", 1)!.texture;
            UnitLibrary.Use(null);
            Assert.IsTrue(atlas != null, "an asset of the project belongs to the editor");
            UnitsIntoTheBuild.Remove();
            Assert.IsFalse(Directory.Exists(UnitsIntoTheBuild.Made));
        }

        [Test]
        public void AWrongUnitStopsTheBuild()
        {
            var folder = UnitFolder.All(UnitFolder.Root).Single(u => u.Name == Name);
            Assert.IsNull(UnitTextures.Complaint(folder));

            // The atlas of another pack.
            var atlas = Folder + "/boss_drawn_arm/atlas_0.png";
            File.WriteAllBytes(atlas, Png(new Texture2D(12, 24)));
            AssetDatabase.ImportAsset(atlas);
            StringAssert.Contains("atlas_0.png is 12 x 24, animation.json says 2040 x 1620", Assert.Throws<FormatException>(UnitsIntoTheBuild.Write)!.Message);
            Assert.IsFalse(Directory.Exists(UnitsIntoTheBuild.Made), "nothing half made stays");

            AssetDatabase.DeleteAsset(atlas);
            StringAssert.Contains("boss_drawn_arm/atlas_0.png is missing", Assert.Throws<FormatException>(UnitsIntoTheBuild.Write)!.Message);
            File.Delete(Folder + "/boss_drawn_arm/animation.json");
            StringAssert.Contains("boss_drawn_arm/animation.json is missing", UnitTextures.Complaint(folder));
        }

        private static byte[] Png(Texture2D made)
        {
            var bytes = made.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(made);
            return bytes;
        }
    }
}
