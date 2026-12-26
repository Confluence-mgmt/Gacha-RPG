using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.App;
using Game.Comfort;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.ShopScreens.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.MenuPages.Tests
{
    public sealed class MenuPageTests
    {
        private string _folder = "";
        private ComfortSettings _settings = null!;
        private Func<ComfortSettings>? _before;

        [SetUp]
        public void OwnSettings()
        {
            _folder = Path.Combine(Path.GetTempPath(), "options-" + Guid.NewGuid().ToString("N"));
            _settings = new ComfortSettings(Path.Combine(_folder, "comfort.json"), _ => { });
            _before = OptionsPage.Settings;
            OptionsPage.Settings = () => _settings;
        }

        [TearDown]
        public void RealSettings()
        {
            OptionsPage.Settings = _before;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static PaperMenu Open(out MenuCalls calls, out SocialCalls social, string? place = null, Action<MenuCalls>? before = null)
        {
            var menu = new PaperMenu(MenuPagesPlaces.All().ToArray());
            calls = menu.Player.WithMenuPages();
            social = menu.Player.WithSocial();
            before?.Invoke(calls);
            menu.Start();
            Assert.IsTrue(menu.Tap("Tabs/Menu"));
            menu.Pass(1000);
            if (place == null) return menu;
            Assert.IsTrue(menu.Tap("Column/" + place), place);
            menu.Pass(1000);
            return menu;
        }

        /// <summary>Each button of the column leads to its page, and what we do not have yet has none.</summary>
        [Test]
        public void Every()
        {
            using var menu = Open(out _, out _);
            Assert.IsFalse(menu.Has("Back"));
            foreach (var none in new[] { "Help", "Linking", "GiftCode" }) Assert.IsFalse(menu.Has("Column/" + none), none);
            var first = menu.Place("Column/Player");
            Assert.AreEqual(first.Y + 380, menu.Place("Column/Options").Y, .01f, "the room of help stays free");
            foreach (var (id, title, part) in new[]
            {
                ("Player", "Player", "Rank"), ("Friends", "Friends", "Mine"), ("Options", "Options", "Volume/music"), ("AutoSell", "Auto sell", "Sell/3"),
                ("LoginRewards", "Login rewards", "Day/login_new/0"), ("Support", "Support", "Number/Words"), ("PersonalData", "Personal data", "Delete"),
            })
            {
                Assert.IsTrue(menu.Tap("Column/" + id), id);
                menu.Pass(1000);
                Assert.AreEqual(title, menu.Part("Title").Text);
                Assert.IsTrue(menu.Has(part), id + " has no " + part);
                Assert.IsTrue(menu.Tap("Back"), id);
                menu.Pass(1000);
                Assert.IsTrue(menu.Has("Column/" + id), "back from " + id);
            }
        }

        [Test]
        public void Options()
        {
            using var menu = Open(out _, out _, "Options");
            Assert.AreEqual(1, menu.Part("Volume/music").Value, .001f);
            _settings.MusicVolume = 40;
            menu.Tap("Switch/shake");
            menu.Pass(50);
            Assert.AreEqual("40", menu.Part("Now/music").Text);
            Assert.IsTrue(_settings.ReducedShake);
            Assert.IsTrue(menu.Part("Switch/shake").On);
            menu.Tap("Letters/Large");
            menu.Pass(50);
            Assert.AreEqual(TextSize.Large, _settings.TextSize);
            Assert.AreEqual(State.Selected, menu.Part("Letters/Large").State);
            Assert.AreEqual(State.Normal, menu.Part("Letters/Normal").State);
        }

        /// <summary>Turning it on is asked, because nothing brings a sold piece back. The switch says only what the server says.</summary>
        [Test]
        public void AutoSell()
        {
            using var menu = Open(out var calls, out _, "AutoSell");
            Assert.AreEqual("1,200 gold each", menu.Part("Gold/4").Text);
            menu.Tap("Sell/4");
            menu.Pass(1000);
            Assert.IsFalse(calls.Auto.FourStars);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsFalse(menu.Part("Sell/4").On);
            menu.Tap("Sell/4");
            menu.Pass(1000);
            menu.Tap("Sure");
            menu.Pass(500);
            Assert.IsTrue(calls.Auto.FourStars);
            Assert.IsFalse(calls.Auto.ThreeStars);
            Assert.IsTrue(menu.Part("Sell/4").On);
            menu.Tap("Sell/3");
            menu.Pass(1000);
            menu.Tap("Sure");
            menu.Pass(500);
            menu.Tap("Sell/4");
            menu.Pass(500);
            Assert.IsTrue(calls.Auto.ThreeStars);
            Assert.IsFalse(calls.Auto.FourStars, "off needs no question");
        }

        [Test]
        public void LoginRewards()
        {
            using var menu = Open(out var calls, out _, "LoginRewards");
            Assert.AreEqual("!", menu.Part("Tabs/Menu").Mark);
            Assert.AreEqual(State.Selected, menu.Part("Day/login_new/2").State);
            Assert.AreEqual("icon_check", menu.Part("Day/login_new/1/Sign").Art);
            menu.Tap("Main");
            menu.Tap("Main");
            menu.Pass(2000);
            Assert.AreEqual(1460 + 30, menu.Desk.Player.Crystals);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "ClaimLogin"));
            Assert.IsNull(menu.Part("Tabs/Menu").Mark);
            Assert.AreEqual("Next one in 3 h", menu.Part("Next").Text);
            Assert.AreEqual("off", menu.Part("Main").Tint);

            // The next one comes while the page stands.
            calls.Login.CanClaim = true;
            menu.Server.Arrived.Clear();
            menu.Player.DayEndsAtMs = menu.Server.TimeMs + 900_000_000;
            while (menu.Desk.Now.ToUnixTimeMilliseconds() < calls.Login.NextAtMs) menu.Pass(600_000);
            menu.Pass(100);
            Assert.IsNull(menu.Part("Main").Tint);
        }

        [Test]
        public void SupportShowsOnlyTheOwnNumber()
        {
            var copied = "";
            var before = SupportPage.Copy;
            SupportPage.Copy = words => copied = words;
            try
            {
                using var menu = Open(out _, out _, "Support");
                Assert.IsTrue(Guid.TryParse(menu.Part("Number/Words").Text, out _));
                menu.Tap("Copy");
                menu.Pass(50);
                Assert.AreEqual(menu.Part("Number/Words").Text, copied);
                Assert.AreEqual("Copied", menu.Part("Copy").Text);
            }
            finally { SupportPage.Copy = before; }
        }

        /// <summary>The month of birth, the own data as a file, and deleting: each as the server asks for it.</summary>
        [Test]
        public void Privacy()
        {
            Age();
            Export();
            DeletionLater();
        }

        private static void Age()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open(out var calls, out _, "Player", c => c.AgeAnswered = false);
            Assert.AreEqual("!", menu.Part("Age").Mark);
            menu.Tap("Age");
            menu.Pass(300);
            Assert.IsFalse(Enumerable.Range(1, 12).Any(m => menu.Part("Month/" + m).State == State.Selected), "it starts empty");
            Assert.AreEqual("Tap to type the year", menu.Part("Year").Text);
            Assert.AreEqual("off", menu.Part("Next").Tint);
            menu.Tap("Next");
            menu.Pass(50);
            Assert.IsFalse(menu.Has("Send"));
            menu.Tap("Month/5");
            menu.Tap("Year");
            Assert.AreEqual(TypingKind.Number, keys.Kind);
            keys.Type("2050");
            menu.Pass(50);
            menu.Tap("Next");
            menu.Pass(300);
            Assert.AreEqual("May 2050", menu.Part("Chosen").Text, "both once more");
            Assert.IsNull(calls.Answered);
            menu.Tap("Send");
            menu.Pass(500);
            Assert.AreEqual(PaperMenu.Words.Text("refused.privacy_not_born_yet"), menu.Part("Box").Text2);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("2050", menu.Part("Year").Text, "a mistake is put right, not typed anew");
            menu.Tap("Year");
            keys.Type("1998");
            menu.Pass(50);
            menu.Tap("Next");
            menu.Pass(300);
            menu.Tap("Send");
            menu.Pass(500);
            Assert.AreEqual((5, 1998), (calls.Answered!.Month, calls.Answered.Year));
            Assert.IsTrue(calls.Answered.Salt.Any(b => b != 0));
            Assert.IsNull(calls.Answered.PhoneSays);
            Assert.IsFalse(menu.Has("Send"));
            Assert.IsFalse(menu.Has("Age"), "it is asked once");
        }

        private static void Export()
        {
            var before = PersonalDataPage.Save;
            byte[]? saved = null;
            PersonalDataPage.Save = (name, content) =>
            {
                saved = content;
                return name;
            };
            try
            {
                using var menu = Open(out _, out _, "PersonalData");
                Assert.AreEqual("Make the file", menu.Part("Export").Text);
                menu.Tap("Export");
                menu.Pass(500);
                Assert.AreEqual(MenuCalls.Whole, System.Text.Encoding.UTF8.GetString(saved!), "all parts in their order");
                StringAssert.StartsWith("Saved on this phone", menu.Part("Export/State").Text);
                Assert.AreEqual("Load it again", menu.Part("Export").Text);
                menu.Tap("Export");
                menu.Pass(500);
                Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "ExportData"));
                Assert.AreEqual(6, menu.Server.Calls.Count(c => c == "GetExportPart"));

                // No room on the phone: said, and the button still loads it.
                PersonalDataPage.Save = (_, _) => throw new IOException("full");
                menu.Tap("Export");
                menu.Pass(500);
                Assert.AreEqual(PaperMenu.Words.Text(TextIds.ExportFailed), menu.Part("Box").Text2);
                menu.Tap("Close");
                menu.Pass(300);
                Assert.IsNull(menu.Part("Export").Tint);
            }
            finally { PersonalDataPage.Save = before; }
        }

        private static void DeletionLater()
        {
            using var menu = Open(out var calls, out _, "PersonalData");
            menu.Tap("Delete");
            menu.Pass(1000);
            // Everything that IPrivacyService.DeleteAccount wants said.
            var said = string.Join("\n", menu.Ids.Where(i => i.StartsWith("Lost/", StringComparison.Ordinal) || i.StartsWith("Stays/", StringComparison.Ordinal)).Select(i => menu.Part(i).Text));
            foreach (var word in new[] { "460 bought", "do not pay back", "do not come back", "lead a guild", "number of the account", "age group", "checksum of this device" }) StringAssert.Contains(word, said);
            menu.Tap("Wait");
            menu.Pass(1000);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsFalse(calls.Deletion.IsRunning);

            // What was read is not true any more: refused, shown anew, and only a new yes counts.
            calls.PaidCrystals = 500;
            menu.Tap("Wait");
            menu.Pass(1000);
            menu.Tap("Sure");
            menu.Pass(500);
            Assert.AreEqual(PaperMenu.Words.Text("refused.privacy_warning_changed"), menu.Part("Box").Text2);
            Assert.IsFalse(calls.Deletion.IsRunning);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Wait");
            menu.Pass(1000);
            menu.Tap("Sure");
            menu.Pass(1500);
            Assert.IsTrue(calls.Deletion.IsRunning);
            Assert.AreEqual("This account will be deleted", menu.Part("Running").Text);
            StringAssert.Contains("7 d", menu.Part("Running").Text2);
            Assert.IsFalse(menu.Has("Delete"));
            menu.Tap("Keep");
            menu.Pass(500);
            Assert.IsFalse(calls.Deletion.IsRunning);
            Assert.IsTrue(menu.Has("Delete"));
        }

        /// <summary>As fast as a finger can: the button, and again at every place where a yes could come up.</summary>
        [Test]
        public void ADoubleTapNeverDeletes()
        {
            using var menu = Open(out var calls, out _, "PersonalData");
            menu.Tap("Delete");
            menu.Pass(1000);
            foreach (var button in new[] { "Wait", "Now" })
            {
                Assert.IsTrue(menu.Tap(button));
                for (var i = 0; i < 40; i++)
                {
                    menu.Pass(PaperMenu.Picture);
                    if (menu.Has("Sure")) menu.Tap("Sure");
                }
                Assert.IsFalse(calls.Deletion.IsRunning);
                CollectionAssert.DoesNotContain(menu.Server.Calls, "DeleteAccount");
                menu.Tap("Close");
                menu.Pass(300);
            }
        }

        /// <summary>Everything is gone. Nothing logs in by itself; the button begins a new game.</summary>
        [Test]
        public void DeletedNow()
        {
            using var menu = Open(out _, out _, "PersonalData");
            menu.Tap("Delete");
            menu.Pass(1000);
            menu.Tap("Now");
            menu.Pass(1000);
            menu.Tap("Sure");
            menu.Pass(1000);
            Assert.AreEqual("Your account is deleted", menu.Part("Box").Text);
            Assert.IsFalse(menu.Has("Close"));
            menu.Desk.BackPressed();
            menu.Pass(5000);
            Assert.IsTrue(menu.Has("NewGame"));
            menu.Server.EndSession();
            menu.Server.Arrived.Clear();
            menu.Pass(5000);
            Assert.IsEmpty(menu.Server.Calls);
            try
            {
                menu.Tap("NewGame");
                menu.Pass(1000);
                CollectionAssert.Contains(menu.Server.Calls, "Login");
                Assert.IsTrue(SignIn.IsIn);
                Assert.AreNotEqual(Guid.Empty, SignIn.Player);
            }
            finally { SignIn.Leave(); }
        }

        [Test]
        public void HereIsSaidAsOftenAsTheServerWants()
        {
            using var menu = Open(out var calls, out _);
            menu.Server.Arrived.Clear();
            var here = new Here();
            var me = Guid.NewGuid();
            void Wait(float milliseconds)
            {
                for (var t = 0f; t < milliseconds; t += 1000) here.Tick(1000, me, menu.Desk.Server);
            }
            int Said() => menu.Server.Calls.Count(c => c == "SayHere");
            Wait(100_000);
            Assert.AreEqual(1, Said());
            Wait(30_000);
            Assert.AreEqual(2, Said());
            calls.HereRefused = SocialErrorCodes.StageNotWon;
            Wait(121_000);
            Assert.AreEqual(3, Said());
            Wait(Here.Later - 60_000);
            Assert.AreEqual(3, Said(), "a no is a no for a while");
            Here.Again();
            Wait(1000);
            Assert.AreEqual(4, Said());
        }

        [Test]
        public void NoTwoPlacesForAFingerShareOne()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, MenuPagesPlaces.All().ToArray());
                menu.Player.WithMenuPages();
                menu.Player.WithSocial();
                menu.Start();
                foreach (var place in MenuPagesPlaces.All().Select(p => p.Id))
                {
                    Assert.IsTrue(menu.Desk.Go(place), place);
                    menu.Pass(1000);
                    Touch.Apart(menu, name + " " + place);
                }
                menu.Desk.Go(new DeletionPage());
                menu.Pass(1000);
                Touch.Apart(menu, name + " deletion");
                foreach (var popUp in new MenuPopUp[] { new AgePopUp(_ => { }), new SurePopUp("a", "b", "c", () => { }), new GonePopUp() })
                {
                    menu.Desk.Open(popUp);
                    menu.Pass(300);
                    Touch.Apart(menu, name + " " + popUp.GetType().Name);
                    menu.Desk.Close(popUp);
                    menu.Pass(300);
                }
            }
        }

        [Test]
        public void EveryWordIsThere()
        {
            var words = PaperMenu.Words;
            foreach (var field in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var id = (string)field.GetValue(null)!;
                if (!id.EndsWith(".", StringComparison.Ordinal)) Assert.IsTrue(words.HasText(id), id);
            }
            foreach (var slot in ColumnPage.Slots) Assert.IsTrue(words.HasText(TextIds.Column + slot.ToLowerInvariant()), slot);
            foreach (var why in Enum.GetNames(typeof(DoorReason))) Assert.IsTrue(words.HasText(TextIds.Door + why.ToLowerInvariant()), why);
            foreach (var role in Enum.GetNames(typeof(GuildPlace))) Assert.IsTrue(words.HasText(TextIds.Role + role.ToLowerInvariant()), role);
            for (var month = 1; month <= 12; month++) Assert.IsTrue(words.HasText(TextIds.Months + month));
            foreach (var codes in new[] { typeof(SocialErrorCodes), typeof(PrivacyErrorCodes) })
                foreach (var code in codes.GetFields(BindingFlags.Public | BindingFlags.Static)) Assert.IsTrue(words.HasText("refused." + code.GetValue(null)), code.Name);
        }

        /// <summary>The page about age says nothing that teaches what to type the next time.</summary>
        [Test]
        public void ARefusalForAgeNamesNoAge()
        {
            foreach (var id in new[] { TextIds.Door + "age", "refused.privacy_not_for_this_account", "refused.social_too_young" })
                Assert.AreEqual("This is not available for this account.", PaperMenu.Words.Text(id));
        }
    }
}
