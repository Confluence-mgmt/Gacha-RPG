using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
using Game.MenuPages;
using Game.Net;
using Game.Strings;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using TextIds = Game.Boot.TextIds;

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
                foreach (var (id, box) in mine.Take(i)) Assert.IsTrue(mine[i].Box.Y >= box.Bottom || mine[i].Box.X >= box.Right, mine[i].Id + " and " + id);
                Assert.LessOrEqual(mine[i].Box.Bottom, glass.Safe.Bottom, mine[i].Id);
                Assert.LessOrEqual(mine[i].Box.Right, glass.Safe.Right, mine[i].Id);
            }
            foreach (var page in new[] { new ServerPage(Words, HouseServer.Usual).Layout(), OtherBuild.For(Words, App, Server) })
            {
                var placing = new Placing(glass, page);
                var parts = page.Elements.Skip(2).Select(e => (e.Id, Box: placing.Rect(e))).ToArray(); // without the shade and the box
                var over = placing.Rect(page.Elements[1]);
                for (var i = 0; i < parts.Length; i++)
                {
                    Assert.GreaterOrEqual(parts[i].Box.Y, i == 0 ? over.Y : parts[i - 1].Box.Bottom, parts[i].Id);
                    Assert.LessOrEqual(parts[i].Box.Bottom, over.Bottom, parts[i].Id);
                }
                Assert.GreaterOrEqual(over.Y, glass.Safe.Y);
                Assert.LessOrEqual(over.Bottom, glass.Safe.Bottom);
            }
            foreach (var step in new[] { StartStep.Connecting, StartStep.LoggingIn, StartStep.Offline, StartStep.Trouble, StartStep.SecretLater, StartStep.SecretLost })
            {
                var start = StartLayout.For("", StartPage.For(step, Words, null, hasStorePage: false, canGiveUp: true));
                var end = start.Elements.Where(e => e.At == "middle").Max(e => new Placing(glass, start).Rect(e).Bottom);
                Assert.LessOrEqual(end, mine[0].Box.Y, step + ": the start screen ends above the offer");
            }
            Assert.AreEqual("Play a fight", offer.Elements.Single(e => e.Id == OfferLayout.Fight).Text);
        }

        /// <summary>The first address is the one that BlueStacks has most of the time. Another one is typed as the window of the server shows it.</summary>
        [Test]
        public void AnotherServerIsChosen()
        {
            var keys = new PaperKeys();
            Typing.Start = (text, _, _, kind) => { Assert.AreEqual(TypingKind.Code, kind); keys.Text = text; return keys; };
            try
            {
                var page = new ServerPage(Words, HouseServer.Usual);
                string? Says(string id) => page.Layout().Elements.Single(e => e.Id == id).Text;
                Assert.AreEqual("10.0.2.2", Says(ServerPage.Typed));
                Assert.AreEqual("", Says("test-wrong"));

                page.Tap(ServerPage.Typed);
                (keys.Text, keys.Open) = ("play.example.com", true);
                Assert.IsTrue(page.Tick());
                Assert.AreEqual("play.example.com", Says(ServerPage.Typed));
                page.Tap(ServerPage.Go);
                Assert.IsFalse(page.IsOver);
                StringAssert.Contains("no address", Says("test-wrong"));

                page.Tap(ServerPage.Typed);
                (keys.Text, keys.Open) = (" 192.168.1.20:28212 ", true);
                Assert.IsTrue(page.Tick());
                Assert.AreEqual("", Says("test-wrong"), "that was about the words before");
                page.Tap(ServerPage.Go);
                Assert.AreEqual((true, "http://192.168.1.20:28212"), (page.IsOver, page.Chosen));

                page = new ServerPage(Words, "http://192.168.1.20:28212");
                page.Tap(ServerPage.Emulator);
                Assert.AreEqual((true, HouseServer.Usual), (page.IsOver, page.Chosen));
                page = new ServerPage(Words, "https://play.example.com");
                Assert.AreEqual("Tap to type a number", Says(ServerPage.Typed));
                page.Tap(ServerPage.Back);
                Assert.IsTrue(page.IsOver);
                Assert.IsNull(page.Chosen);
            }
            finally { Typing.Start = (_, _, _, _) => null; }
        }

        private sealed class PaperKeys : ITyping
        {
            public string Text { get; set; } = "";
            public bool Open { get; set; } = true;
            public void Close() => Open = false;
        }

        private const string App = "0123456789abcdef0123456789abcdef01234567", Server = "89abcdef0123456789abcdef0123456789abcdef";

        /// <summary>In words, and only when both have said who they are: a real server says nothing, and a build without git knows nothing.</summary>
        [Test]
        public void AnotherVersionIsSaid()
        {
            Assert.IsTrue(OtherBuild.Is(App + "\n", Server));
            foreach (var (app, server) in new[] { (App, App), (App, null), (App, ""), ("", Server), (App, "no commit") }) Assert.IsFalse(OtherBuild.Is(app, server), server);
            var page = OtherBuild.For(Words, App, Server);
            var says = page.Elements.Single(e => e.Id == "test-body").Text!;
            foreach (var word in new[] { "different versions", "same day", "01234567", "89abcdef" }) StringAssert.Contains(word, says);
            Assert.AreEqual("Go on anyway", page.Elements.Single(e => e.Id == OtherBuild.GoOn).Text);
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
            var waits = StartLayout.For(Words.Text(TextIds.Title), StartPage.For(StartStep.Connecting, Words, null, hasStorePage: false));
            both = new ScreenLayout("test-build-connecting", waits.Elements.Concat(OfferLayout.For(Words, "v0.1.0 · 12 · 01234567").Elements).ToArray());
            foreach (var (name, glass) in KitFiles.Glasses)
                PreviewFile.Write(Path.Combine(KitFiles.Assets, "../Build"), both.Name, name, Composer.Pieces(both, new Placing(glass, both), KitFiles.Plain()).ToArray(), KitFiles.Plain(), glass);
            foreach (var over in new[] { new ServerPage(Words, HouseServer.Usual).Layout(), OtherBuild.For(Words, App, Server) })
                foreach (var (name, glass) in KitFiles.Glasses)
                    PreviewFile.Write(Path.Combine(KitFiles.Assets, "../Build"), over.Name, name, Composer.Pieces(over, new Placing(glass, over), KitFiles.Plain()).ToArray(), KitFiles.Plain(), glass);
        }

        private static string Repo([CallerFilePath] string here = "")
        {
            var folder = new DirectoryInfo(Path.GetDirectoryName(here)!);
            while (!File.Exists(Path.Combine(folder.FullName, "strings/names.en.json"))) folder = folder.Parent ?? throw new InvalidOperationException("not in the repo");
            return folder.FullName;
        }
    }
}
