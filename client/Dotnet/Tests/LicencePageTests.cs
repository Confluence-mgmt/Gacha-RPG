using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// The page of licences against what is really in the app: the C# packages that go into it, Unity's packages, fonts, and what docs/BORROWED.md says was
    /// copied. Something new, or another version of something old, is red here until its licence is on the page.
    /// </summary>
    [NonParallelizable]
    public sealed class LicencePageTests
    {
        private static readonly string Repo = PaperMenu.Repo;

        /// <summary>In the project, and in no build for players.</summary>
        private static readonly Dictionary<string, string> NotInTheApp = new()
        {
            ["unity:com.game.shared"] = "ours",
            ["unity:com.unity.test-framework"] = "tests",
            ["unity:com.unity.test-framework.performance"] = "tests",
            ["unity:com.unity.ext.nunit"] = "tests",
            ["unity:com.unity.nuget.mono-cecil"] = "the editor only",
            ["unity:com.unity.searcher"] = "the editor only",
            ["unity:com.unity.shadergraph"] = "the editor only",
        };

        /// <summary>Four that Unity has itself, so prepare.sh does not copy them: see client/NuGet, which names them too. And one for the compiler.</summary>
        private static readonly string[] NotCopied = { "System.Buffers", "System.Memory", "System.Numerics.Vectors", "System.Threading.Tasks.Extensions", "MessagePackAnalyzer" };

        [SetUp]
        public void OurFiles() => LicencesPage.Read = LicenceFiles.Read;

        [TearDown]
        public void NoFiles() => LicencesPage.Read = null;

        [Test]
        public void NoneIsMissing()
        {
            var there = Packages().Concat(UnityPackages()).Concat(Fonts()).ToArray();
            Assert.Greater(there.Length, 25, "nothing was found");
            var listed = Licence.All(LicenceFiles.Read).SelectMany(l => l.Covers).ToArray();
            CollectionAssert.AllItemsAreUnique(listed);
            CollectionAssert.IsEmpty(there.Except(listed), "in the app, and its licence is not on the page: client/Assets/Game/MenuPages/Resources/Licences/list.json");
            CollectionAssert.IsEmpty(listed.Where(l => !l.StartsWith("file:", StringComparison.Ordinal)).Except(there), "on the page, and not in the app any more");
            foreach (var file in listed.Where(l => l.StartsWith("file:", StringComparison.Ordinal)).Select(l => Path.Combine(Repo, l.Substring(5)))) Assert.IsTrue(File.Exists(file) || Directory.Exists(file), file);
        }

        /// <summary>
        /// Which text belongs to whom, and the beginning of its SHA-256, as it came out of the package on 28 December 2026. A text that is cut short or
        /// stands with another maker is red. A new version of a package brings its own texts, and a new line here.
        /// </summary>
        private static readonly Dictionary<string, (string Of, string Sha)> Texts = new()
        {
            ["Looks/Plain/BarlowSemiCondensed-OFL"] = ("Barlow Semi Condensed", "186d750eb496a4c1"),
            ["Looks/Plain/Grenze-OFL"] = ("Grenze", "f579cdd2fd84b13f"),
            ["Licences/unity-packages"] = ("Unity packages", "75f6888bf3d455a4"),
            ["Licences/burst"] = ("Burst", "9bd567d6de754ab7"),
            ["Licences/burst-parts"] = ("Burst", "01b366462da89d10"),
            ["TextMeshPro/LICENSE"] = ("TextMesh Pro", "e4c10d0393b62b70"),
            ["Licences/newtonsoft"] = ("Newtonsoft.Json", "fb265c4631589ca3"),
            ["Licences/yetanotherhttphandler"] = ("YetAnotherHttpHandler", "52a8643fc2a12d84"),
            ["Licences/yetanotherhttphandler-parts"] = ("YetAnotherHttpHandler", "3577aca3e17b68e3"),
            ["Licences/magiconion"] = ("MagicOnion", "2ec6dbfa70f83a82"),
            ["Licences/mastermemory"] = ("MasterMemory", "ebeab2c7d9f38e0d"),
            ["Licences/messagepack"] = ("MessagePack for C#", "580852521f6e48cb"),
            ["Licences/grpc"] = ("gRPC for .NET", "cfc7749b96f63bd3"),
            ["Licences/dotnet"] = (".NET libraries", "cfc21f5e8bd655ae"),
            ["Licences/dotnet-parts"] = (".NET libraries", "7238e7fd468427aa"),
            ["Licences/stringtools"] = ("StringTools", "9aebac42398b50e6"),
            ["Licences/stringtools-parts"] = ("StringTools", "1b558b1506eff1c6"),
            ["Licences/pcg32"] = ("PCG random numbers", "585c8acfbe1aea78"),
            ["Licences/sounds"] = ("Sounds and music", "8365e883dd785b04"),
            ["Licences/cc0"] = ("Sounds and music", "a2010f343487d3f7"),
        };

        [Test]
        public void EachTextIsWholeAndWithItsMaker()
        {
            var shown = Licence.All(LicenceFiles.Read).SelectMany(l => l.Texts.Select(t => (Text: t, l.Name))).ToArray();
            CollectionAssert.AreEquivalent(Texts.Select(t => (t.Key, t.Value.Of)), shown.Select(s => (s.Text, s.Name)));
            foreach (var (text, (_, sha)) in Texts)
                Assert.AreEqual(sha, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(LicenceFiles.Read(text).Replace("\r", "")))).ToLowerInvariant()[..16], text);
        }

        /// <summary>What the render pipeline of Unity brings along: one in its notices, two only at the top of its shader files.</summary>
        [TestCase("NVIDIA CORPORATION. All rights reserved.", "Neither the name of NVIDIA CORPORATION")]
        [TestCase("Copyright (C) 2013 Jorge Jimenez", "SubpixelMorphologicalAntialiasing.hlsl")]
        [TestCase("Copyright (c) 2021 Advanced Micro Devices, Inc.", "ffx_fsr1.hlsl")]
        public void TheShadersOfOthersAreThere(string who, string what)
        {
            var text = LicenceFiles.Read(Licence.All(LicenceFiles.Read).Single(l => l.Covers.Any(c => c.StartsWith("unity:com.unity.render-pipelines.universal@", StringComparison.Ordinal))).Texts.Single());
            StringAssert.Contains(who, text);
            StringAssert.Contains(what, text);
        }

        /// <summary>Whoever copies something into the app writes it into docs/BORROWED.md. Then it stands on the page too, or here with the reason.</summary>
        [Test]
        public void WhatWasCopiedIsThere()
        {
            var listed = Licence.All(LicenceFiles.Read);
            var fine = new Dictionary<string, string>
            {
                ["client/Packages/manifest.json"] = "Unity's packages: NoneIsMissing reads the list of them",
                ["client/NuGet"] = "the C# packages: the same",
                ["sim/Game.Sim/Core/RngStreams.cs"] = "public domain",
                ["client/Assets/Game/MenuPages/Resources/Licences"] = "the texts of the page itself",
            };
            var rows = File.ReadAllLines(Path.Combine(Repo, "docs/BORROWED.md")).Where(l => l.StartsWith("| ", StringComparison.Ordinal)).Select(l => l.Split('|')).Where(c => c.Length > 5).ToArray();
            Assert.Greater(rows.Length, 30);
            var seen = 0;
            foreach (var row in rows)
            {
                var places = Regex.Matches(row[2], "`([^`]+)`").Select(m => m.Groups[1].Value.TrimEnd('/')).Where(p => Regex.IsMatch(p, "^(client/(Assets|NuGet|Packages)|sim/Game\\.Sim/|shared/)") && !p.Contains('~')).ToArray();
                if (places.Length == 0 || row[1].Contains("not copied in") || places.Any(fine.ContainsKey)) continue;
                seen++;
                Assert.IsTrue(places.Any(p => listed.Any(l => l.Covers.Any(c => Covers(c, p)))), "not on the page of licences: " + row[1].Trim());
            }
            Assert.GreaterOrEqual(seen, 4, "two fonts, the letters of Unity, the random numbers");

            static bool Covers(string covers, string place) => covers.StartsWith("file:", StringComparison.Ordinal) ? covers.Substring(5).TrimEnd('/').StartsWith(place, StringComparison.Ordinal)
                : covers.StartsWith("font:", StringComparison.Ordinal) && (place.EndsWith("/" + covers.Substring(5), StringComparison.Ordinal) || File.Exists(Path.Combine(Repo, place, covers.Substring(5))));
        }

        /// <summary>Many recordings share two folders, so the folder alone does not say that each of them is named. Each one that make.py builds from stands on the page and in docs/BORROWED.md, with its maker and its address.</summary>
        [Test]
        public void EachRecordingIsNamed()
        {
            var page = LicenceFiles.Read("Licences/sounds").Replace("\r", "");
            var borrowed = File.ReadAllText(Path.Combine(Repo, "docs/BORROWED.md"));
            var sources = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(Repo, "tools/sounds/sources.json"))).Properties().Select(p => p.Value).ToArray();
            Assert.Greater(sources.Length, 20);
            Assert.Multiple(() =>
            {
                foreach (var one in sources)
                {
                    StringAssert.Contains($"{one["title"]}\nby {one["maker"]}\n{one["page"]}\n", page);
                    StringAssert.Contains($"| \"{one["title"]}\" (", borrowed);
                    StringAssert.Contains($"{one["maker"]}, {one["page"]} |", borrowed);
                }
            });
        }

        /// <summary>The app has no library for Android that is not ours. When one comes in, its licence comes here.</summary>
        [Test]
        public void NoAndroidLibraryYet()
        {
            foreach (var file in Directory.GetFiles(ClientFolder.Path + "/Assets", "*.gradle", SearchOption.AllDirectories))
            {
                var text = Regex.Replace(File.ReadAllText(file), "//.*", "");
                if (!Regex.IsMatch(text, @"^\s*(implementation|api)\b", RegexOptions.Multiline)) continue;
                StringAssert.Contains("def googleSignIn = false", text, file + " brings a library into the app");
                StringAssert.Contains("if (googleSignIn)", text, file);
            }
            CollectionAssert.IsEmpty(Directory.GetFiles(ClientFolder.Path + "/Assets", "*.*", SearchOption.AllDirectories).Where(f => !f.Contains("/Plugins/NuGet/") && Regex.IsMatch(f, @"\.(dll|so|aar|jar|a|framework)$")));
        }

        /// <summary>From the first tap to the last word of the longest text, in letters that the app has.</summary>
        [Test]
        public void EveryTextCanBeRead()
        {
            foreach (var large in new[] { false, true })
            {
                KitFiles.LetterScale = large ? EveryPage.Largest : 1;
                try { ReadAll(large); }
                finally { KitFiles.LetterScale = 1; }
            }
        }

        private static void ReadAll(bool large)
        {
            using var menu = new PaperMenu(PaperMenu.Glasses[1].Glass, MenuPagesPlaces.All().ToArray());
            menu.Player.WithMenuPages();
            menu.Player.WithSocial();
            menu.Start();
            menu.Tap("Tabs/Menu");
            menu.Pass(1000);
            Assert.IsTrue(menu.Tap("Column/Licences"));
            menu.Pass(1000);
            var all = Licence.All(LicenceFiles.Read);
            var letters = new HashSet<char>();
            for (var i = 0; i < all.Length; i++)
            {
                Assert.AreEqual(all[i].Name, menu.Part("Licence/" + i).Text);
                Assert.IsTrue(menu.Tap("Licence/" + i));
                menu.Pass(1000);
                Assert.AreEqual(all[i].Name, menu.Part("Paper").Text);
                var read = "";
                while (true)
                {
                    var texts = menu.Pieces.Where(p => p.Id.StartsWith("Text/", StringComparison.Ordinal)).ToArray();
                    Assert.IsNotEmpty(texts);
                    foreach (var text in texts)
                    {
                        read += text.Text;
                        var role = menu.Look.Role(text);
                        Assert.IsTrue(Larger.Fits(text, role, Letters.Width), $"{all[i].Name}, scale {text.Scale}: {text.Text}");
                        var strange = text.Text.Where(c => c != ' ' && c != '\n' && !letters.Contains(c)).Distinct().Where(c => !Letters.Has(c, role)).ToArray();
                        letters.UnionWith(text.Text);
                        Assert.IsEmpty(strange, all[i].Name + ": the letters have no " + string.Join(" ", strange.Select(c => ((int)c).ToString("X4"))));
                    }
                    if (!menu.Has("Main") || menu.Part("Main").Tint == "off") break;
                    // At the largest size the first pages say enough: the way they are cut is the same.
                    if (large && menu.Part("Title").Text2!.StartsWith("4/", StringComparison.Ordinal)) break;
                    menu.Scroll(300);
                    Assert.IsTrue(menu.Tap("Main"));
                    menu.Pass(300);
                    Assert.AreEqual(0, menu.ListAt, "the next page begins at its top");
                }
                if (!large) Assert.AreEqual(Bare(string.Concat(all[i].Texts.Select(LicenceFiles.Read))), Bare(read), all[i].Name + ": every word, and in this order");
                menu.Tap("Back");
                menu.Pass(1000);
            }

            // Lines of dashes only draw, and where a line ends is ours.
            static string Bare(string text) => Regex.Replace(text, @"[\s\-=*]", "");
        }

        /// <summary>Earlier at the left and next at the right, as one turns pages. Where there is nothing earlier there is no arrow, and never a padlock.</summary>
        [Test]
        public void Arrows()
        {
            using var menu = new PaperMenu(PaperMenu.Glasses[1].Glass, MenuPagesPlaces.All().ToArray());
            menu.Player.WithMenuPages();
            menu.Player.WithSocial();
            menu.Start();
            menu.Tap("Tabs/Menu");
            menu.Pass(1000);
            menu.Tap("Column/Licences");
            menu.Pass(1000);
            menu.Tap("Licence/0");
            menu.Pass(1000);
            Assert.AreEqual("1/2", menu.Part("Title").Text2);
            Assert.IsFalse(menu.Has("Earlier"));
            var next = menu.Place("Main");
            Assert.IsTrue(menu.Tap("Main"));
            menu.Pass(300);
            Assert.AreEqual("2/2", menu.Part("Title").Text2);
            Box back = menu.Place("Back"), earlier = menu.Place("Earlier");
            Assert.AreEqual(next, menu.Place("Main"), "the button stays under the finger");
            Assert.IsTrue(back.Right < earlier.X && earlier.Right < next.X, "Back, earlier, next");
            CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Picture == "icon_lock").Select(p => p.Id));
            Assert.IsTrue(menu.Tap("Earlier"));
            menu.Pass(300);
            Assert.AreEqual("1/2", menu.Part("Title").Text2);
            Assert.IsFalse(menu.Has("Earlier"));
        }

        /// <summary>What client/NuGet copies into Unity's plugin folder: its packages and all that those need, for netstandard2.1 as in Unity.</summary>
        private static IEnumerable<string> Packages()
        {
            var project = File.ReadAllText(Path.Combine(Repo, "client/NuGet/Game.Client.NuGet.csproj"));
            foreach (var name in NotCopied.Where(n => n.StartsWith("System.", StringComparison.Ordinal))) StringAssert.Contains("'%(Filename)' == '" + name + "'", project);
            var versions = XDocument.Parse(File.ReadAllText(Path.Combine(Repo, "client/Directory.Packages.props"))).Descendants("PackageVersion")
                .Concat(XDocument.Parse(File.ReadAllText(Path.Combine(Repo, "Directory.Packages.props"))).Descendants("PackageVersion"))
                .GroupBy(v => (string)v.Attribute("Include")!).ToDictionary(g => g.Key, g => (string)g.First().Attribute("Version")!);
            var next = new Queue<string>(XDocument.Parse(project).Descendants("PackageReference").Select(p => (string)p.Attribute("Include")!));
            using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo, "client/Dotnet/Logic/obj/project.assets.json")));
            var known = assets.RootElement.GetProperty("targets").EnumerateObject().First().Value.EnumerateObject().ToDictionary(p => p.Name.Split('/')[0], p => (Version: p.Name.Split('/')[1], p.Value));
            var done = new HashSet<string>();
            while (next.Count > 0)
            {
                var name = next.Dequeue();
                if (!done.Add(name) || NotCopied.Contains(name)) continue;
                yield return "nuget:" + name + "@" + (known.TryGetValue(name, out var package) ? package.Version : versions[name]);
                if (package.Version != null && package.Value.TryGetProperty("dependencies", out var needs))
                    foreach (var need in needs.EnumerateObject()) next.Enqueue(need.Name);
            }
        }

        /// <summary>Unity's own modules, com.unity.modules, are the engine: its makers say themselves what is in it.</summary>
        private static IEnumerable<string> UnityPackages()
        {
            using var file = JsonDocument.Parse(ClientFolder.Read("Packages/packages-lock.json"));
            foreach (var package in file.RootElement.GetProperty("dependencies").EnumerateObject())
            {
                if (package.Name.StartsWith("com.unity.modules.", StringComparison.Ordinal) || NotInTheApp.ContainsKey("unity:" + package.Name)) continue;
                yield return "unity:" + package.Name + "@" + package.Value.GetProperty("version").GetString()!.Split('#').Last();
            }
        }

        private static IEnumerable<string> Fonts() =>
            Directory.GetFiles(ClientFolder.Path + "/Assets", "*.*", SearchOption.AllDirectories).Where(f => Regex.IsMatch(f, @"\.(ttf|otf|ttc)$")).Select(f => "font:" + Path.GetFileName(f));
    }
}
