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
        /// <summary>
        /// The filter for logins takes a long path for something random when a folder in it is called like this. Until PR 405 the end that the machine gives a temp folder did that in about one run of 50, and then
        /// "home: ok" was "(hidden): ok". With this name it always does, so every test here stands in such a folder.
        /// </summary>
        private const string Unlucky = "/Zq8vK2mR7tLw9bXcQ4nHdf0sJ3yPg6";

        private string _root = "";

        private string Captures => _root + "/client/Build/captures/";

        [SetUp]
        public void NewRepo()
        {
            _root = Directory.CreateTempSubdirectory("client-pictures-").FullName + Unlucky;
            Directory.CreateDirectory(_root + "/client/ci");
            Directory.CreateDirectory(_root + "/tools/ui");
            foreach (var file in new[] { "pictures.py", "png.py", "redact.py" }) File.Copy(Path.Combine(ClientFolder.Path, "ci", file), $"{_root}/client/ci/{file}");
            File.Copy(Path.Combine(ClientFolder.Path, "../.gitignore"), _root + "/.gitignore");
            File.WriteAllText(_root + "/client/ci/screens.txt", "");
            Assert.AreEqual(0, ClientFolder.Run("git", "", null, "init", "-q", _root).Code);
        }

        [TearDown]
        public void NoRepo() => Directory.Delete(_root[..^Unlucky.Length], true);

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

        /// <summary>The machine has four processors, and measuring is the last thing before the time of the job is up. Nothing is measured twice or not at all, and the order stays.</summary>
        [Test]
        public void ManyScreensAreMeasuredBesideEachOther()
        {
            var names = Enumerable.Range(10, 26).Select(i => "s" + i).ToArray();
            foreach (var name in names) Screen(name, true);
            var (code, text) = Run("echo call >> " + _root + "/calls; " + Fine);
            Assert.AreEqual(0, code, text);
            Assert.AreEqual(names.Select(n => n + ": ok"), text.Split('\n').Where(l => l.StartsWith("s", StringComparison.Ordinal)));
            Assert.AreEqual(Math.Min(4, Math.Min(Environment.ProcessorCount, 26 / 8)), File.ReadAllLines(_root + "/calls").Length);
            (code, text) = Run("for s in \"${@:2}\"; do case $s in *s35) echo \"$s: 1 faults\"; echo '  tall-normal  tap  Back: too small'; echo 'ui: FAILED'; exit 1;; *) echo \"$s: ok\";; esac; done");
            Assert.AreEqual(1, code, "one of them is enough: " + text);
            StringAssert.Contains("<li>tall-normal  tap  Back: too small</li>", File.ReadAllText(Captures + "index.html"));
        }

        /// <summary>The folder goes before the filter looks, and the filter sees all the rest: what stands right behind the folder, too.</summary>
        [Test]
        public void ALoginBehindTheFolderStaysHidden()
        {
            Screen("home", true);
            var serial = "F4-" + string.Join("-", "ABCD", "EFGH", "IJKL", "MNOP", "QRST"); // in pieces: hygiene.py cannot know that it is made up
            var (mail, word, random) = ("some.body" + "@" + "example.com", "kpqr" + "wxyz" + "stuv", "q7Zt2Lw9Xc4V" + "b8Nm1Kd6Rf3Hs5" + "Jg0Py7Ua2Te4Io");
            var (code, text) = Run($"for s in '{serial}' '{mail}' '{word}' '{random}'; do echo \"${{2%/*}}/$s: 1 faults\"; echo \"  ${{2%/*}}/$s  tap  Back\"; done; echo \"$2: ok\"", new() { ["UNITY_PASSWORD"] = word });
            Assert.AreEqual(0, code, text);
            StringAssert.Contains("home: ok\n", text);
            foreach (var secret in new[] { serial, "IJKL", mail, "example", word, random }) StringAssert.DoesNotContain(secret, text + File.ReadAllText(Captures + "index.html") + File.ReadAllText(Captures + "check.txt"));
        }

        /// <summary>The last word about a run is said here, so what the tests before did not finish stands here too.</summary>
        [Test]
        public void TheLastLinesSayWhatTheTestsLeft()
        {
            Screen("home", true);
            Directory.CreateDirectory(_root + "/client/Library");
            File.WriteAllText(_root + "/client/Library/suites.txt", "unity: 2 of 3 suites ran to their end, 4 of 74 tests passed\n");
            var (code, text) = Run(Fine);
            Assert.AreEqual(0, code, "that step is red already: " + text);
            StringAssert.EndsWith("pictures: ok, 1 screens, 3 pictures\nunity: 2 of 3 suites ran to their end, 4 of 74 tests passed\n", text);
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

        private (int Code, string Text) Run(string tool, System.Collections.Generic.Dictionary<string, string>? more = null)
        {
            File.WriteAllText(_root + "/tools/ui/run.sh", "#!/usr/bin/env bash\n" + tool + "\n");
            return ClientFolder.Run("python3", "", more, "-I", _root + "/client/ci/pictures.py");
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
