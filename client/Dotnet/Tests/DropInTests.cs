using System;
using System.IO;
using System.Linq;
using Game.App;
using Game.Audio;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-233: tools/handover/drop.py takes what an artist delivers. The real tool on a small repo with pictures of the real names and sizes: the real files are not there on GitHub (Git LFS).</summary>
    public sealed class DropInTests
    {
        private const string Main = "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/main.png", Sounds = "client/Assets/Game/Sound";
        private static readonly string Tool = Path.Combine(HandOverFacts.Repo, "tools", "handover", "drop.py");
        private string _root = "";

        private string Repo => _root + "/repo";
        private string Given => _root + "/given";

        [SetUp]
        public void NewRepo()
        {
            _root = Directory.CreateTempSubdirectory("client-drop-").FullName;
            Directory.CreateDirectory(Given);
            foreach (var file in new[] { Main + ".meta", Sounds + "/README.md" })
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Repo, file))!);
                File.Copy(Path.Combine(HandOverFacts.Repo, file), Path.Combine(Repo, file));
            }
            foreach (var (file, width, height) in new[] { (Main, 96, 96), ("client/Assets/Art/Units/u02/atlas_0.png", 1020, 1380), ("client/Assets/Art/Units/u03/atlas_0.png", 1020, 924) })
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Repo, file))!);
                File.WriteAllBytes(Path.Combine(Repo, file), Png.Of(width, height));
            }
            Directory.CreateDirectory(_root + "/facts");
            File.WriteAllText(_root + "/facts/facts.json", "{\"pictures\":{},\"sounds\":[{\"kind\":\"cue\",\"id\":\"Cue.Claim\",\"file\":\"Cues/claim\",\"seconds\":0.85}," +
                "{\"kind\":\"blow\",\"id\":\"Sound.Break\",\"file\":\"\",\"seconds\":2.2},{\"kind\":\"music\",\"id\":\"Track.Home\",\"file\":\"Music/home\",\"loops\":true}]}");
            foreach (var step in new[] { new[] { "init", "-q" }, new[] { "add", "-A" }, new[] { "-c", "user.name=t", "-c", "user.email=t@example.com", "commit", "-qm", "before" } })
                Assert.AreEqual(0, ClientFolder.Run("git", "", null, new[] { "-C", Repo }.Concat(step).ToArray()).Code);
        }

        [TearDown]
        public void NoRepo() => Directory.Delete(_root, true);

        [Test]
        public void AFileTakesThePlace()
        {
            var picture = Png.Of(96, 96, box: (10, 10, 60, 60, 200, 20, 20));
            File.WriteAllBytes(Given + "/main.png", picture);
            var (code, text) = Drop("check");
            Assert.AreEqual(0, code, text);
            Assert.AreEqual("", Changed(), "to look changes nothing");
            (code, text) = Drop("take");
            Assert.AreEqual(0, code, text);
            CollectionAssert.AreEqual(picture, File.ReadAllBytes(Path.Combine(Repo, Main)));
            Assert.AreEqual("M " + Main, Changed(), "only the picture is another one: no code, and its .meta stays");

            // Where the game looks: KitArt asks for Looks/(look)/Pictures/(name) in any Resources folder.
            StringAssert.EndsWith("/Resources/Looks/" + Look.Plain + "/Pictures/main.png", Main);
        }

        [Test]
        public void ASoundTakesThePlace()
        {
            File.WriteAllBytes(Given + "/claim.wav", HandOverFacts.Wav(CueSounds.Make(Cue.Claim), CueSounds.Rate));
            var (code, text) = Drop("take");
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("claim.wav has 24000 samples a second. It must have 48000", text);
            Assert.AreEqual("", Changed());

            File.WriteAllBytes(Given + "/claim.wav", HandOverFacts.Wav(CueSounds.Make(Cue.Claim).SelectMany(v => new[] { v, v }).ToArray(), 48000));
            (code, text) = Drop("take");
            Assert.AreEqual(0, code, text);
            FileAssert.Exists($"{Repo}/{Sounds}/Resources/{CueFiles.Of(Cue.Claim)}.wav");
            // Unity wants a .meta beside every new file and folder, each with a number of its own.
            var metas = new[] { ".meta", "/Cues.meta", "/Cues/claim.wav.meta" }.Select(m => File.ReadAllText($"{Repo}/{Sounds}/Resources{m}")).ToArray();
            foreach (var meta in metas) StringAssert.IsMatch("^fileFormatVersion: 2\nguid: [0-9a-f]{32}\n", meta);
            CollectionAssert.AllItemsAreUnique(metas);
        }

        /// <summary>One wrong file, and nothing at all is taken. Each is named, with what has to be done.</summary>
        [Test]
        public void WhatIsWrongIsSaidInPlainWords()
        {
            File.WriteAllBytes(Given + "/main.png", Png.Of(192, 192, box: (0, 0, 9, 9, 1, 2, 3)));
            File.WriteAllBytes(Given + "/mian.png", Png.Of(96, 96, box: (0, 0, 9, 9, 1, 2, 3)));
            File.WriteAllBytes(Given + "/atlas_0.png", Png.Of(96, 96, box: (0, 0, 9, 9, 1, 2, 3)));
            File.WriteAllText(Given + "/notes.psd", "layers");
            Directory.CreateDirectory(Given + "/u03"); // right, and it waits all the same
            File.WriteAllBytes(Given + "/u03/atlas_0.png", Png.Of(1020, 924));
            var broken = Png.Of(96, 96, box: (0, 0, 9, 9, 1, 2, 3));
            Directory.CreateDirectory(Given + "/second");
            File.WriteAllBytes(Given + "/second/main.png", broken.Take(broken.Length / 2).ToArray());
            File.WriteAllBytes(Given + "/claim.wav", HandOverFacts.Wav(new float[48000 * 3], 48000));
            File.WriteAllBytes(Given + "/break.wav", HandOverFacts.Wav(new float[4800], 48000));
            File.WriteAllBytes(Given + "/voice_u01_summon.wav", HandOverFacts.Wav(new float[4800], 48000));
            var (code, text) = Drop("take");
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("main.png is 192 x 192 pixels. It must be 96 x 96. It is exactly 2 times as large: export it at 50%", text);
            StringAssert.Contains("mian.png: no picture of the game has this name. Did you mean main.png?", text);
            StringAssert.Contains("atlas_0.png: 2 pictures have this name. Put it in a folder, such as u02/atlas_0.png", text);
            StringAssert.Contains("second/main.png is broken or cut off", text);
            StringAssert.Contains("claim.wav is 3.00 s long. It may be at most", text);
            StringAssert.Contains("claim.wav is silent", text);
            StringAssert.Contains("break.wav: the game cannot play a file here yet", text);
            StringAssert.Contains("voice_u01_summon.wav: the game cannot play a voice yet", text);
            StringAssert.Contains("notes.psd: left where it is", text);
            StringAssert.Contains("right: u03/atlas_0.png", text);
            StringAssert.Contains("Nothing was taken", text);
            Assert.AreEqual("", Changed());
        }

        /// <summary>A file that only looks like ours, a link out of the folder, or a name with a way in it takes no place outside of the pictures.</summary>
        [Test]
        public void ALinkIsNotFollowed()
        {
            File.WriteAllBytes(_root + "/secret.png", Png.Of(96, 96, box: (0, 0, 9, 9, 1, 2, 3)));
            File.CreateSymbolicLink(Given + "/main.png", _root + "/secret.png");
            var (code, text) = Drop("take");
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("main.png is a link and no file", text);
            Assert.AreEqual("", Changed());
        }

        [Test]
        public void OursIsNotHere()
        {
            File.WriteAllText(Path.Combine(Repo, Main), "version https://git-lfs.github.com/spec/v1\noid sha256:4d7a\nsize 12345\n");
            File.WriteAllBytes(Given + "/main.png", Png.Of(96, 96));
            var (code, text) = Drop("take");
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("main.png: our own picture is not on this computer, so its size is not known. Run git lfs pull", text);
        }

        [Test]
        public void AnEmptyFolderIsSaid()
        {
            var (code, text) = Drop("take");
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("there is no picture and no sound in", text);
        }

        private (int Code, string Text) Drop(string what) => ClientFolder.Run("python3", "", null, "-I", Tool, what, Given, "--repo", Repo, "--facts", _root + "/facts");

        private string Changed() => ClientFolder.Run("git", "", null, "-C", Repo, "status", "--porcelain", "-uall").Text.Trim();
    }
}
