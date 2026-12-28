using System;
using System.Collections.Generic;
using System.Linq;
using Game.ArenaScreens;
using Game.ArenaScreens.Tests;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.RaidScreens;
using Game.RaidScreens.Tests;
using Game.RoomScreens;
using Game.RoomScreens.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.PlayerNameScreen.Tests
{
    /// <summary>Ticket T-165: a player chooses a name, and every screen shows names as text and nothing else.</summary>
    public sealed class PlayerNameScreenTests
    {
        private const string Button = "PlayerName", Wide = "WWWWWWWWWWWW";

        /// <summary>The widest that the server lets in, the widest of plain letters, two that break at a space, and a usual one.</summary>
        private static readonly string[] Widest = { "ÆÆÆÆÆÆÆÆÆÆÆÆ", Wide, "WWWWWWWWWW W", "MMMMMMMMMMMM", "@Łucja Ăěőşż".Substring(1), "Moonwalker77" };

        private static PaperMenu Open(out NameCalls names, Glass? glass = null, MyNameReply? mine = null)
        {
            var menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, MenuPagesPlaces.All().Append(NamePopUp.Place()).ToArray());
            menu.Player.WithMenuPages();
            menu.Player.WithSocial();
            names = new NameCalls(menu.Player);
            if (mine != null) menu.Player.Name = mine;
            menu.Start();
            return menu;
        }

        private static void Tap(PaperMenu menu, params string[] ids)
        {
            foreach (var id in ids)
            {
                Assert.IsTrue(menu.Tap(id), id + " of " + string.Join(", ", menu.Ids));
                menu.Pass(1000);
            }
        }

        private static void Write(PaperMenu menu, PaperKeyboard keys, string text)
        {
            Tap(menu, "Field");
            keys.Type(text);
            menu.Pass(50);
        }

        private static MyNameReply Named(string name, string? refused = null, long next = 0) => new MyNameReply { Name = name, Tag = 4242, Refused = refused, NextChangeAtMs = next };

        private static string Words(string id, params (string, object?)[] with) => PaperMenu.Words.Text(id, with);

        [Test]
        public void ThePlateIsNeverEmpty()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open(out _);
            Assert.AreEqual("Player 999999", menu.Part("Top/Name").Text);
            Assert.AreEqual(State.Normal, menu.Part("Top/Name").State);
            menu.Desk.Go("Player");
            menu.Pass(1000);
            Assert.AreEqual("Player 999999", menu.Part("Name/Called").Text);
            Tap(menu, Button);
            Write(menu, keys, "Luna");
            Tap(menu, "Save");
            Assert.AreEqual("Luna", menu.Part("Top/Name").Text);
            Assert.AreEqual("Luna", menu.Part("Name/Called").Text);
            Assert.AreEqual("#999999", menu.Part("Name/Digits").Text, "two can have the same name");
            Assert.IsFalse(menu.Has("Box"));

            // Support took it away while the app was in the background.
            menu.Player.Name = new MyNameReply { Tag = 4242 };
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual("Player 004242", menu.Part("Top/Name").Text);
        }

        /// <summary>Before the first answer it is a shape that something will come into, as the numbers beside it.</summary>
        [Test]
        public void ThePlateWaitsLikeTheNumbers()
        {
            using var menu = new PaperMenu();
            menu.Player.Name = Named("Luna");
            var held = new List<System.Threading.Tasks.TaskCompletionSource<bool>>(); // one for each: of two that wait for the same, .NET sends one to another thread
            var slow = menu.Server.Slow;
            menu.Server.Slow = () =>
            {
                if (!menu.Server.Calls.Any(c => c.EndsWith("GetMyName", StringComparison.Ordinal))) return System.Threading.Tasks.Task.CompletedTask;
                held.Add(new System.Threading.Tasks.TaskCompletionSource<bool>());
                return held.Last().Task;
            };
            menu.Start();
            Assert.AreEqual(State.Loading, menu.Part("Top/Name").State);
            menu.Server.Slow = slow;
            foreach (var answer in held.ToArray()) answer.SetResult(true);
            menu.Pass(1000);
            Assert.AreEqual((State.Normal, "Luna"), (menu.Part("Top/Name").State, menu.Part("Top/Name").Text));
        }

        [Test]
        public void SaysTheRule()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open(out var names);
            var rules = PaperMenu.Config.PlayerNames!;
            var rule = Words("player_name.rule", ("most", rules.Name.MaxLetters), ("days", rules.ChangeDays));
            StringAssert.Contains("12 letters", rule);
            StringAssert.Contains("30 days", rule);
            menu.Desk.Go("Player");
            menu.Pass(1000);
            Assert.AreEqual(rule, menu.Part("Name/Rule").Text);
            Assert.AreEqual("Choose a name", menu.Part(Button).Text);
            Tap(menu, Button);
            Assert.AreEqual(rule, menu.Part("Box").Text2);
            Assert.AreEqual(("off", true), (menu.Part("Save").Tint, menu.Part("Save").Leads));
            Tap(menu, "Save");
            Assert.AreEqual((rules.Name.MaxLetters, TypingKind.Words), (keys.Most, keys.Kind), "nothing to save, so it leads to the field");
            keys.Type("Luna");
            menu.Pass(50);
            Assert.AreEqual(("Luna", "4 of 12 letters"), (menu.Part("Field").Text, menu.Part("Field").Text2));
            Tap(menu, "Save", Button);

            // The first one is free. After the second the day stands there, and the button says it too.
            Assert.AreEqual("Luna", menu.Part("Field").Text);
            Write(menu, keys, "Lunette");
            var day = DateTimeOffset.FromUnixTimeMilliseconds(menu.Server.TimeMs + NameCalls.Days30);
            var next = "Next change on " + day.Day + " " + Words("menu_pages.month." + day.Month) + " " + day.Year + ".";
            Tap(menu, "Save");
            CollectionAssert.AreEqual(new[] { "Luna", "Lunette" }, names.Sent);
            Assert.AreEqual(rule + "\n" + next, menu.Part("Name/Rule").Text);
            Assert.AreEqual("off", menu.Part(Button).Tint);
            Tap(menu, Button);
            Assert.IsFalse(menu.Has("Field"));
            Assert.AreEqual(rule + "\n" + next, menu.Part("Box").Text2);
        }

        /// <summary>On the last day the date alone would be wrong until the hour, so the hours stand there. Then it opens by itself.</summary>
        [Test]
        public void TheLastDaySaysTheHours()
        {
            using var menu = Open(out _, null, Named("Luna", PlayerNamesErrorCodes.TooSoon, 0));
            menu.Player.Name = Named("Luna", PlayerNamesErrorCodes.TooSoon, menu.Server.TimeMs + (long)menu.Time + 60_000 + 2 * 3_600_000);
            menu.Desk.Go("Player");
            menu.Pass(1000);
            StringAssert.Contains("Next change in 2 h.", menu.Part("Name/Rule").Text);
            menu.Player.Name = Named("Luna", PlayerNamesErrorCodes.TooSoon, menu.Server.TimeMs + (long)menu.Time + 5000);
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual("off", menu.Part(Button).Tint);
            menu.Pass(6000);
            Assert.IsNull(menu.Part(Button).Tint);
            StringAssert.DoesNotContain("Next", menu.Part("Name/Rule").Text);
            Tap(menu, Button);
            Assert.IsTrue(menu.Has("Field"));
        }

        /// <summary>The page got a block more: on every glass its last row still ends above Back, with and without a day.</summary>
        [Test]
        public void ThePlayerPageEndsAboveBack()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(out _, glass, Named("Luna", PlayerNamesErrorCodes.TooSoon, 1_900_000_000_000));
                menu.Desk.Go("Player");
                menu.Pass(1000);
                Assert.LessOrEqual(menu.Place("Has/Crystals").Bottom, menu.Place(MenuFrame.Back).Y, name);
                Assert.LessOrEqual(menu.Place("Name/Rule").Bottom, menu.Place("Name").Bottom - 12, name);
            }
        }

        private static IEnumerable<string> Codes() => typeof(PlayerNamesErrorCodes).GetFields().Select(f => (string)f.GetRawConstantValue()!);

        [TestCaseSource(nameof(Codes))]
        public void ARefusalKeepsTheWords(string code)
        {
            Assert.IsTrue(PaperMenu.Words.HasText("refused." + code), "no words for " + code);
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var keys = new PaperKeyboard();
                using var menu = Open(out var names, glass);
                menu.Desk.Go("Player");
                menu.Pass(1000);
                Tap(menu, Button);
                Write(menu, keys, "Bob 123456");
                names.Refuses = code;
                var (before, heard) = (Game.App.Cues.Listener, new List<Game.App.Cue>());
                Game.App.Cues.Listener = heard.Add;
                try { Tap(menu, "Save"); }
                finally { Game.App.Cues.Listener = before; }
                CollectionAssert.Contains(heard, Game.App.Cue.Refused);
                Assert.AreEqual("Bob 123456", menu.Part("Field").Text);
                Assert.AreEqual(Words("refused." + code), menu.Part("Wrong").Text);
                Assert.IsInstanceOf<NamePopUp>(menu.Desk.PopUp, "no second window over it");
                foreach (var p in menu.Pieces.Where(p => p.Kind == PieceKind.Word && (p.Id == "Wrong" || p.Id == "Box/Words"))) Assert.IsTrue(Letters.Fit(p, menu.Look), p.Id + " on " + name);

                // Something else is typed: what was wrong with the old one goes, and the new one is sent.
                names.Refuses = null;
                Write(menu, keys, "Bob");
                Assert.IsFalse(menu.Has("Wrong"));
                Tap(menu, "Save");
                Assert.AreEqual("Bob", menu.Part("Top/Name").Text);
            }
        }

        /// <summary>Without an answer too: Retry sends the same once more.</summary>
        [Test]
        public void NoAnswerKeepsTheWords()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open(out var names);
            menu.Desk.Go("Player");
            menu.Pass(1000);
            Tap(menu, Button);
            Write(menu, keys, "Luna");
            menu.Server.Offline = true;
            Tap(menu, "Save");
            menu.Pass(20_000);
            Assert.AreEqual("Luna", menu.Part("Field").Text);
            menu.Server.Offline = false;
            Tap(menu, "Yes");
            menu.Pass(3000);
            CollectionAssert.AreEqual(new[] { "Luna" }, names.Sent);
            Assert.AreEqual("Luna", menu.Part("Top/Name").Text);
        }

        /// <summary>Closed while the name was on its way: a no is told all the same, over the page.</summary>
        [Test]
        public void ARefusalAfterTheWindowIsTold()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open(out var names);
            menu.Desk.Go("Player");
            menu.Pass(1000);
            Tap(menu, Button);
            Write(menu, keys, "Admin");
            names.Refuses = PlayerNamesErrorCodes.NotPossible;
            menu.Hold = true;
            Assert.IsTrue(menu.Tap("Save"));
            Assert.IsTrue(menu.Tap("Close"));
            menu.Pass(300);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            Assert.AreEqual(Words("refused." + PlayerNamesErrorCodes.NotPossible), menu.Part("Box").Text2);
        }

        /// <summary>The day stands there as the server counts it, in UTC, wherever the phone is.</summary>
        [Test]
        public void TheDayIsThatOfTheServer()
        {
            var before = Environment.GetEnvironmentVariable("TZ");
            try
            {
                foreach (var zone in new[] { "Asia/Tokyo", "America/Los_Angeles" })
                {
                    Environment.SetEnvironmentVariable("TZ", zone); // what .NET goes by on Linux, where this runs without Unity
                    TimeZoneInfo.ClearCachedData();
                    foreach (var (time, day) in new[] { ("2027-01-31T23:30:00Z", "31 " + Words("menu_pages.month.1")), ("2027-02-01T00:30:00Z", "1 " + Words("menu_pages.month.2")) })
                    {
                        using var menu = Open(out _, null, Named("Luna", PlayerNamesErrorCodes.TooSoon, DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture).ToUnixTimeMilliseconds()));
                        menu.Desk.Go("Player");
                        menu.Pass(1000);
                        StringAssert.EndsWith("Next change on " + day + " 2027.", menu.Part("Name/Rule").Text, zone);
                    }
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("TZ", before);
                TimeZoneInfo.ClearCachedData();
            }
        }

        /// <summary>Two can have one name: the digits stand in the line below it, but not twice below a "Player 004242".</summary>
        [Test]
        public void TheDigitsStandInTheSecondLine()
        {
            Assert.AreEqual("Rank 9   #004242", PlayerNames.Line(PaperMenu.Words, "Rank 9", "Luna", 4242));
            Assert.AreEqual("Rank 9", PlayerNames.Line(PaperMenu.Words, "Rank 9", "", 4242));
            var seen = 0;
            Everywhere(PaperMenu.Glasses[0].Glass, "Luna", (page, menu) =>
            {
                foreach (var line in new[] { "Person/1", "Person/0", "Row/0" }.Where(menu.Has).Select(id => menu.Part(id)).Where(e => e.Text == "Luna"))
                {
                    seen++;
                    StringAssert.IsMatch(@"   #\d{6}$", line.Text2, page);
                }
                if (page == "arena-team") StringAssert.EndsWith("   #111111", menu.Part("Theirs/Power").Text);
            });
            Assert.Greater(seen, 6);
        }

        /// <summary>A name with all that steers, on every page there is: only its plain signs come out.</summary>
        [Test]
        public void ASteeringNameIsOnlyTextEverywhere()
        {
            const string Bad = "<b>\u202EA\u200B</b>";
            Everywhere(PaperMenu.Glasses[0].Glass, Bad, (page, menu) =>
            {
                var words = menu.Pieces.Where(p => p.Kind == PieceKind.Word).Select(p => p.Text).ToArray();
                Assert.IsTrue(words.Any(w => w.Replace("\n", "").Contains("<b>?A?</b>")), page);
                Assert.IsFalse(words.Any(w => w.IndexOfAny(new[] { '\u202E', '\u200B' }) >= 0), page);
            });
        }

        /// <summary>Broken into two lines between a letter and its accent, or in the middle of a sign, it would be another name.</summary>
        [Test]
        public void ALongNameBreaksBetweenSigns()
        {
            using var menu = new PaperMenu();
            Assert.AreEqual("ABCDE\u0301\nFGHIJ", PlayerNames.Broken(menu.Look, "ABCDE\u0301FGHIJ", 1, "small"));
            Assert.AreEqual("AAAA?", PlayerNames.Plain("AAAA\uD83D\uDE00"), "one sign, one question mark");
            Assert.AreEqual("AAAA?", PlayerNames.Plain("AAAA\uD83D\uDE00".Substring(0, 5)), "half a sign");
        }

        /// <summary>Another phone changed it a moment ago: the window says the day, and the words stay.</summary>
        [Test]
        public void AnotherPhoneWasFaster()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open(out var names, null, Named("Luna"));
            menu.Desk.Go("Player");
            menu.Pass(1000);
            Tap(menu, Button);
            Write(menu, keys, "Mira");
            names.Refuses = PlayerNamesErrorCodes.TooSoon;
            menu.Player.Name = Named("Stella", PlayerNamesErrorCodes.TooSoon, menu.Server.TimeMs + NameCalls.Days30);
            Tap(menu, "Save");
            Assert.AreEqual("Mira", menu.Part("Field").Text);
            StringAssert.Contains("Next change on", menu.Part("Box").Text2);
            Assert.AreEqual("Stella", menu.Part("Top/Name").Text);
        }

        /// <summary>Beside its own codes the server refuses for these reasons (PlayerNameService). Each has words, and a tap on the button says them.</summary>
        [TestCase(PrivacyErrorCodes.Closed)]
        [TestCase(PrivacyErrorCodes.CountryClosed)]
        [TestCase(PrivacyErrorCodes.AccountLeaves)]
        [TestCase(PrivacyErrorCodes.NotForThisAccount)]
        [TestCase(SwitchesErrorCodes.Off)]
        [TestCase(SwitchesErrorCodes.Maintenance)]
        public void EveryOtherReasonIsTold(string code)
        {
            if (code == PrivacyErrorCodes.NotForThisAccount)
            {
                Assert.IsTrue(PaperMenu.Words.HasText("refused." + code)); // ChildrenSeeNoField: there is no button
                return;
            }
            using var menu = Open(out _, null, Named("", code));
            var off = new SwitchedOff { Kind = SwitchKinds.Feature, Name = "PlayerNames", Text = "We are repairing the names." };
            if (code == SwitchesErrorCodes.Off) menu.Player.Off.Add(off);
            if (code == SwitchesErrorCodes.Maintenance) menu.Player.Maintenance = off;
            menu.Desk.Refresh();
            menu.Desk.Go("Player");
            menu.Pass(1000);
            Assert.AreEqual("off", menu.Part(Button).Tint);
            Tap(menu, Button);
            Assert.IsFalse(menu.Has("Field"));
            var switches = code == SwitchesErrorCodes.Off || code == SwitchesErrorCodes.Maintenance;
            StringAssert.Contains(switches ? off.Text : Words("refused." + code), menu.Part("Box").Text2);
        }

        [Test]
        public void ChildrenSeeNoField()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open(out var names, null, Named("", PrivacyErrorCodes.NotForThisAccount));
            menu.Desk.Go("Player");
            menu.Pass(1000);
            Assert.AreEqual("Player 004242", menu.Part("Name/Called").Text);
            Assert.IsFalse(menu.Has(Button) || menu.Has("Name/Rule"));

            // Whose birthday support has put right while the window was open: the field goes too.
            menu.Player.Name = Named("");
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(1000);
            Tap(menu, Button);
            Write(menu, keys, "Luna");
            names.Refuses = PrivacyErrorCodes.NotForThisAccount;
            menu.Player.Name = Named("", PrivacyErrorCodes.NotForThisAccount);
            Tap(menu, "Save");
            Assert.IsFalse(menu.Has("Field"));
            Tap(menu, "Close");
            Assert.IsFalse(menu.Has(Button) || menu.Has("Name/Rule"));
        }

        /// <summary>Whoever just began, at home and through the tabs: nothing opens by itself.</summary>
        [Test]
        public void NobodyIsAskedForAName()
        {
            using var menu = Open(out var names);
            foreach (var tab in new[] { "Menu", "Home" })
            {
                Tap(menu, "Tabs/" + tab);
                Assert.IsNull(menu.Desk.PopUp);
            }
            menu.Pass(60_000);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.IsEmpty(names.Sent);
        }

        private static readonly string[] Steering = { "<b>Bob</b>", "</color>", "<size=9>", "{tag}", "A\u202EB", "A\u200BB", "مريم", "\uD83D\uDE00", "\uD83D\uDE00".Substring(1), "A\nB", "\\u202E", "A" + (char)0xFFFF + "B" };

        /// <summary>By number: Unity writes the names of tests into a file, and that cannot hold half a sign.</summary>
        private static IEnumerable<int> SteeringNumbers() => Enumerable.Range(0, Steering.Length);

        /// <summary>In the own field, in the bar, in a row, in a title and in a sentence. ToolkitSurface draws words without rich text: UnityDrawsNoMarkup.</summary>
        [TestCaseSource(nameof(SteeringNumbers))]
        public void ANameIsOnlyText(int number)
        {
            var name = Steering[number];
            using var keys = new PaperKeyboard();
            using var menu = Open(out _, null, Named(name));
            var plain = PlayerNames.Plain(name);
            Assert.IsNotEmpty(plain);
            foreach (var sign in plain) Assert.IsTrue(Letters.Has(sign, menu.Look.Role("body")) && Letters.Has(sign, menu.Look.Role("number")), "nobody can see a sign of " + plain);
            if (name.All(c => c >= ' ' && c <= '~')) Assert.AreEqual(name, plain, "letter by letter");
            Assert.AreEqual(plain, menu.Part("Top/Name").Text);
            menu.Desk.Go("Player");
            menu.Pass(1000);
            Assert.AreEqual(plain, menu.Part("Name/Called").Text);
            Tap(menu, Button);
            Write(menu, keys, name);
            Assert.AreEqual(plain, menu.Part("Field").Text);
            Tap(menu, "Close");
            Assert.AreEqual(plain + " #004242", PlayerNames.Full(PaperMenu.Words, name, 4242));
        }

        /// <summary>What Unity draws is not run here, so the two places where it makes letters are read: an Element has no other way to words.</summary>
        [Test]
        public void UnityDrawsNoMarkup()
        {
            var kit = System.IO.Path.Combine(PaperMenu.Repo, "client/Assets/Game/UiKit");
            StringAssert.Contains("enableRichText = false", System.IO.File.ReadAllText(System.IO.Path.Combine(kit, "ToolkitSurface.cs")));
            StringAssert.Contains("text.richText = false", System.IO.File.ReadAllText(System.IO.Path.Combine(kit, "KitArt.cs")));
        }

        /// <summary>Every sign there is: what comes out has a picture in both fonts for words, and what they have stays as it is, but for signs that nobody sees.</summary>
        [Test]
        public void EverySignCanBeSeen()
        {
            var look = PaperLook();
            for (var i = 0; i <= char.MaxValue; i++)
                foreach (var sign in PlayerNames.Plain("a" + (char)i))
                    foreach (var role in new[] { "body", "number" })
                        Assert.IsTrue(Letters.Has(sign, look.Role(role)), i.ToString("X4") + " in " + role);
            Assert.AreEqual("Łucja Ăěőşż", PlayerNames.Plain("Łucja Ăěőşż"));
            Assert.AreEqual("Diyaa", PlayerNames.Plain("Ḍiyaa"), "a letter without a picture loses its accent");
        }

        /// <summary>
        /// Everywhere a name stands, on all glasses: inside its place, with the 6 of 100 more that Unity needs, and over no other words and no
        /// button.
        /// </summary>
        [Test]
        public void TheWidestNameFits()
        {
            foreach (var (glassName, glass) in PaperMenu.Glasses)
                foreach (var name in Widest)
                {
                    var seen = new Dictionary<string, int>();
                    Everywhere(glass, name, (page, menu) => seen[page] = Stands(menu, name, page + " with " + name + " on " + glassName));
                    CollectionAssert.IsEmpty(seen.Where(s => s.Value == 0).Select(s => s.Key), name + " is nowhere on these");
                }
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (glassName, glass) in PaperMenu.Glasses)
            {
                Everywhere(glass, Wide, (page, menu) => menu.WritePieces("Name-" + page + "-wide", glassName));
                Everywhere(glass, "Luna", (page, menu) => menu.WritePieces("Name-" + page, glassName));
                using var keys = new PaperKeyboard();
                void Write(string page, string name, string? typed, MyNameReply mine, string? refuses = null)
                {
                    using var menu = Open(out var names, glass, mine);
                    menu.Desk.Go("Player");
                    menu.Pass(1000);
                    if (typed != null)
                    {
                        Tap(menu, Button);
                        if (typed != "") PlayerNameScreenTests.Write(menu, keys, typed);
                        names.Refuses = refuses;
                        if (refuses != null) Tap(menu, "Save");
                    }
                    menu.WritePieces("Name-" + page, glassName);
                }
                Write("own-none", "", null, Named(""));
                Write("own-child", "", null, Named("", PrivacyErrorCodes.NotForThisAccount));
                Write("own-waits", "", null, Named("Luna", PlayerNamesErrorCodes.TooSoon, 1_900_000_000_000));
                Write("field-empty", "", "", Named(""));
                Write("field-signs", "", "<b></color>", Named(""), PlayerNamesErrorCodes.BadSign);
                Write("field-right-to-left", "", "مريم سارة", Named(""), PlayerNamesErrorCodes.BadSign);
                Write("field-accents", "", "Łucja Ăěőşż", Named(""));
                Write("field-digits", "", "Bob 123456", Named(""), PlayerNamesErrorCodes.TooManyDigits);
                Write("field-not-possible", "", "Admin", Named(""), PlayerNamesErrorCodes.NotPossible);
            }
        }

        /// <summary>The letter after support took a name away says so, for a player and for a guild: the server gives both the same reason.</summary>
        [Test]
        public void TheGiftSaysThatANameIsGone()
        {
            foreach (var (glassName, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, HomePlaces.All());
                menu.Player.Mail.Insert(0, menu.Player.Letter(20, "Admin.NameReset", ("gold", 1)));
                menu.Start();
                menu.Desk.Go("Gifts");
                menu.Pass(1000);
                Assert.AreEqual(Words("home.gift.admin_namereset"), menu.Part("Reason/20").Text);
                Assert.AreNotEqual(Words("home.gift.admin"), menu.Part("Reason/20").Text);
                var piece = menu.Pieces.Single(p => p.Id == "Reason/20");
                Assert.LessOrEqual(Letters.Width(piece.Text, menu.Look.Role(piece.Role)) * 1.06f, piece.Box.Width);
                menu.WritePieces("Name-gift", glassName);
            }
        }

        /// <summary>Every page and window with a name on it. Everybody is called the same: also those beside each other must fit.</summary>
        private static void Everywhere(Glass glass, string name, Action<string, PaperMenu> look)
        {
            using (var keys = new PaperKeyboard())
            using (var menu = new PaperMenu(glass, MenuPagesPlaces.All().Append(NamePopUp.Place()).ToArray()))
            {
                menu.Player.WithMenuPages();
                var social = menu.Player.WithSocial();
                _ = new NameCalls(menu.Player);
                menu.Player.Name = Named(name);
                var now = menu.Server.TimeMs;
                foreach (var f in social.Friends.Friends) f.Name = name;
                foreach (var f in social.Friends.Waiting) f.Name = name;
                foreach (var f in social.Friends.Met) f.Name = name;
                social.Friends.Sent = new[] { new SentInfo { Id = Guid.NewGuid(), Name = name, Tag = 333_333, EndsAtMs = now + 86_400_000 * 7 } };
                social.Friends.Blocked = new[] { new BlockedInfo { Id = Guid.NewGuid(), Name = name, Tag = 444_444, AtMs = now } };
                var (officer, member) = (SocialCalls.Member(555_555, GuildPlace.Officer), SocialCalls.Member(4242, GuildPlace.Member));
                (officer.Name, member.Name) = (name, name);
                social.In(SocialCalls.Guild("Night Lanterns", false, 3), GuildPlace.Leader, officer, member);
                social.Mine!.Asking = new[] { new GuildAskingInfo { Id = Guid.NewGuid(), Name = name, Tag = 777_777, Rank = 20 } };
                social.Mine!.Invited = new[] { new GuildInvitedInfo { Id = Guid.NewGuid(), Name = name, Tag = 888_888, EndsAtMs = now + 86_400_000 * 7 } };
                menu.Start();
                void Show(string page, string place, params string[] taps)
                {
                    menu.Desk.Go(place);
                    menu.Pass(1000);
                    Tap(menu, taps);
                    look(page, menu);
                    while (menu.Desk.PopUp != null && menu.Tap("Close")) menu.Pass(500);
                    menu.Desk.Go(MenuFrame.Home);
                    menu.Pass(1000);
                }
                Show("home", MenuFrame.Home);
                Show("own", "Player");
                Show("field", "Player", Button);
                Show("friends", "Friends");
                Show("friend", "Friends", "Person/0");
                Show("friend-ends", "Friends", "Person/0", "Unfriend");
                Show("friend-block", "Friends", "Person/0", "Block");
                Show("friends-waiting", "Friends", "Lists/waiting");
                Show("friends-sent", "Friends", "Lists/sent");
                Show("friends-met", "Friends", "Lists/met");
                Show("friends-blocked", "Friends", "Lists/blocked");
                Show("friends-now", "Friends", "Lists/waiting", "Person/0");
                Show("guild", "Guild");
                Show("guild-member", "Guild", "Person/2");
                Show("guild-hand-over", "Guild", "Person/2", "HandOver");
                Show("guild-asking", "Guild", "Lists/asking");
                Show("guild-invited", "Guild", "Lists/invited");
            }
            Rooms(glass, name, look);
            Raid(glass, name, look);
            Arena(glass, name, look);
        }

        private static void Rooms(Glass glass, string name, Action<string, PaperMenu> look)
        {
            using var menu = new PaperMenu(glass, RoomPlaces.All().Concat(QuestPlaces.All()).ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            menu.Player.Name = Named(name);
            using var rooms = new FakeRooms(menu.Player, PaperMenu.Config);
            menu.Start();
            System.Threading.SynchronizationContext.SetSynchronizationContext(new InTurn()); // the menu puts the one from before back
            void Pass(float milliseconds)
            {
                for (var left = milliseconds; left > .01f; left -= 50)
                {
                    rooms.Pass(Math.Min(50, left));
                    menu.Pass(Math.Min(50, left));
                }
            }
            rooms.Friend(222_222).Name = name;
            menu.Desk.Go(RoomPlaces.Join);
            Pass(1000);
            look("room-join", menu);
            menu.Desk.Go(MenuFrame.Home);
            Pass(1000);
            menu.Desk.Go(RoomPlaces.Room, QuestCalls.Giant);
            Pass(1000);
            Tap(menu, "Kind/friends");
            Pass(500);
            var room = rooms.Mine!;
            foreach (var tag in new[] { 222_222, 333_333, 444_444 }) room.Sit(tag);
            foreach (var seat in room.Seats) seat.Name = name;
            room.Ready(room.Seats[1], true);
            foreach (var seat in room.Seats.Skip(1)) room.Say(seat, seat.Number == 1 ? 0 : 12);
            Pass(500);
            look("room", menu);
            foreach (var seat in room.Seats.Where(s => !s.IsPlayer)) room.Ready(seat, true);
            Pass(5000);
            Assert.IsTrue(menu.Tap(MenuFrame.Main));
            Pass(4500);
            Assert.AreEqual(RoomStage.Fighting, room.Stage);
            room.End(RoomOutcome.Won, new RoomReward
            {
                Outcome = RoomOutcome.Won,
                First = new FirstBattleInfo { People = Enumerable.Range(1, 3).Select(i => new MetInfo { Id = Guid.NewGuid(), Name = name, Tag = 111_111 * i, IsFriend = i == 2 }).ToArray() },
            });
            Pass(1000);
            Assert.AreEqual(PlayerNames.Plain(name), menu.Part("Met/0/Name").Text);
            look("room-result", menu);
        }

        /// <summary>As in RoomScreenTests: whoever waits goes on here and at once.</summary>
        private sealed class InTurn : System.Threading.SynchronizationContext
        {
            public override void Post(System.Threading.SendOrPostCallback d, object? state) => d(state);
        }

        private static void Raid(Glass glass, string name, Action<string, PaperMenu> look)
        {
            using var menu = new PaperMenu(glass, RoomPlaces.All().Concat(QuestPlaces.All()).Append(RaidPlaces.Raid()).ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            var raid = new RaidCalls(menu.Player, PaperMenu.Config);
            using var rooms = new FakeRooms(menu.Player, PaperMenu.Config);
            menu.Player.Name = Named(name);
            foreach (var place in raid.Damage.Top.Concat(raid.Wins.Top).Where(p => p.Tag != 0)) place.Name = name;
            menu.Start();
            menu.Desk.Go(RaidPlaces.Id);
            menu.Pass(1000);
            Tap(menu, "By/damage");
            look("raid", menu);
        }

        private static void Arena(Glass glass, string name, Action<string, PaperMenu> look)
        {
            using var app = new ArenaApp(glass);
            var menu = app.Menu;
            menu.Player.Name = Named(name);
            menu.Desk.Player.Take(menu.Player.Name);
            for (var i = 0; i < 3; i++) (app.Arena.Info.Opponents[i].Name, app.Arena.Info.Opponents[i].Tag) = (i == 2 ? "" : name, 111_111 * (i + 1));
            app.Go();
            Assert.AreEqual((PlayerNames.Plain(name), "Player 333333", Words("arena.opponent"), Words("arena.house")),
                (menu.Part("Row/0/Name").Text, menu.Part("Row/2/Name").Text, menu.Part("Row/3/Name").Text, menu.Part("Row/4/Name").Text));
            look("arena", menu);
            foreach (var i in new[] { 0, 3, 40 }) (app.Ranking.Now[i].Name, app.Ranking.Now[i].IsHidden) = (name, false);
            app.Tap("Ranking");
            Assert.AreEqual((PlayerNames.Plain(name), PlayerNames.Plain(name), PlayerNames.Plain(name)), (menu.Part("First/0/Name").Text!.Replace("\n", ""), menu.Part("Name/0").Text, menu.Part("Near/0/Alone").Text));
            look("arena-ranking", menu);
            app.Tap("Near/Open");
            look("arena-ranking-near", menu);
            app.Tap("Close");
            app.Tap(MenuFrame.Back);
            app.Tap("Row/0");
            look("arena-team", menu);
            app.Tap(MenuFrame.Main);
            look("arena-entrance", menu);
            menu.Pass(EntrancePopUp.StandsMs);
            app.Scene();
            app.ToTheEnd();
            look("arena-end", menu);
        }

        /// <returns>How often it stands there.</returns>
        private static int Stands(PaperMenu menu, string name, string where)
        {
            var front = menu.Pieces.ToList();
            var over = front.FindLastIndex(p => p.Id == "Shade"); // of the window in front
            var all = front.Skip(over + 1).Where(p => !p.Id.StartsWith("Top/", StringComparison.Ordinal)).ToArray();
            var known = PlayerNames.Plain(name);
            var words = (over < 0 ? front.ToArray() : all).Where(p => p.Kind == PieceKind.Word).ToArray();
            var named = words.Where(p => p.Text.Replace("\n", "").Contains(known)).ToArray();
            foreach (var p in named)
            {
                Assert.AreNotEqual("Grenze-800", menu.Look.Role(p.Role).FontFile, p.Id + " has a font without these letters, " + where);
                var ink = Ink(p, menu.Look);
                Assert.IsTrue(ink.X >= p.Box.X - 1 && ink.Right <= p.Box.Right + 1 && ink.Y >= p.Box.Y - 1 && ink.Bottom <= p.Box.Bottom + 1, p.Id + " does not fit: " + ink.Width + " x " + ink.Height + " in " + p.Box.Width + " x " + p.Box.Height + ", " + where);
                foreach (var other in words.Where(o => o != p && o.Text != "" && Together(p, o))) Assert.IsFalse(Lies(ink, Ink(other, menu.Look)), p.Id + " and " + other.Id + ", " + where);
                foreach (var other in all.Where(o => Together(p, o) && o.Part != null && o.Part.EndsWith("-button", StringComparison.Ordinal))) Assert.IsFalse(Lies(ink, other.Box), p.Id + " and " + other.Id + ", " + where);
                foreach (var other in all.Where(o => Together(p, o) && o.Kind == PieceKind.Picture && (o.Picture.StartsWith("icon_", StringComparison.Ordinal) || o.Picture.StartsWith("face", StringComparison.Ordinal)))) Assert.IsFalse(Lies(ink, other.Box.Grown(-other.Box.Width * .1f)), p.Id + " and " + other.Id + ", " + where);
            }
            return named.Length;
        }

        /// <summary>A list moves on below what stands still.</summary>
        private static bool Together(Piece a, Piece b) => (a.Window == null) == (b.Window == null);

        private static bool Lies(Box a, Box b) => a.X < b.Right - 1 && b.X < a.Right - 1 && a.Y < b.Bottom - 1 && b.Y < a.Bottom - 1;

        /// <summary>Where the letters of a word are at most: from the top of a capital to the foot of a g.</summary>
        private static Box Ink(Piece p, Look look)
        {
            var role = look.Role(p.Role);
            float Width(string s) => Letters.Width(s, role) * 1.06f;
            var lines = p.Lines ? Wrap.Lines(p.Text, p.Box.Width, Width) : new[] { p.Text };
            var wide = lines.Max(Width);
            var high = p.Lines ? lines.Count * role.Size * Wrap.Lead : role.Size;
            var x = p.Align == "left" ? p.Box.X : p.Align == "right" ? p.Box.Right - wide : p.Box.MiddleX - wide / 2;
            return new Box(x, p.Lines ? p.Box.Y : p.Box.MiddleY - high / 2, wide, high);
        }

        private static Look PaperLook()
        {
            using var menu = new PaperMenu();
            return menu.Look;
        }
    }
}
