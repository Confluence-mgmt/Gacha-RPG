using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Game.App;
using Game.Boot;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using NUnit.Framework;

namespace Game.HandOver.Tests
{
    /// <summary>The file with the data of the player, from the tap to the end, with stand-ins for the phone's window and the server.</summary>
    public sealed class HandOverTests
    {
        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";
        private static readonly WindowSays[] Ends = { WindowSays.Kept, WindowSays.Cancelled, WindowSays.NoRoom, WindowSays.Failed };

        private PaperWindow _phone = null!;

        [SetUp]
        public void NewPhone() => _phone = new PaperWindow();

        [TearDown]
        public void RealPhoneAgain() => _phone.Dispose();

        // Criterion 1

        [Test]
        public void AskWaitHandOver()
        {
            using var menu = Page(out _);
            Assert.AreEqual("Get my data", menu.Part("Export").Text);
            menu.Hold = true;
            Assert.IsTrue(menu.Tap("Export"));
            menu.LetOneCome(); // it is made
            menu.LetOneCome(); // the first part
            menu.Pass(50);
            Assert.AreEqual("Loading part 2 of 3", menu.Part("Export/State").Text);
            Assert.AreEqual("off", menu.Part("Export").Tint);
            Assert.IsEmpty(_phone.Asked);
            Assert.IsFalse(Directory.Exists(_phone.Folder), "nothing lies there before it is whole");
            menu.Hold = false;
            menu.Pass(50);

            var (name, content) = _phone.Asked.Single();
            StringAssert.IsMatch(@"^my-data-\d{4}-\d\d-\d\d\.json$", name);
            Assert.AreEqual(MenuCalls.Whole, content);
            Assert.AreEqual(new[] { name }, _phone.There);
            Assert.AreEqual("Choose where to keep the file.", menu.Part("Export/State").Text);
            Assert.AreEqual("off", menu.Part("Export").Tint);
            menu.Tap("Export");
            _phone.Files.Tick();
            menu.Pass(500);
            Assert.AreEqual((1, 3), (_phone.Asked.Count, menu.Server.Calls.Count(c => c == "GetExportPart")), "one window at a time");

            _phone.Ends(WindowSays.Kept);
            menu.Pass(50);
            Assert.AreEqual("Saved where you chose.", menu.Part("Export/State").Text);
            Assert.IsNull(menu.Part("Export").Tint);
            menu.Tap("Export");
            menu.Pass(500);
            _phone.Ends(WindowSays.Cancelled);
            menu.Pass(50);
            Assert.AreEqual("Not saved. You can load it again.", menu.Part("Export/State").Text);
            Assert.IsFalse(menu.Has("Box"), "whoever cancels knows it");
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "ExportData"), "it is made once");
        }

        /// <summary>The window and the box about trouble belong to this page. They must not come up in a fight or over another page, whichever way it came.</summary>
        [Test]
        public void NoWindowOverAnotherPage([Values("back", "scene", "forward")] string way, [Values(false, true)] bool gone)
        {
            using var menu = Page(out var calls);
            menu.Hold = true;
            menu.Tap("Export");
            menu.LetOneCome();
            if (gone) calls.Export = null; // the server refuses the second part, and nobody here knows it yet
            menu.LetOneCome();
            if (way == "scene") menu.Desk.End();
            else if (way == "back") menu.Desk.Back();
            else Assert.IsTrue(menu.Tap("Delete"));
            menu.Hold = false;
            menu.Pass(1000);
            Assert.IsEmpty(_phone.Asked);
            Assert.IsFalse(Directory.Exists(_phone.Folder));
            Assert.Less(menu.Server.Calls.Count(c => c == "GetExportPart"), 3);
            Assert.IsNull(menu.Desk.PopUp, "nor a box");
            if (way != "forward") return;
            Assert.IsTrue(menu.Has("Now"), "the page about the deletion");
            menu.Desk.Back();
            menu.Pass(1000);
            menu.Tap("Export");
            menu.Pass(500);
            Assert.AreEqual(MenuCalls.Whole, _phone.Asked.Single().Content, "and on the way back it works");
        }

        // Criterion 2

        /// <summary>Also when the native part leaves the file where it is.</summary>
        [Test]
        public void NothingStays([Values(false, true)] bool forgets)
        {
            _phone.Forgets = forgets;
            foreach (var end in Ends)
            {
                var given = Give();
                Assert.AreEqual(1, _phone.There.Length);
                _phone.Files.Tick();
                Assert.AreEqual((1, false), (_phone.There.Length, given.IsCompleted), "as long as the window is open");
                _phone.Ends(end);
                Assert.AreEqual(end, Said(given));
                NothingIsThere(end.ToString());
            }

            // The account is deleted, or somebody else signs in, while the window is open.
            foreach (var next in new Guid?[] { null, Guid.NewGuid() })
            {
                _phone.Player = Guid.NewGuid();
                var given = Give();
                var closed = _phone.Closed;
                _phone.Player = next;
                _phone.Files.Tick();
                Assert.AreEqual(WindowSays.Cancelled, Said(given));
                Assert.AreEqual(closed + 1, _phone.Closed);
                NothingIsThere("for another player");

                // Or while it was loaded: it is not even written.
                var asked = _phone.Asked.Count;
                Assert.AreEqual(WindowSays.Cancelled, Said(_phone.Files.GiveAsync("a.json", new byte[1], Guid.NewGuid())));
                Assert.AreEqual(asked, _phone.Asked.Count);
                NothingIsThere("for another player");
            }

            // The phone has no such window.
            _phone.Trouble = new InvalidOperationException("none");
            Assert.AreEqual(WindowSays.Failed, Said(Give()));
            NothingIsThere("without a window");
            Assert.IsTrue(_phone.Reported.All(r => !r.Contains("mine")), "nothing of the file is in the log");
        }

        /// <summary>The next start, and a deletion. Boot takes the folder away before the note about the deletion may go (StartFlowTests).</summary>
        [Test]
        public void NothingStaysAtTheNextStart()
        {
            Give();
            _phone.Says = WindowSays.Nothing;
            _phone.Start();
            NothingIsThere("at the next start");

            Give();
            AccountPlaces.Add("HandOverTests", () => _phone.Folder);
            var places = AccountPlaces.All();
            AccountPlaces.Add("HandOverTests", () => "");
            CollectionAssert.Contains(places, _phone.Folder);
            CollectionAssert.DoesNotContain(AccountPlaces.All(), "");
            Assert.IsTrue(new PhoneNotes(null, _ => { }, places).ForgetAccount());
            NothingIsThere("after a deletion");
        }

        /// <summary>The player before chose a slow place, and it is still written there: that end must not take away the file of the next one, nor speak for it.</summary>
        [Test]
        public void ASlowPlaceOfThePlayerBefore()
        {
            var before = Give();
            _phone.Writes = true;
            _phone.Player = Guid.NewGuid();
            _phone.Files.Tick();
            Assert.AreEqual(WindowSays.Cancelled, Said(before));
            NothingIsThere("of the one before");
            Assert.AreEqual(WindowSays.Cancelled, Said(Give()), "not beside it");
            Assert.AreEqual(1, _phone.Asked.Count);
            NothingIsThere("of the next one");
            _phone.Ends(WindowSays.Kept);
            var mine = Give();
            Assert.AreEqual((2, 1, false), (_phone.Asked.Count, _phone.There.Length, mine.IsCompleted));
            _phone.Ends(WindowSays.Failed);
            Assert.AreEqual(WindowSays.Failed, Said(mine));
        }

        // Criterion 3

        /// <summary>Over the manifest, the settings, and what the native parts are allowed to say.</summary>
        [Test]
        public void NobodyElseReads()
        {
            var client = Path.Combine(PaperMenu.Repo, "client");
            var plugins = Path.Combine(client, "Assets/Plugins/HandOver");
            var library = Path.Combine(plugins, "HandOver.androidlib/src/main");

            // Android: one window that only this app can start, no provider that hands files out, and no permission.
            var manifest = XDocument.Load(Path.Combine(library, "AndroidManifest.xml")).Root!;
            Assert.AreEqual(new[] { "manifest", "application", "activity" }, manifest.DescendantsAndSelf().Select(e => e.Name.LocalName).ToArray());
            var window = manifest.Descendants("activity").Single();
            Assert.AreEqual("false", window.Attribute(Android + "exported")?.Value);
            Assert.IsNull(window.Attribute(Android + "process"), "in the process of the game, which asks it how it went");
            var java = Path.Combine(library, "java/" + window.Attribute(Android + "name")!.Value.Replace('.', '/') + ".java");
            var ofAndroid = Code(java);
            StringAssert.Contains("new File(context.getNoBackupFilesDir(), \"export\")", ofAndroid);
            StringAssert.Contains("Intent.ACTION_CREATE_DOCUMENT", ofAndroid);

            // Only "wt" empties a document that the player writes over, and only a document is taken for an answer.
            StringAssert.Contains("openFileDescriptor(to, \"wt\")", ofAndroid);
            Assert.AreEqual(1, Regex.Matches(ofAndroid, @"\.open\w*(Stream|Descriptor)\(").Count, "one way to write");
            StringAssert.Contains("if (!ContentResolver.SCHEME_CONTENT.equals(to.getScheme()))", ofAndroid);

            // iOS: Library/Caches, and the window for a place, not the share sheet, which has "Copy".
            var ofApple = Code(Path.Combine(plugins, "HandOver.mm"));
            StringAssert.Contains("NSSearchPathForDirectoriesInDomains(NSCachesDirectory, NSUserDomainMask", ofApple);
            StringAssert.Contains("initForExportingURLs:@[ url ]]", ofApple);

            // What could give it to others: the clipboard, sending it, or a public folder.
            foreach (var (who, code) in Directory.GetFiles(Path.Combine(client, "Assets/Game/HandOver"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Tests/"))
                .Append(Path.Combine(client, "Assets/Game/MenuPages/Logic/PersonalDataPage.cs")).Select(f => (Path.GetFileName(f), Code(f))).Append(("java", ofAndroid)).Append(("mm", ofApple)))
                StringAssert.DoesNotMatch(@"systemCopyBuffer|[Cc]lipboard|Pasteboard|UIActivityViewController|ACTION_SEND|FileProvider|getExternal|persistentDataPath|NSDocumentDirectory|Debug\.Log\(|\bLog\.|NSLog|System\.out", code, who);

            // Nothing in the project opens the folders of the app: no manifest but the four that are known, no change of the finished iOS project, no file of settings.
            var all = Directory.GetFiles(Path.Combine(client, "Assets"), "*", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')).Where(f => !f.Contains("/Tests/") && !f.Contains("/Plugins/NuGet/")).ToArray();
            var known = new[] { "GoogleSignIn.androidlib/build.gradle", "GoogleSignIn.androidlib/src/main/AndroidManifest.xml", "HandOver.androidlib/build.gradle", "HandOver.androidlib/src/main/AndroidManifest.xml", "PhoneFolder.androidlib/build.gradle", "PhoneFolder.androidlib/src/main/AndroidManifest.xml", "Touch.androidlib/build.gradle", "Touch.androidlib/src/main/AndroidManifest.xml" }; // SignInBuildTests, here, PhoneFolderTests, TouchRulesTests
            Assert.AreEqual(known, all.Where(f => Regex.IsMatch(f, @"(Manifest\.xml|\.plist|\.entitlements|\.gradle)$")).Select(f => Regex.Replace(f, ".*/(?=[^/]+\\.androidlib/)", "")).OrderBy(f => f, StringComparer.Ordinal).ToArray());
            foreach (var file in all.Where(f => Regex.IsMatch(f, @"\.(cs|mm|m|h|java|kt|xml)$")))
                StringAssert.DoesNotMatch("UIFileSharingEnabled|LSSupportsOpeningDocumentsInPlace|UISupportsDocumentBrowser|FileProvider|MANAGE_EXTERNAL_STORAGE", File.ReadAllText(file), file);
            var settings = File.ReadAllText(Path.Combine(client, "ProjectSettings/ProjectSettings.asset"));
            foreach (var line in new[] { "ForceSDCardPermission: 0", "useCustomMainManifest: 0", "useCustomLauncherManifest: 0" }) StringAssert.Contains("\n  " + line + "\n", settings.Replace("\r", ""));
        }

        // Criterion 4

        [Test]
        public void EndedInBetween()
        {
            // iOS, and Android when the player swept the game away: the window went with it.
            using var menu = Page(out _);
            menu.Tap("Export");
            menu.Pass(500);
            Assert.AreEqual(1, _phone.There.Length);
            _phone.Says = WindowSays.Nothing;
            _phone.Start();
            NothingIsThere("after the start");
            menu.ComeBack();
            Assert.AreEqual("Load it again", menu.Part("Export").Text, "the server still has it");
            menu.Tap("Export");
            menu.Pass(500);
            Assert.AreEqual((2, MenuCalls.Whole), (_phone.Asked.Count, _phone.Asked[1].Content));

            // Android took only the memory: its window lives on without Unity and writes the file. The start leaves it alone.
            _phone.Start();
            Assert.AreEqual(1, _phone.There.Length, "it is being written");
            Assert.IsTrue(_phone.Files.IsOpen);
            _phone.Files.Tick();
            Assert.AreEqual(1, _phone.There.Length, "whose it was is forgotten, so it is nobody else's fault");
            Assert.AreEqual(WindowSays.Cancelled, Said(Give()), "one at a time");
            Assert.AreEqual(1, _phone.There.Length);
            _phone.Ends(WindowSays.Kept);
            Assert.IsFalse(_phone.Files.IsOpen);
            NothingIsThere("after that one");

            // And the other way round: the game lives, the window does not say how it ended.
            var given = Give();
            _phone.Ends(WindowSays.Nothing);
            Assert.AreEqual(WindowSays.Cancelled, Said(given));
        }

        // Criterion 5

        [Test]
        public void SaysWhatIsTheMatter()
        {
            using var menu = Page(out var calls);
            // The place that the player chose is full, or takes nothing.
            Says(menu, WindowSays.NoRoom, "Make some room");
            Says(menu, WindowSays.Failed, "choose another place");

            // The phone itself is full: here nothing can be written into the folder.
            Directory.CreateDirectory(Path.GetDirectoryName(_phone.Folder)!);
            File.WriteAllText(_phone.Folder, "in the way");
            menu.Tap("Export");
            Box(menu, "Make some room");
            File.Delete(_phone.Folder);
            Assert.AreEqual(2, _phone.Asked.Count);

            menu.Server.Offline = true;
            menu.Tap("Export");
            Box(menu, PaperMenu.Words.Text(Menu.TextIds.OfflineBody));
            menu.Server.Offline = false;

            calls.Export = null;
            menu.Tap("Export");
            Box(menu, "not there any more");
            Assert.AreEqual("Get my data", menu.Part("Export").Text, "and another one can be made");
            Assert.AreEqual(2, _phone.Asked.Count);
            NothingIsThere("after trouble");
        }

        /// <summary>The words of the two native parts, read from them, so that none gets a meaning that it does not have.</summary>
        [Test]
        public void TheNativePartsSayWhatWeKnow()
        {
            var plugins = Path.Combine(PaperMenu.Repo, "client/Assets/Plugins/HandOver");
            var java = Code(Path.Combine(plugins, "HandOver.androidlib/src/main/java/com/game/handover/HandOverActivity.java"));
            foreach (var (name, meaning) in new[] { ("OPEN", WindowSays.Open), ("KEPT", WindowSays.Kept), ("CANCELLED", WindowSays.Cancelled), ("FULL", WindowSays.NoRoom), ("FAILED", WindowSays.Failed) })
                Assert.AreEqual(meaning, PhoneAnswers.FromAndroid(Regex.Match(java, name + " = \"(.+?)\"").Groups[1].Value), name);
            Assert.AreEqual(WindowSays.Nothing, PhoneAnswers.FromAndroid(Regex.Match(java, "String state = \"(.*?)\"").Groups[1].Value));
            Assert.AreEqual(WindowSays.Failed, PhoneAnswers.FromAndroid(null));

            var apple = Code(Path.Combine(plugins, "HandOver.mm"));
            foreach (var (name, meaning) in new[] { ("None", WindowSays.Nothing), ("Opened", WindowSays.Open), ("Kept", WindowSays.Kept), ("Cancelled", WindowSays.Cancelled), ("Failed", WindowSays.Failed) })
                Assert.AreEqual(meaning, PhoneAnswers.FromApple(int.Parse(Regex.Match(apple, "GameHandOver" + name + @" = (\d)").Groups[1].Value)), name);
            Assert.AreEqual(WindowSays.Failed, PhoneAnswers.FromApple(9));

            // Called by name from C#: a wrong one shows only on a phone.
            var csharp = Code(Path.Combine(PaperMenu.Repo, "client/Assets/Game/HandOver/Phone/AppleWindow.cs"));
            var called = Regex.Matches(csharp, @"static extern \w+ (\w+)\(").Select(m => m.Groups[1].Value).ToArray();
            Assert.AreEqual(4, called.Length);
            foreach (var name in called) StringAssert.IsMatch(@"\n[\w ]+[ *]" + name + @"\(", apple.Substring(apple.IndexOf("extern \"C\"", StringComparison.Ordinal)));
            foreach (Match call in Regex.Matches(Code(Path.Combine(PaperMenu.Repo, "client/Assets/Game/HandOver/Phone/AndroidWindow.cs")), "CallStatic(?:<string>)?\\(\"(\\w+)\""))
                StringAssert.IsMatch(@"public static (?:synchronized )?\w+ " + call.Groups[1].Value + @"\(", java);
        }

        private void Says(PaperMenu menu, WindowSays end, string words)
        {
            menu.Tap("Export");
            menu.Pass(500);
            _phone.Ends(end);
            Box(menu, words);
        }

        private static void Box(PaperMenu menu, string words)
        {
            menu.Pass(500);
            StringAssert.Contains(words, menu.Part("Box").Text2);
            menu.Tap("Close");
            menu.Pass(500);
            Assert.IsNull(menu.Part("Export").Tint, "the button goes on working");
        }

        private Task<WindowSays> Give() => _phone.Files.GiveAsync("my-data.json", System.Text.Encoding.UTF8.GetBytes("all that is mine"), _phone.Player);

        /// <summary>It is over now. A test that waited for it would hang when it is not.</summary>
        private static WindowSays Said(Task<WindowSays> given)
        {
            Assert.IsTrue(given.IsCompleted, "it is not over");
            return given.Result;
        }

        private void NothingIsThere(string when) => Assert.IsFalse(Directory.Exists(_phone.Folder), when);

        /// <summary>Without the comments: they name what is not used, and why.</summary>
        private static string Code(string file) => Regex.Replace(File.ReadAllText(file), @"/\*.*?\*/|(?<!:)//[^\n]*", "", RegexOptions.Singleline);

        private static PaperMenu Page(out MenuCalls calls)
        {
            var menu = new PaperMenu(MenuPagesPlaces.All().ToArray());
            calls = menu.Player.WithMenuPages();
            menu.Player.WithSocial();
            menu.Start();
            menu.Desk.Go(MenuPagesPlaces.PersonalData);
            menu.Pass(1000);
            return menu;
        }
    }
}
