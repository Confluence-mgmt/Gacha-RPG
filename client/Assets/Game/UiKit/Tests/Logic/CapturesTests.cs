using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>What Captures and TestGlass do without Unity.</summary>
    public sealed class CapturesTests
    {
        private static readonly byte[] Picture = { 1 }, Bare = { 2 };
        private string _root = "";

        [SetUp]
        public void NewFolder() => _root = Path.Combine(Path.GetTempPath(), "captures-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void NoFolder()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        [Test]
        public void AScreenHasAllThatToolsUiReads()
        {
            foreach (var glass in new[] { "tall", "small", "tablet" }) Write("home", glass, "normal", Layout("Back"));
            Write("home", "tall", "error", Layout("Back"));
            Assert.AreEqual("captures.json small-normal tablet-normal tall-error tall-normal tokens.json", Names("home"));
            Assert.AreEqual("bare.png layout.json picture.png words.txt", Names("home/tall-normal"));
            var file = JObject.Parse(File.ReadAllText(_root + "/home/captures.json"));
            Assert.AreEqual("tokens.json", (string)file["tokens"]!);
            Assert.AreEqual("*-loading *-empty *-locked", string.Join(" ", file["exceptions"]!.Select(e => (string)e["id"]!)), "the error is there now");
            var own = JObject.Parse(CaptureFolder.Describe("home", new[] { "tall-normal" }, "[{\"check\":\"tap\",\"id\":\"A\",\"least\":100,\"reason\":\"three words here\"}]"));
            Assert.AreEqual("A", (string)own["exceptions"]![0]!["id"]!);
        }

        /// <summary>The layout is written down before its pictures are packed, and still names the very files that lie beside it.</summary>
        [Test]
        public void TheLayoutNamesItsPictures()
        {
            Write("home", "tall", "normal", Layout("Back"));
            var sums = JObject.Parse(File.ReadAllText(_root + "/home/tall-normal/layout.json"))["sha256"]!;
            Assert.AreEqual("4bf5122f344554c53bde2ebb8cd2b7e3d1600ad631c385a5d7cce23c7785459a", (string)sums["picture.png"]!);
            Assert.AreEqual("dbc1b4c900ffe48d575b5da5c638040125f65db0fe3e24494b76ea986457d986", (string)sums["bare.png"]!);
        }

        /// <summary>One after the other, and nothing gets lost: neither a piece of work nor its fault.</summary>
        [Test]
        public void WhatIsWrittenBesideStaysInOrderAndIsDoneAtTheEnd()
        {
            var said = "";
            var files = new Beside();
            files.End();
            for (var i = 0; i < 5; i++)
            {
                var now = i;
                files.Add(() =>
                {
                    System.Threading.Thread.Sleep(now == 0 ? 100 : 5);
                    said += now;
                });
            }
            files.End();
            Assert.AreEqual("01234", said);
        }

        [Test]
        public void AFaultBesideBreaksTheTest()
        {
            var files = new Beside();
            files.Add(() => throw new IOException("the disk is full"));
            Assert.AreEqual("the disk is full", Assert.Throws<IOException>(() => files.End())!.Message);
            files.End(); // it was said
            files.Add(() => throw new IOException("the disk is full"));
            Assert.Throws<IOException>(() => files.Add(() => { }));
            using var never = new System.Threading.ManualResetEventSlim();
            var slow = new Beside(TimeSpan.FromMilliseconds(50));
            slow.Add(() => never.Wait());
            Assert.Throws<TimeoutException>(() => slow.End());
            never.Set();
        }

        [Test]
        public void ASceneWithoutTheKitIsOnlyLookedAt()
        {
            CaptureFolder.Write(_root, "battle-fight", "tall", "normal", "Wave 1\n", Array.Empty<(string, string)>(), Picture, null, "none", "[]");
            Assert.AreEqual("tall-normal", Names("battle-fight"));
            Assert.AreEqual("picture.png words.txt", Names("battle-fight/tall-normal"));
        }

        [Test]
        public void ANameIsAFolder()
        {
            foreach (var name in new[] { "", "Home", "../home", "a b", "home-", "a/b" }) Assert.Throws<ArgumentException>(() => Write(name, "tall", "normal", Layout("A")), name);
            Assert.Throws<ArgumentException>(() => Write("home", "tall", "broken", Layout("A")));
            Assert.IsFalse(Directory.Exists(_root));
            foreach (var page in KitFiles.GalleryPages().Concat(KitFiles.Screens.Select(KitFiles.Layout))) Write(page.Name, "tall", "normal", Layout("A"));
        }

        /// <summary>tools/ui knows an element by its id, and its parent by the start of it.</summary>
        [Test]
        public void ScreensOverEachOtherBecomeOneList()
        {
            var ids = JObject.Parse(CaptureFolder.Join(new[] { ("home", Layout("Top", "Back")), ("news", Layout("List")), ("leave", Layout("Back", "Back/Label")), ("leave", Layout("Back")) }))
                ["elements"]!.Select(e => (string)e["id"]!);
            Assert.AreEqual("Top|Back|List|leave: Back|leave: Back/Label|leave 2: Back", string.Join("|", ids));
        }

        [Test]
        public void TheMenusLieOverTheFight()
        {
            byte[] Over(string below, string above)
            {
                var picture = below.Split(' ').Select(byte.Parse).ToArray();
                CapturePixels.Over(picture, above.Split(' ').Select(byte.Parse).ToArray());
                return picture;
            }
            Assert.AreEqual(new byte[] { 10, 20, 30 }, Over("10 20 30 255", "0 0 0 0").Take(3), "nothing there");
            Assert.AreEqual(new byte[] { 9, 8, 7 }, Over("10 20 30 255", "9 8 7 255").Take(3), "it covers");
            // Half black over white: half the light, and that is 188 on the screen, not 128.
            Assert.AreEqual(188, Over("255 255 255 255", "0 0 0 127")[0], 1);
            // White at half strength over black leaves the same on a clear ground.
            Assert.AreEqual(188, Over("0 0 0 255", "188 188 188 128")[0], 1);
            Assert.AreEqual(255, Over("255 255 255 255", "188 188 188 128")[0], 1);
            Assert.AreEqual(new byte[] { 1, 2, 3, 5, 6, 7 }, CapturePixels.WithoutAlpha(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
            Assert.Throws<ArgumentException>(() => CapturePixels.Over(new byte[4], new byte[8]));
        }

        [Test]
        public void TheEndIsDoneAlsoAfterAFault()
        {
            var said = "";
            IEnumerator Inner(bool breaks)
            {
                said += "in ";
                yield return "frame";
                if (breaks) throw new InvalidOperationException("broke");
                said += "out ";
            }
            IEnumerator Outer(bool breaks)
            {
                yield return Inner(breaks);
                yield return null;
                said += "after ";
            }
            var good = Steps.WithEnd(Outer(false), () => said += "end");
            var frames = 0;
            while (good.MoveNext()) frames++;
            Assert.AreEqual((2, "in out after end"), (frames, said));
            said = "";
            var bad = Steps.WithEnd(Outer(true), () => said += "end");
            Assert.IsTrue(bad.MoveNext());
            Assert.Throws<InvalidOperationException>(() => bad.MoveNext());
            Assert.AreEqual("in end", said);
        }

        private void Write(string screen, string glass, string state, string layout) =>
            CaptureFolder.Write(_root, screen, glass, state, "Home\n", new[] { (screen, layout) }, Picture, Bare, Path.Combine(KitFiles.LookFile(Look.Plain), "look.json"), "[]");

        private string Names(string folder) => string.Join(" ", Directory.GetFileSystemEntries(Path.Combine(_root, folder)).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));

        private static string Layout(params string[] ids) => new JObject { ["version"] = 1, ["elements"] = new JArray(ids.Select(i => new JObject { ["id"] = i })) }.ToString();
    }
}
