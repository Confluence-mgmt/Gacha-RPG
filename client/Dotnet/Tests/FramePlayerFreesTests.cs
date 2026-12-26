using System;
using System.Linq;
using Game.FramePlayer;
using Game.FramePlayer.Tests;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Client.Tests
{
    /// <summary>What UnitLibrary.Clear asks Unity for in a player, and in which order. Against StandIns.cs: the real Unity is not here.</summary>
    [NonParallelizable]
    public sealed class FramePlayerFreesTests
    {

        [SetUp]
        public void ABuildWithTheBoss()
        {
            UnityEngine.Resources.From = path => path != UnitLibrary.ArtFolder + "/" + DrawnUnits.Boss ? null
                : UnitArt.From(UnitFolder.All(DrawnUnits.Folder).Single(u => u.Name == DrawnUnits.Boss), (_, _) => new Texture2D(2040, 1620));
            UnitLibrary.Use(new UnitLibrary.FromTheBuild());
            SpriteRenderer.All.Clear();
            Object.EndFrame();
            Object.Notes.Clear();
        }

        [TearDown]
        public void NothingStays() => UnitLibrary.Use(null);

        [Test]
        public void FiguresAreEmptyThenSpritesGoThenAtlases()
        {
            var pictures = UnitLibrary.Load(DrawnUnits.Boss)!;
            var figure = FigureView.Create(pictures, new GameObject("Field").transform);
            figure.Player.Play("basic_1");
            figure.Advance(0);
            Assert.AreEqual(2, SpriteRenderer.All.Count(r => r.Held is not null), "both parts show something");

            UnitLibrary.Clear();
            var sprites = Object.Notes.TakeWhile(n => n == "Sprite destroyed").Count();
            Assert.Greater(sprites, 10);
            Assert.AreEqual(new[] { "Texture2D unloaded", "Texture2D unloaded", "UnitArt unloaded" }, Object.Notes.Skip(sprites).ToArray(), "all of it at once, nothing at the end of the frame");
            Assert.IsTrue(SpriteRenderer.All.All(r => r.Held is null));

            Object.Notes.Clear();
            UnitLibrary.Clear();
            figure.Advance(1 / 12.0);
            Object.EndFrame();
            Assert.IsEmpty(Object.Notes);
            Assert.AreEqual(2, figure.Player.Frame, "its clock goes on");
            Assert.IsTrue(SpriteRenderer.All.All(r => r.Held is null));
            Assert.AreNotSame(pictures, UnitLibrary.Load(DrawnUnits.Boss));
        }

        [Test]
        public void AFigureThatIsGoneIsForgotten()
        {
            var figure = FigureView.Create(UnitLibrary.Load(DrawnUnits.Boss)!, new GameObject("Field").transform);
            figure.Player.Play("idle");
            figure.Advance(0);
            Object.Destroy(figure.gameObject);
            Object.EndFrame();
            var held = SpriteRenderer.All.Select(r => r.Held).ToArray();
            UnitLibrary.Clear();
            Assert.AreEqual(held, SpriteRenderer.All.Select(r => r.Held).ToArray(), "nobody touches what Unity has destroyed");
        }

        /// <summary>One without a figure leaves nothing behind either.</summary>
        [Test]
        public void AUnitThatIsWrongIsFreed()
        {
            var good = UnityEngine.Resources.From;
            UnityEngine.Resources.From = path =>
            {
                var art = (UnitArt)good(path)!;
                art.Parts[0].Atlases[0] = new Texture2D(12, 24);
                return art;
            };
            Assert.Throws<FormatException>(() => UnitLibrary.Load(DrawnUnits.Boss));
            Assert.AreEqual(new[] { "Texture2D unloaded", "Texture2D unloaded", "UnitArt unloaded" }, Object.Notes.ToArray());
        }
    }
}
