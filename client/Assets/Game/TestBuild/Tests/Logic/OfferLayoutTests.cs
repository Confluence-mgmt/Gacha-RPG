using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
using Game.Strings;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.TestBuild.Tests
{
    /// <summary>The offer lies over the start screen of a test build. The same file runs in dotnet and in Unity.</summary>
    public sealed class OfferLayoutTests
    {
        private static readonly StringTable Words = WordFiles.LoadAsync(WordFiles.In(Repo()), f => Task.FromResult(File.ReadAllText(Path.Combine(Repo(), f))), id => throw new AssertionException("no words: " + id)).Result;

        /// <summary>The box of the start screen with its two buttons stays free, on the shortest phone too, and nothing leaves the glass.</summary>
        [TestCase(1080, 1920, 0, 0)]
        [TestCase(1080, 2340, 140, 100)]
        [TestCase(1440, 1920, 0, 0)]
        public void NothingLiesOnAnotherThing(float width, float height, float above, float below)
        {
            var glass = new Glass(width, height, above, below);
            var offer = OfferLayout.For(Words, "v0.1.0 · 12 · 01234567");
            var mine = offer.Elements.Select(e => (e.Id, Box: new Placing(glass, offer).Rect(e))).ToArray();
            for (var i = 0; i < mine.Length; i++)
            {
                Assert.GreaterOrEqual(mine[i].Box.Y, i == 0 ? 0 : mine[i - 1].Box.Bottom, mine[i].Id);
                Assert.LessOrEqual(mine[i].Box.Bottom, glass.Safe.Bottom, mine[i].Id);
            }
            foreach (var step in new[] { StartStep.Offline, StartStep.Trouble, StartStep.SecretLater, StartStep.SecretLost })
            {
                var start = StartLayout.For("", StartPage.For(step, Words, null, hasStorePage: false, canGiveUp: true));
                var end = start.Elements.Where(e => e.At == "middle").Max(e => new Placing(glass, start).Rect(e).Bottom);
                Assert.LessOrEqual(end, mine[0].Box.Y, step + ": the box ends above the offer");
            }
            Assert.AreEqual("Play a fight", offer.Elements.Single(e => e.Id == OfferLayout.Fight).Text);
        }

        /// <summary>For UiKit/Preview~, a picture without Unity: the start screen with the offer over it.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            var start = StartLayout.For(Words.Text(TextIds.Title), StartPage.For(StartStep.Offline, Words, null, hasStorePage: false));
            var both = new ScreenLayout("test-build-start", start.Elements.Concat(OfferLayout.For(Words, "v0.1.0 · 12 · 01234567").Elements).ToArray());
            foreach (var (name, glass) in KitFiles.Glasses)
            {
                var pieces = Composer.Pieces(both, new Placing(glass, both), KitFiles.Plain()).ToArray();
                PreviewFile.Write(Path.Combine(KitFiles.Assets, "../Build"), both.Name, name, pieces, KitFiles.Plain(), glass);
                Assert.IsTrue(pieces.Any(p => p.Text == "Play a fight"));
            }
        }

        private static string Repo([CallerFilePath] string here = "")
        {
            var folder = new DirectoryInfo(Path.GetDirectoryName(here)!);
            while (!File.Exists(Path.Combine(folder.FullName, "strings/names.en.json"))) folder = folder.Parent ?? throw new InvalidOperationException("not in the repo");
            return folder.FullName;
        }
    }
}
