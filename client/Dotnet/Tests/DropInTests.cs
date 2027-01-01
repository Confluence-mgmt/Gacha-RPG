using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Game.App;
using Game.Audio;
using Game.UiKit;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-233: tools/handover/drop.py takes what an artist delivers. The real tool on a small repo with pictures of the real names and sizes: the real files are not there on GitHub (Git LFS).</summary>
    public sealed class DropInTests
    {
        private const string Main = "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/main.png", Heroes = "client/Assets/Art/Heroes", Figure = Heroes + "/Resources/Looks/Plain/Pictures/figure_u01.png",
            Sounds = "client/Assets/Art/Sound", Card = "client/Assets/Game/BattleOverlay/Resources/Looks/Plain/Pictures/card_u01.png";

        private static readonly string Tool = Path.Combine(HandOverFacts.Repo, "tools", "handover", "drop.py");
        private string _root = "";

        private string Repo => _root + "/repo";
        private string Given => _root + "/given";

        [SetUp]
        public void NewRepo()
        {
            _root = Directory.CreateTempSubdirectory("client-drop-").FullName;
            Directory.CreateDirectory(Given);
            foreach (var file in new[] { Main + ".meta", Figure + ".meta", Heroes + "/asset.json.meta", "client/Assets/Art/UiKit/asset.json", "client/Assets/Art/UiKit/asset.json.meta" }) Put(file, File.ReadAllBytes(Path.Combine(HandOverFacts.Repo, file)));
            // Made up: the real one changes with the first painting that a person delivers.
            Put(Heroes + "/asset.json", System.Text.Encoding.UTF8.GetBytes("{\"about\":\"heroes\",\"heroes\":{\"u01\":{\"from\":\"somewhere\"}},\"changed_by_a_person\":\"nothing\",\"made\":{\"face_u01\":\"aa\",\"figure_u01\":\"bb\"}}"));
            Put(Main, Png.Clear(96, 96, 90));
            Put(Figure, Png.Clear(1050, 1694, 90));
            Put(Card, Png.Of(476, 322, box: (9, 9, 90, 90, 1, 2, 3)));
            foreach (var unit in new[] { "u02", "u03" }) Put($"client/Assets/Art/Units/{unit}/atlas_0.png", Png.Clear(1020, 924, 90));
            // The facts as the running code writes them, with stand-ins of half the full level.
            var facts = new JObject
            {
                ["pictures"] = new JObject(),
                ["sounds"] = new JArray(
                new JObject { ["kind"] = "cue", ["id"] = "Cue.Claim", ["file"] = CueFiles.Of(Cue.Claim), ["seconds"] = 1, ["standIn"] = "claim.wav" },
                new JObject { ["kind"] = "cue", ["id"] = "Cue.Defeat", ["file"] = CueFiles.Of(Cue.Defeat), ["seconds"] = 1, ["standIn"] = "claim.wav" },
                new JObject { ["kind"] = "blow", ["id"] = "Sound.Break", ["file"] = "", ["seconds"] = 2.2 },
                new JObject { ["kind"] = "music", ["id"] = "Track.Defeat", ["file"] = MusicMix.FileOf(Track.Defeat), ["loops"] = false },
                new JObject { ["kind"] = "music", ["id"] = "Track.GiantBoss", ["file"] = MusicMix.FileOf(Track.GiantBoss), ["loops"] = true },
                new JObject { ["kind"] = "music", ["id"] = "Track.GiantBoss upper", ["file"] = MusicMix.FileOf(Track.GiantBoss, true), ["loops"] = true })
            };
            Directory.CreateDirectory(_root + "/facts");
            File.WriteAllText(_root + "/facts/facts.json", facts.ToString());
            File.WriteAllBytes(_root + "/facts/claim.wav", HandOverFacts.Wav(Tone(1, .3f), 48000));
            foreach (var step in new[] { new[] { "init", "-q" }, new[] { "add", "-A" }, new[] { "-c", "user.name=t", "-c", "user.email=t@example.com", "commit", "-qm", "before" } })
                Assert.AreEqual(0, ClientFolder.Run("git", "", null, new[] { "-C", Repo }.Concat(step).ToArray()).Code);
        }

        [TearDown]
        public void NoRepo() => Directory.Delete(_root, true);

        [Test]
        public void AFileTakesThePlace()
        {
            var picture = Png.Clear(96, 96);
            Give("main.png", picture);
            Right("check");
            Assert.AreEqual("", Changed(), "to look changes nothing");
            Right("take");
            CollectionAssert.AreEqual(picture, File.ReadAllBytes(Path.Combine(Repo, Main)));
            CollectionAssert.AreEquivalent(new[] { "M client/Assets/Art/UiKit/asset.json", "M " + Main }, Changed().Split('\n').Select(l => l.Trim()), "the picture and its record: no code, and its .meta stays");

            // Where the game looks: KitArt asks for Looks/(look)/Pictures/(name) in any Resources folder.
            StringAssert.EndsWith("/Resources/Looks/" + Look.Plain + "/Pictures/main.png", Main);
        }

        /// <summary>HeroArtTests holds each painting against the fingerprint in its record. So the record changes with the picture, and says who made it (law 8).</summary>
        [Test]
        public void ANewPaintingOfAHeroHasItsRecord()
        {
            var picture = Png.Clear(1050, 1694);
            Give("Heroes/figure_u01.png", picture);
            var before = Record(Heroes);
            Right("take");
            var after = Record(Heroes);
            var print = Convert.ToHexString(SHA256.HashData(picture)).ToLowerInvariant();
            Assert.AreEqual(print, (string?)after["made"]!["figure_u01"]);
            var line = after["by_people"]!["Resources/Looks/Plain/Pictures/figure_u01.png"]!;
            Assert.AreEqual(("A. Painter", "agreement of 1 March 2027", print), ((string?)line["made_by"], (string?)line["licence"], (string?)line["sha256"]));
            StringAssert.Contains("by_people", (string?)after["changed_by_a_person"]);
            // Nothing else in it is lost or moved.
            after["made"]!["figure_u01"] = before["made"]!["figure_u01"];
            after["changed_by_a_person"] = before["changed_by_a_person"];
            after.Remove("by_people");
            Assert.AreEqual(before.ToString(), after.ToString());
        }

        /// <summary>A feature that has no record yet gets one, and a file without a maker and an agreement is never taken.</summary>
        [Test]
        public void NothingIsTakenWithoutAMaker()
        {
            Give("BattleOverlay/card_u01.png", Png.Of(476, 322, box: (9, 9, 90, 90, 200, 2, 3)));
            var (code, text) = ClientFolder.Run("python3", "", null, "-I", Tool, "take", Given, "--repo", Repo, "--facts", _root + "/facts", "--maker", "A. Painter");
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("say who made it and under which agreement", text);
            Assert.AreEqual("", Changed());
            Right("take");
            Assert.AreEqual("A. Painter", (string?)Record("client/Assets/Game/BattleOverlay")["by_people"]!["Resources/Looks/Plain/Pictures/card_u01.png"]!["made_by"]);
            FileAssert.Exists(Repo + "/client/Assets/Game/BattleOverlay/asset.json.meta");
        }

        /// <summary>A moment and a piece of music are both called defeat. The folder says which.</summary>
        [Test]
        public void ASoundTakesThePlace()
        {
            Give("defeat.wav", Sound(1, .3f));
            Wrong("defeat.wav: 2 things have this name. Give it back as Cues/defeat.wav or Music/defeat.wav");
            File.Delete(Given + "/defeat.wav");
            Give("Cues/defeat.wav", Sound(1, .3f));
            Give("Music/defeat.wav", Sound(8, .2f));
            Right("take");
            foreach (var name in new[] { CueFiles.Of(Cue.Defeat), MusicMix.FileOf(Track.Defeat) })
            {
                // SoundKeeper asks for Cues/(name) and Music/(name) in any Resources folder.
                CollectionAssert.AreEqual(File.ReadAllBytes($"{Given}/{name}.wav"), File.ReadAllBytes($"{Repo}/{Sounds}/Resources/{name}.wav"), name);
                StringAssert.Contains("A. Painter", (string?)Record(Sounds)["by_people"]!["Resources/" + name + ".wav"]!["made_by"]);
            }
            // Unity wants a .meta beside every new file and folder, each with a number of its own.
            var metas = new[] { ".meta", "/asset.json.meta", "/Resources.meta", "/Resources/Cues.meta", "/Resources/Cues/defeat.wav.meta", "/Resources/Music/defeat.wav.meta" }.Select(m => File.ReadAllText($"{Repo}/{Sounds}{m}")).ToArray();
            foreach (var meta in metas) StringAssert.IsMatch("^fileFormatVersion: 2\nguid: [0-9a-f]{32}\n", meta);
            CollectionAssert.AllItemsAreUnique(metas);
        }

        /// <summary>Only what lies in Art goes through Git LFS, and UnityJobTests.FetchesThePictures holds the cache of the build to that folder. Music plays from its file.</summary>
        [Test]
        public void ASoundIsKeptAsItShouldBe()
        {
            StringAssert.Contains("\nclient/Assets/Art/**/*.wav filter=lfs diff=lfs merge=lfs -text\n", File.ReadAllText(Path.Combine(HandOverFacts.Repo, ".gitattributes")).Replace("\r", ""));
            var rule = ClientFolder.Read("Assets/Game/Sound/Editor/SoundFiles.cs");
            StringAssert.Contains("if (assetPath.Contains(\"/Resources/Music/\"))\n            {\n                settings.loadType = AudioClipLoadType.Streaming;", rule.Replace("\r", ""));
            StringAssert.Contains("importer.defaultSampleSettings = settings;", rule);
            StringAssert.DoesNotContain("forceToMono = true", rule, "Unity makes such a sound as loud as it can be");
        }

        [Test]
        public void ASoundIsMeasured()
        {
            Give("Cues/claim.wav", HandOverFacts.Wav(Tone(1, .3f, 24000), 24000));
            Wrong("Cues/claim.wav has 24000 samples a second. It must have 48000");
            Give("Cues/claim.wav", Sound(3, .3f));
            Wrong("Cues/claim.wav is 3.00 s long. It may be at most 1.25 s");
            Give("Cues/claim.wav", HandOverFacts.Wav(new float[24000], 48000));
            Wrong("Cues/claim.wav is silent");
            Give("Cues/claim.wav", Sound(1, .03f));
            Wrong("Cues/claim.wav is 20 dB too soft");
            Give("Cues/claim.wav", Sound(1, .999f));
            Wrong("Cues/claim.wav is 10 dB too loud", "too loud at its peak and may crackle: -0.0 dBTP. It may reach -1");
            Give("Cues/claim.wav", Stereo(HandOverFacts.Wav(Tone(1, .3f).SelectMany(v => new[] { v, v }).ToArray(), 48000)));
            Wrong("Cues/claim.wav is stereo. A single sound has one channel");
            // No sample of this one is higher than -2.9 dB, and the wave between them goes over 0: a quarter of the rate, an eighth of a turn beside the top.
            Give("Cues/claim.wav", HandOverFacts.Wav(Enumerable.Range(0, 4800).Select(i => (float)Math.Sin(Math.PI / 2 * i + Math.PI / 4)).ToArray(), 48000));
            Wrong("too loud at its peak and may crackle: 0.");
            Assert.AreEqual("", Changed());
        }

        [Test]
        public void TheLayersOfTheGiantFit()
        {
            Give("Music/giant_boss.wav", Sound(4, .2f));
            StringAssert.Contains("its other layer is not here yet", Right("check"));
            Give("Music/giant_boss_upper.wav", HandOverFacts.Wav(Tone(4, .2f).Append(0).ToArray(), 48000));
            Wrong("Music/giant_boss.wav and Music/giant_boss_upper.wav are not equally long: 192000 and 192001 samples");
            Give("Music/giant_boss_upper.wav", Sound(4, .2f));
            StringAssert.DoesNotContain("other layer", Right("take"));
            // Only one of them is new: it has to fit the one that is in the game.
            File.Delete(Given + "/Music/giant_boss_upper.wav");
            Give("Music/giant_boss.wav", Sound(5, .2f));
            Wrong("giant_boss_upper.wav, which is in the game are not equally long");
        }

        /// <summary>One wrong file, and nothing at all is taken. Each is named, with what has to be done.</summary>
        [Test]
        public void WhatIsWrongIsSaidInPlainWords()
        {
            Give("UiKit/main.png", Png.Clear(192, 192));
            Give("mian.png", Png.Clear(96, 96));
            Give("u99/main.png", Png.Clear(96, 96));
            var broken = Png.Clear(1050, 1694);
            Give("figure_u01.png", broken.Take(broken.Length / 2).ToArray());
            Give("BattleOverlay/card_u01.png", Png.Of(476, 322, box: (9, 9, 90, 90, 200, 2, 3))); // right, and it waits all the same
            var text = Wrong("UiKit/main.png is 192 x 192 pixels. It must be 96 x 96. It is exactly 2 times as large: export it at 50%", "mian.png: no picture of the game has this name. Did you mean main.png?",
                "u99/main.png: its folder is none of ours. Give it back as UiKit/main.png", "figure_u01.png is broken or cut off", "Nothing was taken");
            StringAssert.Contains("right: BattleOverlay/card_u01.png", text);
            Assert.AreEqual("", Changed());
        }

        [Test]
        public void APictureIsLookedAt()
        {
            Give("main.png", Png.Clear(96, 96, box: false));
            Wrong("main.png is empty");
            Give("main.png", Png.Clear(96, 96, solid: 0)); // colors under it, and every pixel clear: the layers were off
            Wrong("main.png is empty");
            Give("main.png", Png.Of(96, 96));
            Wrong("main.png is empty"); // one plain color all over
            Give("main.png", Png.Of(96, 96, box: (9, 9, 40, 40, 200, 2, 3)));
            Wrong("main.png has no transparent pixel, and ours has");
            File.Delete(Given + "/main.png");
            // A ground that is full in ours may be full in theirs.
            Give("card_u01.png", Png.Of(476, 322, box: (9, 9, 90, 90, 200, 2, 3)));
            Right("check");
        }

        /// <summary>Plain where ours is plain, and one picture under two names where ours is one too, is right. Where ours are two, one of the names is wrong.</summary>
        [Test]
        public void OursDecideWhatIsPlainAndWhatIsTwice()
        {
            const string Folder = "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/";
            foreach (var name in new[] { "line", "ground" }) Put(Folder + name + ".png", Png.Of(8, 8));
            Put(Folder + "button.png", Png.Clear(96, 96, 91));
            Give("UiKit/line.png", Png.Of(8, 8, 40));
            Give("UiKit/ground.png", Png.Of(8, 8, 40));
            Right("check");
            Give("UiKit/main.png", Png.Clear(96, 96));
            Give("UiKit/button.png", Png.Clear(96, 96));
            Wrong("UiKit/main.png is the very same picture as UiKit/button.png, and ours are two different ones");
        }

        /// <summary>Whoever gives back exactly what he was given is never told that it is wrong. With the real pictures: all of them on a computer that has them, on GitHub those that are not in Git LFS.</summary>
        [Test]
        public void OurWholeSetGoesIn()
        {
            var given = 0;
            foreach (var file in Directory.GetFiles(Path.Combine(HandOverFacts.Repo, "client", "Assets"), "*.png", SearchOption.AllDirectories))
            {
                var path = Path.GetRelativePath(HandOverFacts.Repo, file).Replace('\\', '/');
                if (System.Text.RegularExpressions.Regex.IsMatch(path, "/(Tests|Editor|ArtLab)/|~/") || HandOverFacts.IsPointer(File.ReadAllBytes(file))) continue;
                Give(System.Text.RegularExpressions.Regex.Replace(path, "^client/Assets/(Art|Game)/|(Resources/)?Looks/[^/]+/Pictures/|Resources/", ""), File.ReadAllBytes(file));
                given++;
            }
            Assert.Greater(given, 100);
            var (code, text) = ClientFolder.Run("python3", "", null, "-I", Tool, "check", Given, "--repo", HandOverFacts.Repo, "--facts", _root + "/facts");
            Assert.AreEqual(0, code, string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("right", StringComparison.Ordinal))));
            Assert.AreEqual(given, text.Split('\n').Count(l => l.StartsWith("right: ", StringComparison.Ordinal) || l.Contains("this one is ours")), text);
        }

        /// <summary>What the game has no place for, and what is ours, is set aside: the rest goes in.</summary>
        [Test]
        public void WhatHasNoPlaceYetHoldsNothingBack()
        {
            Give("UiKit/main.png", Png.Clear(96, 96));
            Give("Fight/break.wav", Sound(1, .3f));
            Give("Voices/voice_u01_summon.wav", Sound(1, .3f));
            Give("new/app_icon.png", Png.Of(1024, 1024, box: (9, 9, 90, 90, 200, 2, 3)));
            Give("sources/main.psd", new byte[] { 1 });
            Give("Units/u02/atlas_0.png", Png.Clear(1020, 924));
            var text = Right("take");
            foreach (var said in new[]
            {
                "Fight/break.wav: the game cannot play a file here yet", "voice_u01_summon.wav: the game cannot play a voice yet", "new/app_icon.png: nothing in the game shows it yet", "sources/main.psd: left where it is",
                "Units/u02/atlas_0.png: this one is ours", "drop: 1 files took their places, 5 set aside",
            }) StringAssert.Contains(said, text);
            CollectionAssert.AreEquivalent(new[] { "M client/Assets/Art/UiKit/asset.json", "M " + Main }, Changed().Split('\n').Select(l => l.Trim()));
        }

        /// <summary>A link out of the folder is not followed.</summary>
        [Test]
        public void ALinkIsNotFollowed()
        {
            File.WriteAllBytes(_root + "/secret.png", Png.Clear(96, 96));
            File.CreateSymbolicLink(Given + "/main.png", _root + "/secret.png");
            Wrong("main.png is a link and no file");
            Assert.AreEqual("", Changed());
        }

        [Test]
        public void OursIsNotHere()
        {
            Put(Main, System.Text.Encoding.ASCII.GetBytes("version https://git-lfs.github.com/spec/v1\noid sha256:4d7a\nsize 12345\n"));
            Give("main.png", Png.Clear(96, 96));
            Wrong("main.png: our own picture is not on this computer, so its size is not known. Run git lfs pull");
        }

        [Test]
        public void AnEmptyFolderIsSaid() => Wrong("there is no picture and no sound in");

        private void Put(string file, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Repo, file))!);
            File.WriteAllBytes(Path.Combine(Repo, file), data);
        }

        private void Give(string file, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Given, file))!);
            File.WriteAllBytes(Path.Combine(Given, file), data);
        }

        private static float[] Tone(float seconds, float high, int rate = 48000) => Enumerable.Range(0, (int)(seconds * rate)).Select(i => high * (float)Math.Sin(2 * Math.PI * 997 * i / rate)).ToArray();

        private static byte[] Sound(float seconds, float high) => HandOverFacts.Wav(Tone(seconds, high), 48000);

        /// <summary>The same numbers, two for each moment.</summary>
        private static byte[] Stereo(byte[] wav)
        {
            (wav[22], wav[32]) = (2, 4);
            BitConverter.GetBytes(48000 * 4).CopyTo(wav, 28);
            return wav;
        }

        private JObject Record(string folder) => JObject.Parse(File.ReadAllText($"{Repo}/{folder}/asset.json"));

        private string Right(string what)
        {
            var (code, text) = Drop(what);
            Assert.AreEqual(0, code, text);
            return text;
        }

        private string Wrong(params string[] said)
        {
            var (code, text) = Drop("take");
            Assert.AreEqual(1, code, text);
            foreach (var words in said) StringAssert.Contains(words, text);
            return text;
        }

        private (int Code, string Text) Drop(string what) => ClientFolder.Run("python3", "", null, "-I", Tool, what, Given, "--repo", Repo, "--facts", _root + "/facts", "--maker", "A. Painter", "--licence", "agreement of 1 March 2027");

        private string Changed() => ClientFolder.Run("git", "", null, "-C", Repo, "status", "--porcelain", "-uall").Text.Trim();
    }
}
