using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
using Game.Comfort;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net;
using Game.Net.Tests;
using Game.ShopScreens.Tests;
using Game.UiKit;
using MessagePack;
using NUnit.Framework;

namespace Game.MenuPages.Tests
{
    public sealed class MenuPageTests
    {
        private string _folder = "";
        private ComfortSettings _settings = null!;
        private Func<ComfortSettings>? _before;
        private FakeSecretStore _store = null!;
        private MenuDesk? _desk;

        [SetUp]
        public void OwnSettings()
        {
            _store = new FakeSecretStore { Secret = new byte[32] };
            _folder = Path.Combine(Path.GetTempPath(), "options-" + Guid.NewGuid().ToString("N"));
            _settings = new ComfortSettings(Path.Combine(_folder, "comfort.json"), _ => { });
            _before = OptionsPage.Settings;
            OptionsPage.Settings = () => _settings;
            (OptionsPage.CutIns, LicencesPage.Read) = (new PaperCutIns(), LicenceFiles.Read);
        }

        [TearDown]
        public void RealSettings()
        {
            OptionsPage.Settings = _before;
            (OptionsPage.CutIns, LicencesPage.Read) = (null, null);
            SignIn.Changed -= EndTheMenus;
            SignIn.Leave();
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
            foreach (var none in new[] { "Linking", "GiftCode" }) Assert.IsFalse(menu.Has("Column/" + none), none);
            var first = menu.Place("Column/Player");
            Assert.AreEqual(first.Y + 570, menu.Place("Column/Options").Y, .01f, "player, friends, help, options");
            var column = menu.Ids.Where(i => i.StartsWith("Column/", StringComparison.Ordinal)).Select(menu.Place).ToArray();
            for (var i = 1; i < column.Length; i++) Assert.AreEqual(190, column[i].Y - column[i - 1].Y, .01f, "no hole between two of them");
            foreach (var (id, title, part) in new[]
            {
                ("Player", "Player", "Rank"), ("Friends", "Friends", "Mine"), ("Help", "Help", "Words/elements"), ("Options", "Options", "Volume/effects"), ("Licences", "Licences", "Licence/0"), ("AutoSell", "Auto sell", "Sell/3"),
                ("LoginRewards", "Login rewards", "Day/start/0"), ("Support", "Support", "Number/Words"), ("PersonalData", "Personal data", "Delete"),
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
            Assert.AreEqual(1, menu.Part("Volume/effects").Value, .001f);
            _settings.EffectsVolume = 40;
            menu.Tap("Switch/shake");
            menu.Pass(50);
            Assert.AreEqual("40", menu.Part("Now/effects").Text);
            Assert.IsTrue(_settings.ReducedShake);
            Assert.IsTrue(menu.Part("Switch/shake").On);
            // The finger on the slider, and the number beside it.
            menu.Swipe("Volume/effects", 1);
            menu.Pass(50);
            Assert.AreEqual(0, _settings.EffectsVolume);
            Assert.AreEqual("0", menu.Part("Now/effects").Text);
            menu.Swipe("Volume/effects", -1);
            menu.Pass(50);
            Assert.That(_settings.EffectsVolume, Is.InRange(50, 90));
            Assert.AreEqual((100, 100), (_settings.MusicVolume, _settings.VoiceVolume), "only the one under the finger");
            Assert.IsFalse(menu.Has("Build"), "a build for the stores has no number");
            var build = OptionsPage.Build;
            try
            {
                OptionsPage.Build = () => "v1 · a · #?";
                menu.Pass(50);
                Assert.AreEqual("v1 · a · #?", menu.Part("Build").Text);
                OptionsPage.Build = () => "v1 · a · #12";
                menu.Pass(50);
                Assert.AreEqual("v1 · a · #12", menu.Part("Build").Text, "the server has answered");
                Assert.AreEqual(menu.Ids.Last(i => i == "Build" || i.StartsWith("Switch/", StringComparison.Ordinal)), "Build", "under all switches");
            }
            finally { OptionsPage.Build = build; }
            Assert.IsFalse(menu.Has("Volume/music") || menu.Has("Volume/voices"), "the app has neither yet");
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
            Assert.AreEqual(State.Selected, menu.Part("Day/start/2").State);
            Assert.AreEqual("icon_check", menu.Part("Day/start/1/Sign").Art);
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
            menu.Server.TimeMs = calls.Login.NextAtMs - 1_000;
            menu.Pass(5_000);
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
            var salts = menu.Server.Arrived.Where(a => a.Call.EndsWith("/AnswerAge", StringComparison.Ordinal)).Select(a => MessagePackSerializer.Deserialize<AnswerAgeRequest>(a.Bytes).Salt).ToArray();
            Assert.AreEqual(2, salts.Length);
            Assert.AreNotEqual(BitConverter.ToString(salts[0]), BitConverter.ToString(salts[1]), "a new one for each answer");
            Assert.IsTrue(salts.All(salt => salt.Distinct().Count() > 8), "and none that anybody can guess");
            Assert.IsNull(calls.Answered.PhoneSays);
            Assert.IsFalse(menu.Has("Send"));
            Assert.IsFalse(menu.Has("Age"), "it is asked once");
        }

        /// <summary>Where nobody can ask the player for a place for the file, none is made, written or copied, and nothing offers it.</summary>
        [Test]
        public void WithoutAPlaceForTheFileThereIsNoRowForIt()
        {
            var before = PersonalDataPage.HandOver;
            try
            {
                foreach (var none in new Func<HandOver.FileHandOver?>?[] { null, () => null })
                {
                    PersonalDataPage.HandOver = none;
                    using var menu = Open(out _, out _, "PersonalData");
                    Assert.IsFalse(menu.Ids.Any(i => i.StartsWith("Export", StringComparison.Ordinal) || i == "Copy"), string.Join(" ", menu.Ids));
                    Assert.IsTrue(menu.Has("Delete"));
                }
            }
            finally { PersonalDataPage.HandOver = before; }
        }

        private static void Export()
        {
            using var phone = new PaperWindow();
            using var menu = Open(out var calls, out _, "PersonalData");
            Assert.AreEqual("Get my data", menu.Part("Export").Text);
            menu.Tap("Export");
            menu.Pass(500);
            Assert.AreEqual(MenuCalls.Whole, phone.Asked.Single().Content, "all parts in their order");
            phone.Ends(HandOver.WindowSays.Kept);
            menu.Pass(50);
            Assert.AreEqual("Saved where you chose.", menu.Part("Export/State").Text);
            Assert.AreEqual("Load it again", menu.Part("Export").Text);
            menu.Tap("Export");
            menu.Pass(500);
            phone.Ends(HandOver.WindowSays.Kept);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "ExportData"));
            Assert.AreEqual(6, menu.Server.Calls.Count(c => c == "GetExportPart"));

            // A second tap while it loads does not load it a second time.
            menu.Hold = true;
            Assert.IsTrue(menu.Tap("Export"));
            menu.Pass(50);
            menu.Tap("Export");
            menu.Pass(50);
            menu.Hold = false;
            menu.Pass(500);
            Assert.AreEqual(9, menu.Server.Calls.Count(c => c == "GetExportPart"));
            phone.Ends(HandOver.WindowSays.Kept);
            menu.Pass(50);

            // No room on the phone: said, and the button still loads it.
            menu.Tap("Export");
            menu.Pass(500);
            phone.Ends(HandOver.WindowSays.NoRoom);
            menu.Pass(300);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.ExportFailed), menu.Part("Box").Text2);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsNull(menu.Part("Export").Tint);

            // It is not on the server any more: the page asks what there is, and another one can be made.
            calls.Export = null;
            menu.Tap("Export");
            menu.Pass(500);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.ExportGone), menu.Part("Box").Text2);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("Get my data", menu.Part("Export").Text);
        }

        /// <summary>T-101: he has gone on before the answer is there. The way back that this page takes then is not one of the next page.</summary>
        [Test]
        public void TheDeletionLeavesNoOtherPage([Values(false, true)] bool goes)
        {
            using var menu = Open(out var calls, out _, "PersonalData");
            menu.Tap("Delete");
            menu.Pass(1000);
            menu.Tap("Wait");
            menu.Pass(1000);
            menu.Hold = true;
            menu.Tap("Sure");
            menu.Pass(100);
            if (goes) Assert.IsTrue(menu.Desk.Go("Support"));
            menu.Pass(1000);
            menu.Hold = false;
            menu.Pass(1500);
            Assert.IsTrue(calls.Deletion.IsRunning);
            Assert.AreEqual(goes ? "Support" : "Personal data", menu.Part("Title").Text);
        }

        private static void DeletionLater()
        {
            using var menu = Open(out var calls, out _, "PersonalData", c => (c.CardDays, c.OpenPayments, c.Ticket) = (12, 2, true));
            menu.Tap("Delete");
            menu.Pass(1000);
            // Everything that IPrivacyService.DeleteAccount wants said.
            var said = string.Join("\n", menu.Ids.Where(i => i.StartsWith("Lost/", StringComparison.Ordinal) || i.StartsWith("Stays/", StringComparison.Ordinal)).Select(i => menu.Part(i).Text));
            foreach (var word in new[] { "460 bought", "do not pay back", "do not come back", "lead a guild", "12 days of your card", "Your choice ticket", "Payments under way: 2", "number of the account", "age group", "checksum of this device" }) StringAssert.Contains(word, said);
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
            StringAssert.Contains("in 6 d", menu.Part("Running").Text2);
            Assert.IsFalse(menu.Has("Delete"));
            menu.Tap("Keep");
            menu.Pass(500);
            Assert.IsFalse(calls.Deletion.IsRunning);
            Assert.IsTrue(menu.Has("Delete"));

            // Without a way back there is no button for it.
            calls.Deletion = new DeletionInfo { IsRunning = true, EndsAtMs = menu.Server.TimeMs, LatestAtMs = menu.Server.TimeMs + 86_400_000 };
            menu.Desk.Refresh();
            menu.Pass(500);
            StringAssert.Contains("no way back", menu.Part("Running").Text2);
            Assert.IsFalse(menu.Has("Keep"));
        }

        /// <summary>As fast as a finger can: the button, and again at every place where a yes could come up.</summary>
        /// <summary>Whoever is not sure can write to somebody, before and while the account is being deleted (T-279).</summary>
        [Test]
        public void WhoeverIsNotSureCanAsk([Values(false, true)] bool isRunning)
        {
            using var menu = Open(out _, out _, "PersonalData", c => c.Deletion.IsRunning = isRunning);
            Assert.AreEqual(!isRunning, menu.Has("Delete"));
            menu.Tap("Ask");
            menu.Pass(1000);
            Assert.AreEqual("Support", menu.Part("Title").Text);
        }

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
                    if (menu.Has("Sure")) menu.Hurry("Sure");
                }
                Assert.IsFalse(calls.Deletion.IsRunning);
                CollectionAssert.DoesNotContain(menu.Server.Calls, "DeleteAccount");
                menu.Tap("Close");
                menu.Pass(300);
            }
        }

        /// <summary>To the end of the question before "delete now". What follows is the tap on Sure.</summary>
        private static PaperMenu BeforeTheEnd(out MenuCalls calls)
        {
            var menu = Open(out calls, out _, "PersonalData");
            menu.Tap("Delete");
            menu.Pass(1000);
            menu.Tap("Now");
            menu.Pass(1000);
            menu.Server.Arrived.Clear();
            return menu;
        }

        /// <summary>The start screen of the app beside these menus, which end as in MenuRoot when nobody is signed in any more.</summary>
        private StartFlow WithStart(PaperMenu menu)
        {
            var account = new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { });
            account.Remember(Me(menu));
            var flow = new StartFlow(account, menu.Desk.Server, menu.Faults.Add, new PhoneNotes(Path.Combine(_folder, "start"), _ => { }), () => menu.Server.TimeMs);
            flow.TellSignIn(() => true);
            SignIn.Enter(account.KnownPlayer!.Value, () => DateTimeOffset.UnixEpoch);
            _desk = menu.Desk;
            SignIn.Changed += EndTheMenus;
            return flow;
        }

        private static Guid Me(PaperMenu menu) => menu.Desk.Server.Service<IPlayerService>().GetState().GetAwaiter().GetResult().PlayerId;

        private void EndTheMenus()
        {
            if (!SignIn.IsIn) _desk?.End();
        }

        /// <summary>Everything that asks the server by itself does so, and nothing goes out and nobody is made anew.</summary>
        private static void NothingLogsIn(PaperMenu menu, StartFlow start, Here here, StartStep page = StartStep.AccountGone)
        {
            Assert.AreEqual((page, false), (start.Step, SignIn.IsIn), "the start screen stands in front");
            menu.Pass(1000);
            Assert.IsEmpty(menu.Ids, "and nothing of the menus is left behind it");
            menu.Server.Arrived.Clear();
            var me = Guid.NewGuid();
            menu.Desk.BackPressed();
            menu.Desk.Refresh();
            start.RefreshAsync().GetAwaiter().GetResult();
            for (var t = 0; t < 300; t++) here.Tick(1000, me, menu.Desk.Server);
            Here.Again();
            here.Tick(1000, me, menu.Desk.Server);
            menu.Player.DayEndsAtMs = menu.Server.TimeMs;
            menu.Pass(5000);
            Assert.IsEmpty(menu.Server.Calls);
            Assert.AreEqual((page, 0), (start.Step, menu.Server.Players));
            Assert.IsEmpty(menu.Ids);
        }

        /// <summary>Everything is gone. Nothing logs in by itself; Start begins a new game. Start in every trouble: StartFlowTests.</summary>
        [Test]
        public void DeletedNow()
        {
            using var menu = BeforeTheEnd(out _);
            var start = WithStart(menu);
            var here = new Here();
            here.Tick(16, SignIn.Player, menu.Desk.Server);
            menu.Tap("Sure");
            NothingLogsIn(menu, start, here);
            Task.WhenAll(start.StartAsync(), start.StartAsync()).GetAwaiter().GetResult();
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "Login"));
            Assert.AreEqual((StartStep.Ready, true), (start.Step, SignIn.IsIn));
            Assert.AreEqual(SignIn.Player.ToString(), File.ReadAllText(Path.Combine(_folder, "account.txt")), "the phone knows whose it is now");
        }

        /// <summary>The server did it and nobody heard, at the first try or at all of them: found out before any login, and said.</summary>
        [TestCase(1)]
        [TestCase(4)]
        public void DeletedNowAndTheAnswerIsLost(int lost)
        {
            using var menu = BeforeTheEnd(out _);
            var start = WithStart(menu);
            var here = new Here();
            here.Tick(16, SignIn.Player, menu.Desk.Server);
            menu.Server.Arrived.Clear();
            for (var i = 0; i < lost; i++) menu.Server.Accidents.Enqueue(i == 0 ? FakeServer.Accident.LostAnswer : FakeServer.Accident.LostOnTheWay);
            menu.Tap("Sure");
            menu.Pass(1000);
            if (lost > 1)
            {
                Assert.IsTrue(SignIn.IsIn, "nobody knows yet");
                menu.Desk.Refresh(); // the app was away meanwhile
                menu.Pass(1000);
            }
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Login");
            NothingLogsIn(menu, start, here, StartStep.AccountUnsure);
        }

        /// <summary>The clock of the phone moved before Retry, so the deletion cannot be sent again. What asks next finds it out.</summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void DeletedNowAndTheClockMoves(int hours)
        {
            using var menu = BeforeTheEnd(out _);
            var start = WithStart(menu);
            menu.Server.Arrived.Clear();
            menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            menu.Tap("Sure");
            menu.Pass(1000);
            menu.Server.TimeMs += hours * 3_600_000L;
            Assert.IsTrue(menu.Tap("Yes"));
            menu.Pass(1000);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Login");
            NothingLogsIn(menu, start, new Here(), StartStep.AccountUnsure);
        }

        /// <summary>Nobody heard whether it happened, and the player went somewhere else. It is said wherever it is found out: while a page waits, in a pop-up, or in a fight, where no menus are.</summary>
        [TestCase("page")]
        [TestCase("pop-up")]
        [TestCase("fight")]
        public void DeletedNowAndFoundOutElsewhere(string where)
        {
            using var menu = BeforeTheEnd(out _);
            var start = WithStart(menu);
            menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            menu.Tap("Sure");
            menu.Pass(1000);
            menu.Server.TimeMs += 25 * 3_600_000L; // too old to be sent again
            menu.Server.Offline = true;
            menu.Tap("Yes");
            menu.Pass(1000);
            while (menu.Tap("Close")) menu.Pass(500);
            menu.Tap("Tabs/Home");
            menu.Pass(1000);
            while (menu.Tap("Close")) menu.Pass(500);
            Assert.AreEqual(MenuFrame.Home, menu.Desk.Way.Place);
            menu.Server.Offline = false;
            Assert.IsTrue(SignIn.IsIn, "nobody knows yet");
            if (where == "page")
            {
                menu.Hold = true;
                menu.Desk.Go("Player");
                menu.Pass(1000);
                Assert.IsTrue(SignIn.IsIn, "its answer is on the way");
                menu.Hold = false;
            }
            else if (where == "pop-up")
            {
                Assert.IsTrue(menu.Desk.Open(new AgePopUp(_ => { })));
                menu.Pass(1000);
                menu.Desk.Refresh();
            }
            else
            {
                menu.Desk.End();
                try { Me(menu); }
                catch (Grpc.Core.RpcException e) { Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(e)); }
            }
            NothingLogsIn(menu, start, new Here(), StartStep.AccountUnsure);
        }

        /// <summary>The session was over for another reason: then the new game is the old one, and that is said.</summary>
        [Test]
        public void ADeletionThatNeverArrived()
        {
            using var menu = BeforeTheEnd(out _);
            var start = WithStart(menu);
            menu.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            menu.Server.EndSession();
            menu.Tap("Sure");
            menu.Pass(1000);
            Assert.AreEqual(StartStep.AccountUnsure, start.Step);
            start.StartAsync().GetAwaiter().GetResult();
            Assert.AreEqual((StartStep.StillThere, 1), (start.Step, menu.Server.Players));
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

        /// <summary>Somebody asks to be a friend while the player is on Home: the tab says so, then the button behind it, until it is answered.</summary>
        [Test]
        public void AFriendRequestShowsAMark()
        {
            using var menu = Open(out var calls, out _);
            calls.Login.CanClaim = false; // that sign comes first
            menu.Desk.Refresh();
            menu.Pass(1000);
            menu.Tap("Tabs/Home");
            menu.Pass(1000);
            Assert.IsNull(menu.Part("Tabs/Menu").Mark);
            var here = new Here();
            here.Tick(16, Guid.NewGuid(), menu.Desk.Server);
            Assert.AreEqual("1", menu.Part("Tabs/Menu").Mark, "on Home, without a step");
            menu.Tap("Tabs/Menu");
            menu.Pass(1000);
            Assert.AreEqual("1", menu.Part("Column/Friends").Mark);
            // Somebody else signs in, and his answer is still on its way: nothing of the one before.
            menu.Hold = true;
            var other = Guid.NewGuid();
            here.Tick(16, other, menu.Desk.Server);
            Assert.AreEqual(0, Here.FriendsWait);
            Assert.IsNull(menu.Part("Tabs/Menu").Mark);
            Assert.IsNull(menu.Part("Column/Friends").Mark);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(1, Here.FriendsWait, "and then his own");
        }

        /// <summary>A line of one row stands level with its switch, on every glass and with every size of letters. One of several rows fills its place from the top.</summary>
        [Test]
        public void TheWordsOfASwitchStandBesideIt([Values(1f, 1.3f)] float letters)
        {
            Game.UiKit.Tests.KitFiles.LetterScale = letters;
            try
            {
                foreach (var (name, glass) in PaperMenu.Glasses)
                {
                    using var menu = new PaperMenu(glass, MenuPagesPlaces.All().ToArray());
                    menu.Player.WithMenuPages();
                    menu.Start();
                    menu.Desk.Go("Options");
                    menu.Pass(1000);
                    var single = 0;
                    foreach (var id in menu.Ids.Where(i => i.StartsWith("Switch/", StringComparison.Ordinal)).Select(i => i.Substring(7)).ToArray())
                    {
                        Piece word = menu.Pieces.Single(p => p.Id == "Word/" + id), beside = menu.Pieces.First(p => p.Id == "Switch/" + id);
                        var rows = Wrap.Lines(word.Text, word.Box.Width, s => Game.UiKit.Tests.Letters.Width(s, menu.Desk.Look.Role(word))).Count;
                        Assert.AreEqual(rows > 1, word.Lines, id + " on " + name + ": words in lines begin at the top of their place");
                        if (rows > 1) continue;
                        single++;
                        Assert.AreEqual(beside.Box.MiddleY, word.Box.MiddleY, 3, id + " on " + name);
                    }
                    Assert.Greater(single, 0, name);
                }
            }
            finally { Game.UiKit.Tests.KitFiles.LetterScale = 1; }
        }

        /// <summary>Two rows of login rewards, two names: the words belong to the ids of the config.</summary>
        [Test]
        public void EveryRowOfLoginRewardsHasItsOwnName()
        {
            var names = PaperMenu.Config.Daily!.LoginTracks.Select(t => TextIds.Track + t.Id).ToArray();
            Assert.GreaterOrEqual(names.Length, 2);
            foreach (var name in names) Assert.IsTrue(PaperMenu.Words.HasText(name), name);
            CollectionAssert.AllItemsAreUnique(names.Select(n => PaperMenu.Words.Text(n)));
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
                    Assert.IsNull(menu.Desk.PopUp, place + " is a page");
                    Touch.Apart(menu, name + " " + place);
                }
                menu.Desk.Go(new DeletionPage());
                menu.Pass(1000);
                Touch.Apart(menu, name + " deletion");
                foreach (var popUp in new MenuPopUp[] { new AgePopUp(_ => { }), new SurePopUp("a", "b", "c", () => { }) })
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

        /// <summary>Every page shows them, so they speak of no summon and of no price.</summary>
        [Test]
        public void WhatIsClosedIsSaidForEveryPage()
        {
            Assert.AreEqual("This is not open now.", PaperMenu.Words.Text("refused.privacy_closed"));
            foreach (var code in new[] { PrivacyErrorCodes.Closed, PrivacyErrorCodes.NotForThisAccount, PrivacyErrorCodes.CountryClosed, PrivacyErrorCodes.AccountLeaves })
                StringAssert.DoesNotContain("taken", PaperMenu.Words.Text("refused." + code));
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
