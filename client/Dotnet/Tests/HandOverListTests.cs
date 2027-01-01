using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.App;
using Game.Impact;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using NUnit.Framework.Internal;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-233: the folder for the people whom the owner hires, as tools/handover/make.py makes it out of the repo. It is made anew here and never compared with an older one, so a page, a picture or a
    /// sound that somebody adds is in the lists by itself and turns nothing red.
    /// </summary>
    [NonParallelizable]
    public sealed class HandOverListTests
    {
        private static readonly string Tool = Path.Combine(HandOverFacts.Repo, "tools", "handover", "make.py");
        private string _out = "";

        [OneTimeSetUp]
        public async Task MakeTheFolder()
        {
            // This runs before the first test, and only before a test is the app set up as in Unity. Alone it found a page without its way out, and was green only when another test had run (T-268).
            var app = new AsInTheEditorAttribute();
            app.BeforeTest(TestExecutionContext.CurrentContext.CurrentTest);
            try { await HandOverFacts.Get(); }
            finally { app.AfterTest(TestExecutionContext.CurrentContext.CurrentTest); }
            _out = Directory.CreateTempSubdirectory("client-handover-").FullName;
            var (code, text) = ClientFolder.Run("python3", "", null, "-I", Tool, "--without-large", "--facts", HandOverFacts.Folder, _out + "/folder");
            Assert.AreEqual(0, code, text);
            TestContext.Progress.WriteLine(text.Trim()); // how many pictures were not here
        }

        [OneTimeTearDown]
        public void NoFolder()
        {
            if (_out != "") Directory.Delete(_out, true);
        }

        [Test]
        public async Task EveryPictureHasALine()
        {
            var lines = Lines("pictures.csv");
            var files = Pictures(HandOverFacts.Repo);
            Assert.Greater(files.Length, 400);
            CollectionAssert.AreEquivalent(files, lines.Where(l => l["file"] != "").Select(l => l["file"]));
            foreach (var line in lines)
                foreach (var column in new[] { "name", "what it is", "size in pixels", "safe area", "corners that stretch", "where it is seen", "who makes it" })
                    Assert.IsNotEmpty(line[column], line["name"] + ": " + column);
            var measured = 0;
            foreach (var line in lines.Where(l => l["file"] != ""))
            {
                var png = File.ReadAllBytes(Path.Combine(HandOverFacts.Repo, line["file"]));
                if (HandOverFacts.IsPointer(png))
                {
                    // On GitHub. make.sh runs this test with all pictures before it makes a folder.
                    StringAssert.StartsWith("the picture is not here", line["size in pixels"], line["name"]);
                    continue;
                }
                measured++;
                var (w, h) = HandOverFacts.SizeOf(png);
                Assert.AreEqual($"{w} x {h}", line["size in pixels"], line["name"]);
                var safe = Regex.Match(line["safe area"], @"^(\d+) x (\d+), from (\d+) left and (\d+) top");
                if (!safe.Success)
                {
                    Assert.AreEqual("all of it", line["safe area"], line["name"]);
                    continue;
                }
                var n = safe.Groups.Values.Skip(1).Select(g => int.Parse(g.Value)).ToArray();
                Assert.That(n[0] > 0 && n[1] > 0 && n[0] + n[2] <= w && n[1] + n[3] <= h, line["name"] + ": " + line["safe area"]);
            }
            Assert.Greater(measured, 100, "those of BattleOverlay, Units and the other features are always here");
            // What a page shows is found on that page.
            var seen = (JObject)(await HandOverFacts.Get())["pictures"]!;
            Assert.Greater(seen.Count, 250);
            foreach (var picture in seen.Properties())
            {
                var line = lines.Single(l => l["name"] == picture.Name && l["file"].Contains("/Looks/Plain/", StringComparison.Ordinal));
                Assert.AreEqual(picture.Value["pages"]!.Count().ToString(), line["pages"], picture.Name);
                StringAssert.Contains(((string)picture.Value["pages"]![0]!).Split('/')[1], line["where it is seen"], picture.Name);
            }
            StringAssert.Contains("20", lines.Single(l => l["name"] == "main")["corners that stretch"]);
            Assert.AreEqual("none, it is never stretched", lines.Single(l => l["name"] == "tab-home")["corners that stretch"]);
            StringAssert.StartsWith("in full color", lines.Single(l => l["name"] == "item_storm_glass_cut")["color"], "gray only where it cannot be used");
            StringAssert.StartsWith("gray", lines.Single(l => l["name"] == "button")["color"]);
            StringAssert.StartsWith("none: the whole picture is pulled", lines.Single(l => l["name"] == "bar_above")["corners that stretch"]);
            // No page shows a button under a finger, and it is wanted all the same.
            StringAssert.StartsWith("pressed", lines.Single(l => l["name"] == "main_down")["state"]);
            Assert.AreEqual(lines.Single(l => l["name"] == "main")["draw it in round"], lines.Single(l => l["name"] == "main_down")["draw it in round"]);
            StringAssert.StartsWith("a person", lines.Single(l => l["name"] == "main")["who makes it"]);
            StringAssert.StartsWith("us", lines.First(l => l["file"].Contains("/Motion/", StringComparison.Ordinal))["who makes it"]);
        }

        /// <summary>A page of a feature that did not exist when this was written, with a picture and a sound of its own.</summary>
        [Test]
        public void ANewPageAndItsPictureComeInByThemselves()
        {
            var root = Directory.CreateDirectory(_out + "/new").FullName;
            var facts = Directory.CreateDirectory(root + "/facts").FullName;
            var seen = JObject.Parse(File.ReadAllText(Path.Combine(HandOverFacts.Folder, "facts.json")));
            seen["pictures"]!["pass_ribbon"] = JObject.Parse("{pages:['Pass/Pass-rewards'],tints:[],plain:true,words:true,turned:false,least:[90,30],most:[90,30],seen:[0,0,1,1]}");
            foreach (var sound in seen["sounds"]!.OfType<JObject>()) sound.Remove("standIn"); // their files are not copied along
            ((JArray)seen["sounds"]!).Add(JObject.Parse("{kind:'cue',id:'Cue.PassStep',file:'Cues/pass_step',seconds:0.5}"));
            File.WriteAllText(facts + "/facts.json", seen.ToString());
            var file = root + "/repo/client/Assets/Game/Pass/Resources/Looks/Plain/Pictures/pass_ribbon.png";
            Copy("client/Assets/Art/UiKit/Resources/Looks/Plain/look.json", "config/units.json", "strings/names/units.en.json", "client/Assets/Game/App/Logic/Cues.cs", "client/Assets/Game/Impact/Logic/Sounds.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, Png.Of(90, 30, box: (0, 0, 90, 30, 9, 9, 9)));
            var (code, text) = ClientFolder.Run("python3", "", null, "-I", Tool, "--facts", facts, "--repo", root + "/repo", "--lists-only", root + "/out");
            Assert.AreEqual(0, code, text);
            var line = Lines("pictures.csv", root + "/out").Single(l => l["name"] == "pass_ribbon");
            Assert.AreEqual("90 x 30", line["size in pixels"]);
            StringAssert.Contains("Pass-rewards", line["where it is seen"]);
            StringAssert.StartsWith("a person", line["who makes it"]);
            Assert.AreEqual("pass_step", Lines("sounds.csv", root + "/out").Single(l => l["id"] == "Cue.PassStep")["name"]);

            void Copy(params string[] paths)
            {
                foreach (var path in paths)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(root + "/repo/" + path)!);
                    File.Copy(Path.Combine(HandOverFacts.Repo, path), root + "/repo/" + path);
                }
            }
        }

        /// <summary>Two things under one name: one of them would take the place of the other.</summary>
        [Test]
        public void EverythingComesBackUnderANameOfItsOwn()
        {
            var names = new[] { "pictures.csv", "sounds.csv", "voices.csv" }.SelectMany(l => Lines(l)).Select(l => l["give it back as"]).ToArray();
            CollectionAssert.AllItemsAreUnique(names.Select(n => n.ToLowerInvariant())); // a computer with Windows knows no large and small letters
            CollectionAssert.IsSubsetOf(new[] { "Cues/defeat.wav", "Music/defeat.wav", "Music/victory.wav", "Blows/last_1.wav", "UiKit/main.png", "new/app_icon.png" }, names);
        }

        /// <summary>A folder with holes in it would go out to a stranger, and nobody would see it here.</summary>
        [Test]
        public void NoFolderIsMadeOfPointers()
        {
            var root = Directory.CreateDirectory(_out + "/pointers").FullName;
            foreach (var file in new[] { "client/Assets/Art/UiKit/Resources/Looks/Plain/look.json", "config/units.json", "strings/names/units.en.json" })
            {
                Directory.CreateDirectory(Path.GetDirectoryName(root + "/repo/" + file)!);
                File.Copy(Path.Combine(HandOverFacts.Repo, file), root + "/repo/" + file);
            }
            File.WriteAllText(root + "/repo/client/Assets/Art/UiKit/main.png", "version https://git-lfs.github.com/spec/v1\noid sha256:4d7a\nsize 12345\n");
            Directory.CreateDirectory(root + "/repo/client/Assets/Game");
            var (code, text) = ClientFolder.Run("python3", "", null, "-I", Tool, "--facts", HandOverFacts.Folder, "--repo", root + "/repo", root + "/out");
            Assert.AreEqual(1, code, text);
            StringAssert.Contains("1 pictures are not here, only their pointers. Run git lfs pull", text);
            Assert.IsFalse(Directory.Exists(root + "/out"));
        }

        [Test]
        public void EverySoundHasALine()
        {
            var lines = Lines("sounds.csv");
            var ids = lines.Select(l => l["id"]).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);
            // Each kind in the code, and "Sound.Rise", which swells before an Arts. A second version is "Cue.Tap 2".
            var kinds = Enum.GetNames(typeof(Cue)).Select(c => "Cue." + c).Concat(Enum.GetNames(typeof(Sound)).Where(s => s != "None").Select(s => "Sound." + s)).Append("Sound.Rise").Concat(Enum.GetNames(typeof(Track)).Select(t => "Track." + t));
            CollectionAssert.AreEquivalent(kinds, ids.Select(i => i.Split(' ')[0]).Distinct());
            CollectionAssert.Contains(ids, "Track.GiantBoss upper");
            // And each file that lies in the game.
            var there = new[] { "client/Assets/Game/Sound/Resources/Cues", "client/Assets/Game/Impact/Resources/Blows" }.SelectMany(f => Directory.GetFiles(Path.Combine(HandOverFacts.Repo, f), "*.wav")).Select(Path.GetFileName);
            CollectionAssert.IsSubsetOf(there, lines.Select(l => Path.GetFileName(l["give it back as"])));
            foreach (var line in lines)
            {
                foreach (var column in new[] { "name", "moment", "length", "loudness", "how often it is heard", "a file takes its place" }) Assert.IsNotEmpty(line[column], line["id"] + ": " + column);
                StringAssert.Contains(" s", line["length"], line["id"]);
                StringAssert.Contains("LUFS", line["loudness"], line["id"]);
                StringAssert.StartsWith("yes", line["a file takes its place"], line["id"]);
            }
        }

        [Test]
        public void EveryVoiceLineHasALine()
        {
            var lines = Lines("voices.csv");
            var heroes = JObject.Parse(File.ReadAllText(Path.Combine(HandOverFacts.Repo, "config", "units.json")))["units"]!.Select(u => (string)u["id"]!).ToArray();
            CollectionAssert.AreEquivalent(heroes, lines.Select(l => l["hero id"]).Distinct());
            foreach (var hero in lines.GroupBy(l => l["hero id"]))
            {
                CollectionAssert.AreEqual(new[] { "summon", "skill", "arts", "true", "hurt", "win", "fall", "home" }, hero.Select(l => l["moment"]), hero.Key);
                foreach (var line in hero)
                    foreach (var column in new[] { "file name", "hero", "who speaks", "when it is heard", "what it means (English)", "how it is said", "longest" }) Assert.IsNotEmpty(line[column], line["file name"] + ": " + column);
            }
            CollectionAssert.AllItemsAreUnique(lines.Select(l => l["file name"]));
            // All of today are written. One who comes later stands in the list as "to be written", and that is no fault of whoever brings him.
            var written = lines.Where(l => !l["what it means (English)"].StartsWith("TO BE WRITTEN", StringComparison.Ordinal)).ToArray();
            Assert.GreaterOrEqual(written.Length, 88);
            CollectionAssert.AllItemsAreUnique(written.Select(l => l["what it means (English)"]));
        }

        [Test]
        public void TheStylePageShowsTheGameAsItIs()
        {
            var page = File.ReadAllText(_out + "/folder/style.html");
            StringAssert.DoesNotContain("{{", page);
            var look = JObject.Parse(File.ReadAllText(Path.Combine(HandOverFacts.Repo, "client/Assets/Art/UiKit/Resources/Looks/Plain/look.json")));
            foreach (var color in ((JObject)look["color"]!).Properties().Where(p => !p.Name.StartsWith('$') && p.Value["$value"] is JObject)) StringAssert.Contains((string)color.Value["$value"]!["hex"]!, page, color.Name);
            foreach (Match picture in Regex.Matches(page, "(?:src|href)=\"([^\"#:]+)\"")) FileAssert.Exists(Path.Combine(_out, "folder", picture.Groups[1].Value));
            foreach (var screen in new[] { "screens/home.jpg", "screens/team.jpg", "screens/fight.jpg" }) StringAssert.Contains(screen, page);
            foreach (var file in new[] { "README.md", "brief-pictures.md", "brief-sounds.md", "brief-voices.md", "test-task.md", "sources.md" }) FileAssert.Exists(_out + "/folder/" + file);
            // What we advise the owner to ask for is not for the eyes of the one he talks to.
            CollectionAssert.IsEmpty(Directory.GetFiles(_out + "/folder", "*", SearchOption.AllDirectories).Where(f => f.Contains("rights", StringComparison.OrdinalIgnoreCase) || f.Contains("owner", StringComparison.OrdinalIgnoreCase)));
            foreach (var text in Directory.GetFiles(_out + "/folder", "*.md")) Assert.IsFalse(Regex.IsMatch(File.ReadAllText(text), @"rights\.md|buyout for|no company yet|% of the fee"), text);
        }

        /// <summary>The test task is written by hand, and a picture can get another name. Each part it asks for is in the list and stands at its top.</summary>
        [Test]
        public void TheTestTaskAsksForWhatIsThere()
        {
            var lines = Lines("pictures.csv").ToLookup(l => l["name"]);
            var rows = File.ReadAllLines(_out + "/folder/test-task.md").Where(l => l.StartsWith("| **", StringComparison.Ordinal)).ToArray();
            Assert.AreEqual(3, rows.Length, "Home, the team page, the fight");
            foreach (var row in rows)
                foreach (Match name in Regex.Matches(row.Split('|')[2], "`([^`]+)`"))
                {
                    var line = lines[name.Groups[1].Value].SingleOrDefault();
                    Assert.IsNotNull(line, name.Value + " is not in the list");
                    Assert.AreEqual("0, the test task", line!["draw it in round"], name.Value);
                }
        }

        /// <summary>Done when 6. Words by our own list; every picture is one of the repo, byte for byte.</summary>
        [Test]
        public void NothingOfTheReferenceGame()
        {
            var words = JObject.Parse(File.ReadAllText(Path.Combine(HandOverFacts.Repo, "strings", "banned-words.en.json")))["words"]!.Select(w => (string)w!).ToArray();
            string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
            var ours = Pictures(HandOverFacts.Repo).Select(f => Path.Combine(HandOverFacts.Repo, f)).Concat(Directory.GetFiles(Path.Combine(HandOverFacts.Repo, "docs/handover/screens"))).Select(Hash).ToHashSet();
            var (texts, pictures) = (0, 0);
            foreach (var file in Directory.GetFiles(_out + "/folder", "*", SearchOption.AllDirectories))
                if (Path.GetExtension(file) is ".png" or ".jpg")
                {
                    pictures++;
                    Assert.IsTrue(ours.Contains(Hash(file)), file);
                }
                else if (Path.GetExtension(file) is ".md" or ".html" or ".csv" or ".txt")
                {
                    texts++;
                    var text = File.ReadAllText(file);
                    foreach (var word in words) StringAssert.DoesNotContain(word.ToLowerInvariant(), text.ToLowerInvariant(), file);
                    Assert.IsFalse(Regex.IsMatch(text, @"\bGS\b|gs-reference|REFERENCE_|reference game", RegexOptions.IgnoreCase), file);
                }
            Assert.Greater(texts, 9);
            Assert.Greater(pictures, 400);
        }

        /// <summary>What a player can see: every picture of the app but those for tests, tools and the editor. The same rule as in make.py, written a second time.</summary>
        private static string[] Pictures(string repo) => Directory.GetFiles(Path.Combine(repo, "client", "Assets"), "*.png", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(repo, f).Replace('\\', '/')).Where(f => !Regex.IsMatch(f, "/(Tests|Editor|ArtLab)/|~/")).ToArray();

        private Dictionary<string, string>[] Lines(string list, string? folder = null)
        {
            var rows = Csv(File.ReadAllText(Path.Combine(folder ?? _out + "/folder", "lists", list)).TrimStart('\uFEFF')).ToArray();
            return rows.Skip(1).Select(r => rows[0].Zip(r).ToDictionary(p => p.First, p => p.Second)).ToArray();
        }

        private static IEnumerable<string[]> Csv(string text)
        {
            var (row, cell, quoted) = (new List<string>(), "", false);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (quoted && c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell += '"'; i++; }
                else if (c == '"') quoted = !quoted;
                else if (!quoted && c is ',' or '\n' && !quoted)
                {
                    row.Add(cell.TrimEnd('\r'));
                    cell = "";
                    if (c == ',') continue;
                    yield return row.ToArray();
                    row.Clear();
                }
                else cell += c;
            }
        }
    }
}
