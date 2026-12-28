using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>The real client/ci/pictures.py on made-up captures, with the real tools/ui or a stand-in for it.</summary>
    public sealed class PicturesTests
    {
        private const string Fine = "for s in \"${@:2}\"; do echo \"$s: ok\"; done; echo 'ui: ok'";
        private string _root = "";

        private string Captures => _root + "/client/Build/captures/";

        [SetUp]
        public void NewRepo()
        {
            _root = Directory.CreateTempSubdirectory("client-pictures-").FullName;
            Directory.CreateDirectory(_root + "/client/ci");
            Directory.CreateDirectory(_root + "/tools/ui");
            foreach (var file in new[] { "pictures.py", "png.py", "redact.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", file), $"{_root}/client/ci/{file}");
            File.Copy(Path.Combine(ClientFolder.Path, "../.gitignore"), _root + "/.gitignore");
            File.WriteAllText(_root + "/client/ci/screens.txt", "");
            Assert.AreEqual(0, ClientFolder.Run("git", "", null, "init", "-q", _root).Code);
        }

        [TearDown]
        public void NoRepo() => Directory.Delete(_root, true);

        [Test]
        public void GoodPicturesAreGreen()
        {
            Screen("home", true);
            Screen("battle-fight", false);
            var (code, text) = Run(Fine);
            Assert.AreEqual(0, code, text);
            StringAssert.Contains("home: ok\n", text);
            StringAssert.DoesNotContain("battle-fight: ok", text);
            StringAssert.Contains("pictures: battle-fight was not measured, only looked at", text);
            StringAssert.EndsWith("pictures: ok, 2 screens, 6 pictures\n", text);
            Assert.AreEqual(text.TrimEnd(), File.ReadAllText(Captures + "check.txt").TrimEnd());
            var page = File.ReadAllText(Captures + "index.html");
            foreach (var picture in Directory.GetFiles(Captures, "picture.png", SearchOption.AllDirectories)) StringAssert.Contains($"src=\"{Path.GetRelativePath(Captures, picture)}\"", page);
        }

        /// <summary>Everything else that is wrong is still said, and the page is written all the same.</summary>
        [Test]
        public void AFaultOfToolsUiIsRed()
        {
            Screen("home", true);
            Screen("units", true);
            var (code, text) = Run("echo \"$2: 1 faults\"; echo '  tall-normal  tap  <Back>: tap area 9 x 9, needs 124 x 124'; echo \"$3: ok\"; echo 'ui: FAILED'; exit 1");
            Assert.AreEqual(1, code, text);
            StringAssert.EndsWith("pictures: RED, 2 screens, 6 pictures\n", text);
            StringAssert.Contains("<li>tall-normal  tap  &lt;Back&gt;: tap area 9 x 9, needs 124 x 124</li>", File.ReadAllText(Captures + "index.html"));
            (code, text) = Run("echo 'pip: no network' >&2; exit 2");
            Assert.AreEqual(1, code);
            StringAssert.Contains("pip: no network\npictures: tools/ui could not start, so nothing was measured", text);
        }

        [Test]
        public void SaysWhatIsMissing()
        {
            var (code, text) = Run(Fine);
            Assert.AreEqual(1, code);
            StringAssert.Contains("pictures: NONE were made. The step before says why", text);
            Screen("battle-fight", false);
            Directory.Delete(Captures + "battle-fight/tablet-normal", true);
            File.Delete(Captures + "battle-fight/small-normal/words.txt");
            File.WriteAllBytes(Captures + "battle-fight/tall-normal/picture.png", Png.With("tEXt", new byte[] { 1 }));
            (code, text) = Run(Fine);
            Assert.AreEqual(1, code);
            StringAssert.Contains("pictures: battle-fight  tablet-normal  missing  this capture is not there\n", text);
            StringAssert.Contains("pictures: battle-fight  small-normal  missing  no words.txt\n", text);
            StringAssert.Contains("pictures: battle-fight  tall-normal  picture  picture.png: more than a picture in it: a part tEXt\n", text);
        }

        /// <summary>A test that is gone, or that no call of Unity took along, leaves nothing behind that could look wrong. So the list says who is missing.</summary>
        [Test]
        public void AScreenOfTheListThatIsMissingIsRed()
        {
            File.WriteAllText(_root + "/client/ci/screens.txt", "home\nshop\nunits\n");
            Screen("home", true);
            Screen("units", false);
            var (code, text) = Run(Fine);
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("pictures: shop  missing  no picture of this screen, and it is in client/ci/screens.txt\n", text);
            StringAssert.DoesNotContain("pictures: home  missing", text);
            StringAssert.EndsWith("pictures: RED, 2 screens, 6 pictures\n", text);
            Screen("shop", false);
            Assert.AreEqual(0, Run(Fine).Code);
        }

        /// <summary>Done when 5: no picture is ever taken into the repo by this.</summary>
        [Test]
        public void GitNeverSeesThem()
        {
            Screen("home", true);
            Assert.AreEqual(0, Run(Fine).Code);
            File.WriteAllText(_root + "/.gitignore", "bin/\n");
            var (code, text) = Run(Fine);
            Assert.AreEqual(1, code);
            StringAssert.Contains("pictures: Git sees the captures", text);
        }

        /// <summary>With the real tools/ui, from the folder that the tests in Unity write.</summary>
        [Test]
        public void TheRealToolMeasuresThem()
        {
            var ui = Path.Combine(ClientFolder.Path, "../tools/ui");
            Screen("home", true);
            var real = $"exec bash '{ui}/run.sh' \"$@\"";
            var (code, text) = Run(real);
            Assert.AreEqual(0, code, text);
            StringAssert.Contains("home: ok\n", text);
            // The box is in another color than its token says.
            Screen("home", true, green: 0);
            (code, text) = Run(real);
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("  tall-normal  token  ", text);
        }

        private (int Code, string Text) Run(string tool)
        {
            File.WriteAllText(_root + "/tools/ui/run.sh", "#!/usr/bin/env bash\n" + tool + "\n");
            return ClientFolder.Run("python3", "", null, "-I", _root + "/client/ci/pictures.py");
        }

        /// <summary>One button on a gray ground.</summary>
        private void Screen(string name, bool kit, byte green = 122)
        {
            foreach (var (glass, width, height, above, below) in new[] { ("small", 1080, 1920, 48, 24), ("tall", 1080, 2340, 140, 100), ("tablet", 1440, 1920, 48, 24) })
            {
                var folder = $"{Captures}{name}/{glass}-normal/";
                Directory.CreateDirectory(folder);
                var picture = Png.Of(width, height, box: (340, 900, 400, 160, 242, green, 69));
                File.WriteAllBytes(folder + "picture.png", picture);
                File.WriteAllText(folder + "words.txt", "");
                if (!kit) continue;
                File.WriteAllBytes(folder + "bare.png", picture);
                var sha = Convert.ToHexString(SHA256.HashData(picture)).ToLowerInvariant();
                File.WriteAllText(folder + "layout.json", $"{{\"version\":1,\"sha256\":{{\"picture.png\":\"{sha}\",\"bare.png\":\"{sha}\"}},\"canvas\":[{width},{height}],\"safe\":[0,{above},{width},{height - above - below}]," +
                    "\"elements\":[{\"id\":\"Play\",\"kind\":\"box\",\"part\":\"main-button\",\"rect\":[340,900,400,160],\"hit\":[340,900,400,160],\"color\":\"#F27A45\",\"tokens\":{\"color\":\"color.play\"}}]}");
            }
            if (!kit) return;
            File.WriteAllText(Captures + name + "/tokens.json", "{\"color\":{\"$type\":\"color\",\"play\":{\"$value\":{\"colorSpace\":\"srgb\",\"components\":[0.949,0.4784,0.2706],\"hex\":\"#f27a45\"}}}}");
            File.WriteAllText(Captures + name + "/captures.json", "{\"screen\":\"" + name + "\",\"tokens\":\"tokens.json\",\"exceptions\":[" +
                string.Join(",", new[] { "loading", "empty", "error", "locked" }.Select(s => $"{{\"check\":\"missing\",\"id\":\"*-{s}\",\"reason\":\"no such state here\"}}")) + "]}");
        }
    }
}
