using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Game.Strings.Tests
{
    // The terms themselves never stand here: this file is scanned too. Examples are built from the list.
    public class StringsTests
    {
        private const string Names = @"{ ""gem"": ""Shiny"", ""odd"": ""{amount}"" }";

        private readonly List<string> _problems = new List<string>();

        private StringTable Table(string text) => StringTable.Load(Names, text, _problems.Add);

        private static BannedList Banned() => BannedList.Load(Repo.Read("strings/banned-words.en.json"));

        [Fact]
        public void MissingIdIsVisible()
        {
            var table = Table(@"{ ""a"": ""Take {name:nope}"" }");

            Assert.Equal("[[missing:no.such]]", table.Text("no.such"));
            Assert.Equal("[[missing:no_such]]", table.Name("no_such"));
            Assert.Equal("Take [[missing:nope]]", table.Text("a"));
            Assert.Equal("[[missing:]]", table.Text(null!));
            Assert.Equal("[[missing:]]", table.Name(null!));
            Assert.Equal(5, _problems.Count);
            Assert.Contains("no.such", _problems[0]);
            Assert.Equal("[[missing:x]]", StringTable.Load("{}", "{}").Text("x")); // nobody listens: still no crash
        }

        [Fact]
        public void FillsPlaceholders()
        {
            var table = Table(@"{ ""a"": ""+{amount} {name:gem}, {amount} for {who}"" }");

            Assert.Equal("+5 Shiny, 5 for Bo", table.Text("a", ("amount", 5), ("who", "Bo")));
            Assert.Empty(_problems);

            Assert.Equal("+5 Shiny, 5 for [[missing:who]]", table.Text("a", ("amount", 5)));
            Assert.Contains("who", Assert.Single(_problems));
            Assert.Contains("'a'", _problems[0]);
            Assert.EndsWith("[[missing:who]]", table.Text("a", ("amount", 5), ("who", null)));
        }

        [Fact]
        public void FilledValuesAreNotReadAgain()
        {
            var table = Table(@"{ ""a"": ""{who} {name:odd}"" }");

            Assert.Equal("{name:gem} {amount}", table.Text("a", ("who", "{name:gem}"), ("amount", 1)));
            Assert.Empty(_problems);
        }

        [Fact]
        public void NumbersLookTheSameOnEveryPhone()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                Assert.Equal("1.5", Table(@"{ ""a"": ""{x}"" }").Text("a", ("x", 1.5)));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Theory]
        [InlineData("open {amount")]
        [InlineData("shut amount}")]
        [InlineData("empty {}")]
        [InlineData("empty {name:}")]
        [InlineData("two {a{b}")]
        [InlineData("two {a{")]
        public void BrokenBracesAreRefused(string text)
        {
            var error = Assert.Throws<FormatException>(() => Table("{ \"a\": \"" + text + "\" }"));
            Assert.Contains("'a'", error.Message);
        }

        [Theory]
        [InlineData(@"{ ""a"": ""1"", ""a"": ""2"" }")]
        [InlineData(@"{ ""a"": 1 }")]
        [InlineData(@"{ ""a"": { ""b"": ""1"" } }")]
        [InlineData(@"[ ""a"" ]")]
        [InlineData(@"{ ""a"": ""1""")]
        [InlineData(@"{} {}")]
        [InlineData("")]
        public void BrokenFilesAreRefused(string json) => Assert.Throws<FormatException>(() => Table(json));

        [Fact]
        public void DatesStayText() => Assert.Equal("2026-01-02T03:04:05Z", Table(@"{ ""a"": ""2026-01-02T03:04:05Z"" }").Text("a"));

        [Fact]
        public void ManyFilesAreOneTable()
        {
            var table = StringTable.Load(new[] { ("names", @"{ ""gem"": ""Shiny"" }"), ("names/a", @"{ ""ore"": ""Dull"" }") },
                new[] { ("text", @"{ ""a"": ""{name:gem}"" }"), ("text/a", @"{ ""b"": ""{name:ore}, {name:gem}"" }") }, _problems.Add);
            Assert.Equal("Shiny", table.Text("a"));
            Assert.Equal("Dull, Shiny", table.Text("b"));
            Assert.True(table.HasName("ore") && table.HasText("b") && !table.HasName("b") && !table.HasText("ore"));
            Assert.Empty(_problems);
        }

        [Theory]
        [InlineData(@"{ ""a"": ""1"" }", @"{ ""a"": ""2"" }")]
        [InlineData(@"{ ""a"": ""1"" }", @"{ ""b"": ""1"", ""a"": ""1"" }")]
        public void AWordInTwoFilesIsRefused(string one, string other)
        {
            var files = new[] { ("text/one", one), ("text/other", other) };
            foreach (var load in new Action[] { () => StringTable.Load(new[] { ("n", "{}") }, files), () => StringTable.Load(files, new[] { ("t", "{}") }) })
            {
                var error = Assert.Throws<FormatException>(load);
                Assert.Contains("'a'", error.Message);
                Assert.Contains("text/one", error.Message);
                Assert.Contains("text/other", error.Message);
            }
        }

        private static (string File, string Json)[] Real(string kind) =>
            Repo.TextFiles(kind).Select(f => (f, Repo.Read(f))).ToArray();

        [Fact]
        public void RealFilesAreWhole()
        {
            var names = Real("names");
            var text = Real("text");
            Assert.Contains(text, f => f.File == "strings/text.en.json");
            foreach (var json in names.Concat(text).Select(f => f.Json))
            {
                using var strict = JsonDocument.Parse(json);
                Assert.All(strict.RootElement.EnumerateObject(), p => Assert.False(string.IsNullOrWhiteSpace(p.Value.GetString()), p.Name));
            }

            // Every {name:...} in the text must exist. Plain placeholders are filled by the screen, so only names count here.
            var table = StringTable.Load(names, text, _problems.Add);
            foreach (var id in table.TextIds) table.Text(id);
            Assert.DoesNotContain(_problems, p => p.Contains("no name"));
            Assert.Equal("Rank 7", table.Text("menu.rank", ("rank", 7)));
        }

        /// <summary>Whatever the Weekly Raid refuses with has a text, and so has its reason in the mailbox. A new code is red until it has one.</summary>
        [Fact]
        public void TheWeeklyRaidHasItsTexts()
        {
            var table = StringTable.Load(Real("names"), Real("text"), _problems.Add);
            var codes = System.Text.RegularExpressions.Regex.Matches(Repo.Read("shared/Game.Contracts/WeeklyRaid/IWeeklyRaidService.cs"), @"const string \w+ = ""(\w+)""").Select(m => m.Groups[1].Value).ToList();
            Assert.Equal(3, codes.Count);
            Assert.All(codes, code => Assert.True(table.HasText("refused." + code), code));

            // As the mailbox makes the id (GiftsPopUp): the reason as the server stores it, in small letters.
            var reason = System.Text.RegularExpressions.Regex.Match(Repo.Read("server/Game.Server/WeeklyRaid/WeeklyRaids.cs"), @"const string Win = ""(\w+)\.\w+""").Groups[1].Value;
            Assert.True(table.HasText("home.gift." + reason.ToLowerInvariant()), reason);
        }

        private StringTable RealTable() => StringTable.Load(Real("names"), Real("text"), _problems.Add);

        /// <summary>What stands in part 4 of docs/CAMPAIGN.md is what the player reads, word for word: chapters, stages with their lines, enemies, events.</summary>
        [Fact]
        public void TheWar()
        {
            var table = RealTable();
            var campaign = Repo.Read("docs/CAMPAIGN.md");
            var from = campaign.IndexOf("## 4. ", StringComparison.Ordinal);
            var part = campaign.Substring(from, campaign.IndexOf("## 5. ", StringComparison.Ordinal) - from);

            var chapters = Regex.Matches(part, @"^### Chapter (\d): (.+)$", RegexOptions.Multiline);
            Assert.Equal(3, chapters.Count);
            Assert.All(chapters, c => Assert.Equal(c.Groups[2].Value.Trim(), table.Name("chapter." + c.Groups[1].Value)));

            var stages = Regex.Matches(part, @"^\| (s\d_\d+) \| [^|]+ \| \*\*([^|*]+)\*\*[^|]* \| [ABC] \| [^|]+ \| ([^|]+) \|$", RegexOptions.Multiline);
            Assert.Equal(30, stages.Count);
            foreach (Match stage in stages)
            {
                Assert.Equal(stage.Groups[2].Value, table.Name("stage." + stage.Groups[1].Value));
                Assert.Equal(stage.Groups[3].Value.Trim(), table.Text("quests.about." + stage.Groups[1].Value));
            }

            var enemies = Regex.Matches(part, @"^\| `(en_\w+)`(?:, `(en_\w+)`)? \|[^|]*\| ([^|]+) \|", RegexOptions.Multiline);
            Assert.Equal(16, enemies.Count);
            foreach (Match enemy in enemies)
            {
                var ids = enemy.Groups.Cast<Group>().Skip(1).Take(2).Where(g => g.Success).Select(g => g.Value).ToArray();
                var becomes = ids.Length == 1 ? new[] { enemy.Groups[3].Value.Trim().Trim('*') } : enemy.Groups[3].Value.Trim().Split(", ");
                Assert.Equal(becomes, ids.Select(id => table.Name("enemy." + id)));
            }

            var events = Regex.Match(part, @"eight small events \(([^)]+)\) keep their ids and get war names: ([^.]+)\.");
            Assert.Equal(events.Groups[2].Value.Split(", "), events.Groups[1].Value.Split(", ").Select(id => table.Name("event.ev_" + id + "_01")));
            Assert.Equal(new[] { "Warding Seal", "Worn Warding Seal", "Polished Warding Seal" }, new[] { "", "worn_", "polished_" }.Select(kind => table.Name("item.eq_" + kind + "warding_bell")));
            Assert.Equal("War Market", table.Name("shop.sh_market"));
        }

        /// <summary>Ruling R74 and rule 9 of the campaign. Ids keep their old words; only what a player reads counts. One event of part 4 is called The Last Choir.</summary>
        [Fact]
        public void NoBells()
        {
            var bell = new Regex(@"\b(bells?|chimes?|clappers?|choirs?|cantors?|ringing|ringers?|belfry|belfries)\b", RegexOptions.IgnoreCase);
            Assert.All(new[] { "Market Bell", "The Choir Loft", "BELLS", "a chime." }, w => Assert.Matches(bell, w));
            Assert.All(new[] { "belly", "A Broken Bellows", "bringing" }, w => Assert.DoesNotMatch(bell, w));
            foreach (var (file, json) in Real("names").Concat(Real("text")))
            {
                using var words = JsonDocument.Parse(json);
                Assert.All(words.RootElement.EnumerateObject(), p => Assert.False(bell.IsMatch(p.Value.GetString()!.Replace("The Last Choir", "")), file + " " + p.Name + ": " + p.Value));
            }
        }

        /// <summary>Every name that T-140 replaced: items, chapters, stages, enemies, events with their shops and coins, the places of each chapter, heroes, the game.</summary>
        private const string OldNames =
            "Clapper Spear|Mending Chime|Warding Bell|Market Bell|Tuning Fork|Ringing Steel|Bell Market|" +
            "The Last Forge|The Drowned Choir|The Sleeping Root|" +
            "Cold Ashes|Embers on the Road|The Slag Yard|Hounds at the Gate|A Broken Bellows|The Quiet Anvils|Smoke over the Mill|The Knight of Cinders|Under the Great Bell|The Bell Warden|" +
            "Wet Stones|The Mist Ferry|Lanterns in the Reeds|A Song without Singers|The Sunken Market|Crabs on the Stair|The Long Low Tide|The Knight of the Deep|The Tide Cantor|" +
            "Moss on the Milestones|The Spore Lights|A Wall of Thorns|The Hollow Orchard|Boulders that Breathe|The Green Stair|Where the Birds Stopped|The Knight of Briars|The Heartwood Door|The Root Regent|" +
            "Bell Warden|Boulder Crab|Brine Crab|Cinder Moth|Dawn Hound|Drowned Knight|Dusk Hound|Ember Hound|Furnace Knight|Mist Moth|Moss Hound|Root Knight|Root Regent|Slag Crab|Spore Moth|Tide Cantor|Tide Hound|" +
            "The Great Rope|The Choir Comes Ashore|The Choir Loft|Wet Hymn Sheet|Every Hammer at Once|The Nail Barrel|The Root Turns Over|The Acorn Cart|Restless Acorn|" +
            "The Empty Ferry|The Lantern Boat|Reed Lantern|The Tinkers' Fair|The Button Tray|Brass Button|Kites over the Isles|The Kite Stall|Kite Ribbon|" +
            "The Cold Road|The Outer Yards|The Anvil Hall|The Burnt Mill|Below the Bell|The Wet Shore|The Reed Lanes|The Drowned Streets|The Low Tide|The Nave|" +
            "The Old Milestones|The Thorn Wall|The Breathing Hills|The Silent Wood|The Heartwood|" +
            "Gacha RPG|Bram Aldergrave|Dorrin Ashe";

        /// <summary>None of them comes back, not even inside another name or a sentence.</summary>
        [Fact]
        public void NoOldName()
        {
            var old = new Regex(@"\b(" + string.Join("|", OldNames.Split('|').Select(Regex.Escape)) + @")\b", RegexOptions.IgnoreCase);
            Assert.All(new[] { "Worn Tuning Fork", "You are at the nail barrel." }, w => Assert.Matches(old, w));
            Assert.DoesNotMatch(old, "The Flooded Nave"); // it kept its name
            foreach (var (file, json) in Real("names").Concat(Real("text")))
            {
                using var words = JsonDocument.Parse(json);
                Assert.All(words.RootElement.EnumerateObject(), p => Assert.False(old.IsMatch(p.Value.GetString()!), file + " " + p.Name + ": " + p.Value));
            }
        }

        /// <summary>The first ten are called as docs/tickets/first-ten.md calls them, and the names they had before stand nowhere.</summary>
        [Fact]
        public void TheTen()
        {
            var table = RealTable();
            var ten = Regex.Matches(Repo.Read("docs/tickets/first-ten.md"), @"^## (u\d\d) ([^:]+):", RegexOptions.Multiline).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
            Assert.Equal(10, ten.Count);
            Assert.Equal(("Rusk Aldergrave", "Dorrin Holt"), (ten["u04"], ten["u07"]));
            Assert.Equal(ten["u04"], table.Name("unit.u04"));
            foreach (var (id, name) in ten)
            {
                if (table.HasName("unit." + id)) Assert.Equal(name, table.Name("unit." + id));
                if (table.HasText("story.name." + id)) Assert.Equal(name, table.Text("story.name." + id));
            }

            var old = new Regex(@"\bBram\b|\bDorrin " + "Ashe" + @"\b");
            Assert.All(new[] { "Bram's break", "Dorrin " + "Ashe" }, w => Assert.Matches(old, w));
            var files = TermScan.FilesOf(Repo.Root).Concat(Repo.TextFiles("names")).Concat(Repo.TextFiles("text"))
                .Concat(Directory.GetFiles(Path.Combine(Repo.Root, "tools"), "*.md", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Repo.Root, f)))
                .Where(f => Regex.IsMatch(f, @"\.(json|cs|md|txt|py)$") && !f.EndsWith("StringsTests.cs", StringComparison.Ordinal)).ToArray();
            Assert.Contains("strings/names/units.en.json", files);
            Assert.All(files, f => Assert.False(old.IsMatch(Repo.Read(f)), f));
        }

        /// <summary>Ruling R76: the start page says it, and so does the phone under the sign of the app.</summary>
        [Fact]
        public void TheName()
        {
            var table = RealTable();
            Assert.Equal("Fragments of Infinity", table.Text("boot.title"));
            Assert.Contains("\n  productName: Fragments of Infinity\n", Repo.Read("client/ProjectSettings/ProjectSettings.asset").Replace("\r", ""));
        }

        // The rename in Phase 9 replaces names.en.json only, so sentences must point at names.
        [Fact]
        public void SentencesPointAtNames() =>
            Assert.All(Real("text"), f => Assert.Empty(new TermScan(Banned().Words).Find(f.Json)));

        [Fact]
        public void BannedListLoads()
        {
            var list = Banned();

            Assert.Equal(21, list.Words.Count);
            Assert.Equal(21, list.Words.Distinct().Count());
            Assert.All(list.Words, w => Assert.Equal(w.Trim(), w));
            Assert.False(list.Enforced);
        }

        [Fact]
        public void TermsOnlyInStringsFile()
        {
            var scan = new TermScan(Banned().Words);
            var files = TermScan.FilesOf(Repo.Root);

            Assert.Contains("shared/Game.Strings/StringTable.cs", files); // it really looked
            var hits = scan.FindInFiles(Repo.Root, files);
            Assert.True(hits.Count == 0, "Display terms belong in /strings. Use the plain id here:\n" + string.Join("\n", hits));
        }

        [Fact]
        public void ScanFindsEveryTermInItsDisplayForms()
        {
            var words = Banned().Words;
            var scan = new TermScan(words);
            foreach (var w in words)
            {
                var forms = new List<string> { w, $"\"{w}\"", w.ToUpperInvariant(), $"m_Text: {w}", $"\"\\n{w}!\"", $"\\u0022{w}\\u0022", $"\\u000a{w}", $"&#10;{w}&quot;", $"// {w}s cost", $"<b>{w}</b>" };
                if (w.Contains(' ')) forms.AddRange(new[] { w.ToLowerInvariant(), w.Replace(" ", "  "), w.Replace(' ', '\u00a0'), w.Replace(" ", "\\n"), w.Replace(" ", "\n    "), w.ToUpperInvariant().Replace(" ", "\\n"), w.Replace(" ", "\\u00a0") });
                var spaces = new[] { "\\u0020", "\\u000A", "&nbsp;", "&#32;", "&#160;", "&#xA0;", "&#10;", "&#xA;", "&#xa;", "&#x000D;" };
                if (w.Contains(' ')) forms.AddRange(spaces.Select(gap => w.Replace(" ", gap)));
                if (w.Contains('\'')) forms.AddRange(new[] { "’", "", "''", "\\'", "\\u0027", "\\u2019", "&apos;", "&#39;", "&#x27;", "&rsquo;", "&#8217;", "&#x2019;" }.Select(a => w.Replace("'", a)));
                foreach (var form in forms) Assert.True(scan.Find(form).Contains(w), $"not found: {form}");
            }
        }

        [Fact]
        public void ScanLetsPlainIdsPass()
        {
            var words = Banned().Words;
            var scan = new TermScan(words);
            foreach (var w in words)
            {
                var plain = w.Replace("'", "");
                var ids = new List<string> { plain.ToLowerInvariant().Replace(' ', '_') };
                if (w.Contains(' ')) ids.AddRange(new[] { plain.Replace(" ", ""), plain.ToLowerInvariant().Replace(' ', '-'), plain.ToUpperInvariant().Replace(' ', '_') });
                foreach (var id in ids)
                    foreach (var line in new[] { id, $"\"{id}\": 3", $"Kind.{id}", $"x_{id}_cost" })
                        Assert.True(scan.Find(line).Count == 0, $"wrongly found: {line}");
            }
            foreach (var line in new[] { "true_arts", "TrueArts", "SuperArts", "ether", "\"tier\": \"ascended\"", "enabled: true\narts: 3", @"enabled: true\narts: 3", "enabled: true\r\n  arts: 3", "enabled: true&#10;arts: 3" })
                Assert.True(scan.Find(line).Count == 0, $"wrongly found: {line}");
        }

        [Fact]
        public void ScanReadsNewFilesAndSkipsFoldersThatAreNotThere()
        {
            var term = Banned().Words[1];
            var root = Directory.CreateTempSubdirectory("strings-scan-").FullName;
            try
            {
                Git(root, "init", "-q");
                Put(root, ".gitignore", "bin/\n");
                Put(root, "docs/notes.md", term);
                Put(root, "strings/names.en.json", term);
                Put(root, "config/bin/copy.json", term);
                Assert.Empty(TermScan.FilesOf(root)); // no scanned folder exists with a file git would take

                Put(root, "config/bad.json", "{\n  \"label\": \"" + term + "\"\n}");
                Put(root, "client/" + term + ".txt", "fine");
                Put(root, "client/picture.png", "\0" + term);
                Put(root, "server/good.cs", "var x = \"battle_ether\";");

                var hits = new TermScan(Banned().Words).FindInFiles(root, TermScan.FilesOf(root));
                Assert.Equal(2, hits.Count);
                Assert.Contains(hits, h => h.StartsWith("config/bad.json:2:"));
                Assert.Contains(hits, h => h.StartsWith("client/" + term));
            }
            finally { Directory.Delete(root, true); }
        }

        [Theory]
        [InlineData("client")]
        [InlineData("sim")]
        [InlineData("shared")]
        [InlineData("server")]
        [InlineData("config")]
        public void ScanLooksInEveryFolder(string folder)
        {
            var words = Banned().Words;
            var root = Directory.CreateTempSubdirectory("strings-scan-").FullName;
            try
            {
                Git(root, "init", "-q");
                Put(root, folder + "/deep/bad.txt", words[1]);
                Assert.StartsWith(folder + "/deep/bad.txt:1:", Assert.Single(new TermScan(words).FindInFiles(root, TermScan.FilesOf(root))));
            }
            finally { Directory.Delete(root, true); }
        }

        private static void Put(string root, string file, string content)
        {
            var path = Path.Combine(root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        private static void Git(string root, params string[] args)
        {
            var info = new ProcessStartInfo("git") { WorkingDirectory = root };
            foreach (var a in args) info.ArgumentList.Add(a);
            using var git = Process.Start(info)!;
            git.WaitForExit();
            Assert.Equal(0, git.ExitCode);
        }
    }
}
