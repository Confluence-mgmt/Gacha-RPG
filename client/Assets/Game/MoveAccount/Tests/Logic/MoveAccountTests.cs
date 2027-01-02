using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.Net;
using Game.Net.Tests;
using Game.UiKit;
using Grpc.Core;
using MessagePack;
using NUnit.Framework;

namespace Game.MoveAccount.Tests
{
    /// <summary>T-119: the page "Move the account", what is said on Home, and the step after a deletion.</summary>
    public sealed class MoveAccountTests
    {
        private const long Day = 86_400_000;

        private PaperLogins _windows = null!;
        private LinkWatch _watch = null!;
        private DeviceAccount _phone = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _windows = new PaperLogins(LoginProvider.Apple, LoginProvider.Google);
            _folder = Path.Combine(Path.GetTempPath(), "game-move-" + Guid.NewGuid().ToString("N"));
            _phone = new DeviceAccount(new FakeSecretStore { Secret = new byte[32] }, Path.Combine(_folder, "account.txt"), _ => { });
            _phone.Open();
            NewWatch();
        }

        [TearDown]
        public void Clean()
        {
            _windows.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private void NewWatch() => _watch = new LinkWatch(() => _phone, new PlayDays(_folder, problem => throw new AssertionException(problem)));

        private PaperMenu Open(out LinkCalls links, Glass? glass = null, Action<PaperMenu, LinkCalls>? before = null)
        {
            var menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, MenuPagesPlaces.All().Concat(MoveAccountPage.Places(_watch)).ToArray());
            menu.Player.WithMenuPages();
            links = new LinkCalls(menu.Player);
            menu.Server.LetIn(new byte[32], Me);
            before?.Invoke(menu, links);
            menu.Start();
            Look(menu);
            return menu;
        }

        private static readonly Guid Me = Guid.NewGuid();

        /// <summary>What LinkKeeper does in the scene.</summary>
        private void Look(PaperMenu menu, float ms = 100)
        {
            _watch.Tick(ms, menu.Desk);
            menu.Pass(1000);
        }

        private static void Tap(PaperMenu menu, params string[] ids)
        {
            foreach (var id in ids)
            {
                Assert.IsTrue(menu.Tap(id), id + " of " + string.Join(", ", menu.Ids));
                menu.Pass(1000);
            }
        }

        private static void ToThePage(PaperMenu menu) => Tap(menu, "Tabs/Menu", "Column/Linking");

        private static string Words(string id, params (string, object?)[] with) => PaperMenu.Words.Text(id, with);

        private static string DayOf(PaperMenu menu, int days) => LinkWords.Day(menu.Server.TimeMs + days * Day);

        // Line 1

        /// <summary>Nothing linked, one, both, taken off, not on this phone, closed: each says how it is, and only what works has a bright button.</summary>
        [Test]
        public void EachState()
        {
            using var menu = Open(out var links);
            ToThePage(menu);
            Assert.AreEqual("Move the account", menu.Part("Title").Text);
            Assert.AreEqual(Words(TextIds.AboutNone), menu.Part("About").Text2, "only this phone");
            Assert.AreEqual((Words(TextIds.NotLinked), "Sign in with Apple"), (menu.Part("Login/Apple").Text2, menu.Part("Login/Apple/Do").Text));
            Assert.IsFalse(menu.Has("Phones") || menu.Has("News") || menu.Has("Why"));

            Tap(menu, "Login/Apple/Do");
            var apple = "Login/Apple/" + links.Logins.Single().Id;
            Assert.AreEqual((Words(TextIds.Linked), "Take off", Words(TextIds.AboutOne)), (menu.Part(apple).Text2, menu.Part(apple + "/Do").Text, menu.Part("About").Text2));
            Assert.AreEqual(new[] { LoginProvider.Apple }, _windows.Asked);

            // The second login needs the first one as a proof, and the player reads that before any window comes.
            Tap(menu, "Login/Google/Do");
            Assert.AreEqual(Words(TextIds.TwoSteps, ("first", "Apple"), ("then", "Google")), menu.Part("Box").Text2);
            Assert.AreEqual(1, _windows.Asked.Count);
            Tap(menu, "Yes");
            Assert.AreEqual(new[] { LoginProvider.Apple, LoginProvider.Apple, LoginProvider.Google }, _windows.Asked);
            Assert.AreEqual((2, LoginProvider.Google, LoginProvider.Apple), (links.Logins.Count, links.Linked.Last().Login.Provider, links.Linked.Last().Confirm!.Provider));
            Assert.AreEqual(Words(TextIds.AboutBoth), menu.Part("About").Text2);

            // Taking off says until when it still opens the account, before the tap.
            Tap(menu, apple + "/Do");
            Assert.AreEqual(Words(TextIds.TakeOffAsk, ("login", "Apple"), ("day", DayOf(menu, 14)), ("proof", "Apple")), menu.Part("Box").Text2);
            Tap(menu, "Sure");
            Assert.AreEqual((Words(TextIds.Kept, ("day", DayOf(menu, 14))), "Link again"), (menu.Part(apple).Text2, menu.Part(apple + "/Do").Text));
            Tap(menu, apple + "/Do");
            Assert.AreEqual(Words(TextIds.Linked), menu.Part(apple).Text2, "one sign-in, for it proves itself");

            // Other phones.
            links.Phones.Add(new OtherPhone { AddedAtMs = menu.Server.TimeMs - 9 * Day, LastLoginMs = menu.Server.TimeMs - 2 * Day });
            links.Phones.Add(new OtherPhone { AddedAtMs = menu.Server.TimeMs - 3 * Day });
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual(Words(TextIds.PhonesMany, ("count", 2), ("day", DayOf(menu, -2))), menu.Part("Phones").Text2);
            Tap(menu, "SignOut");
            Assert.AreEqual(2, links.Phones.Count, "it asks first");
            Tap(menu, "Sure");
            Assert.IsEmpty(links.Phones);
            Assert.IsFalse(menu.Has("Phones"));
        }

        /// <summary>A login of which this phone has no window, one that is closed, and a reason why nothing can be linked.</summary>
        [Test]
        public void WhatCannotBeLinkedSaysWhy()
        {
            _windows.There.Remove(LoginProvider.Apple); // an Android phone
            using var menu = Open(out var links, null, (_, l) => l.Open.Remove(LoginProvider.Google));
            links.Add(Me, LoginProvider.Google);
            ToThePage(menu);
            Assert.AreEqual((Words(TextIds.NotHere, ("login", "Apple")), "off"), (menu.Part("Login/Apple").Text2, menu.Part("Login/Apple/Do").Tint));
            Tap(menu, "Login/Apple/Do");
            Assert.AreEqual(Words(TextIds.NotHere, ("login", "Apple")), menu.Part("Box").Text2);
            Tap(menu, "Close");
            Assert.IsEmpty(_windows.Asked);

            (links.Closed, _) = (PrivacyErrorCodes.AccountLeaves, _windows.There.Remove(LoginProvider.Google));
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual(Words("refused.privacy_account_leaves"), menu.Part("Why").Text);
            var google = "Login/Google/" + links.Logins.Single().Id + "/Do";
            Assert.AreEqual("off", menu.Part(google).Tint, "no window to prove it with");
            Tap(menu, google);
            Assert.AreEqual(Words(TextIds.NoProof, ("login", "Google")), menu.Part("Box").Text2);
        }

        /// <summary>One login that was taken off stands before a new one, several until a day (ruling R93). The app knows it before it asks for any sign-in.</summary>
        [Test]
        public void AKeptLoginComesFirst()
        {
            using var menu = Open(out var links);
            var kept = links.Add(Me, LoginProvider.Google, "me", menu.Server.TimeMs + 5 * Day);
            ToThePage(menu);
            Tap(menu, "Login/Apple/Do");
            Assert.AreEqual(Words(TextIds.TwoSteps, ("first", "Google"), ("then", "Apple")), menu.Part("Box").Text2);
            Tap(menu, "Close");

            links.Add(Me, LoginProvider.Google, "a thief", menu.Server.TimeMs + 9 * Day);
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual(Words(TextIds.Waits, ("day", DayOf(menu, 5))), menu.Part("Why").Text);
            Tap(menu, "Login/Apple/Do");
            Assert.AreEqual(Words(TextIds.Waits, ("day", DayOf(menu, 5))), menu.Part("Box").Text2);
            Tap(menu, "Close");
            Assert.IsEmpty(_windows.Asked);
            Tap(menu, "Login/Google/" + kept.Id + "/Do");
            Assert.IsNull(kept.KeptUntilMs, "it comes back all the same");
        }

        /// <summary>Beside a linked login of the same maker a kept one has no button: linking it "again" would take the other one off.</summary>
        [Test]
        public void AKeptOneBesideALinkedOneOnlyRunsOut()
        {
            using var menu = Open(out var links, null, (m, l) =>
            {
                l.Add(Me, LoginProvider.Apple, "old", m.Server.TimeMs + 5 * Day);
                l.Add(Me, LoginProvider.Apple, "new");
            });
            ToThePage(menu);
            Assert.IsTrue(menu.Has("Login/Apple/" + links.Logins[0].Id));
            Assert.IsFalse(menu.Has("Login/Apple/" + links.Logins[0].Id + "/Do"));
            Assert.IsTrue(menu.Has("Login/Apple/" + links.Logins[1].Id + "/Do"));
        }

        [TestCase(LoginEnd.Cancelled, null)]
        [TestCase(LoginEnd.NoAccount, "noaccount")]
        [TestCase(LoginEnd.NoNetwork, "nonetwork")]
        [TestCase(LoginEnd.NotAvailable, "notavailable")]
        [TestCase(LoginEnd.TooLate, "toolate")]
        [TestCase(LoginEnd.Failed, "failed")]
        public void EachEndOfTheWindow(LoginEnd end, string? says)
        {
            _windows.Ends = end;
            using var menu = Open(out var links);
            ToThePage(menu);
            Tap(menu, "Login/Google/Do");
            Assert.AreEqual(says != null, menu.Has("Box"));
            if (says != null) Assert.AreEqual(Words(TextIds.Ends + says), menu.Part("Box").Text2);
            Assert.IsEmpty(links.Linked);
        }

        /// <summary>Each code of the server has words of its own, and the page asks again how it is.</summary>
        [Test]
        public void EachRefusalHasWords()
        {
            using var menu = Open(out var links);
            ToThePage(menu);
            foreach (var code in typeof(LinkingErrorCodes).GetFields().Select(f => (string)f.GetRawConstantValue()!).Where(c => c != LinkingErrorCodes.LoginTaken))
            {
                links.Refused = code;
                Tap(menu, "Login/Apple/Do");
                Assert.AreEqual(Words("refused." + code), menu.Part("Box").Text2);
                Assert.AreEqual("GetLinks", menu.Server.Calls.Last(c => c == "GetLinks" || c == "Link"));
                Tap(menu, "Close");
            }
            foreach (var code in typeof(AccountChoiceErrorCodes).GetFields().Select(f => (string)f.GetRawConstantValue()!).Append(LinkingErrorCodes.LoginTaken)) Assert.IsTrue(PaperMenu.Words.HasText("refused." + code), code);
        }

        /// <summary>The player walks away from an open window: it closes, and what it would have brought goes nowhere.</summary>
        [Test]
        public void ALeftPageLinksNothing()
        {
            _windows.StaysOpen = true;
            using var menu = Open(out var links);
            ToThePage(menu);
            Tap(menu, "Login/Apple/Do");
            Assert.AreEqual("off", menu.Part("Login/Google/Do").Tint);
            Tap(menu, "Login/Google/Do");
            Assert.AreEqual(1, _windows.Asked.Count, "one at a time");
            Tap(menu, "Back");
            Assert.AreEqual(1, _windows.Cancelled);
            Assert.IsEmpty(links.Linked);
            Assert.IsFalse(menu.Has("Box"));
        }

        /// <summary>No answer: Retry sends the very same request, with the same proof. The number would be used up for another one.</summary>
        [Test]
        public void RetrySendsTheSame()
        {
            using var menu = Open(out var links);
            ToThePage(menu);
            menu.Server.Accidents.Enqueue(FakeServer.Accident.None);
            menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            Tap(menu, "Login/Apple/Do");
            Assert.IsFalse(menu.Has("Close"));
            Tap(menu, "Yes");
            Assert.AreEqual((1, 1, 1), (links.Linked.Count, links.Logins.Count, _windows.Asked.Count));
        }

        /// <summary>What comes back from a window, and the key of a phone, lies in no file: not while the answer is away, and whoever adds a request says so here.</summary>
        [Test]
        public async Task NoSecretLiesInAFile()
        {
            var waiting = Path.Combine(_folder, "waiting");
            var server = new FakeServer();
            var phone = server.Connect(new WaitingRequests(waiting, "1.0", () => server.TimeMs, _ => { }));
            await phone.LoginAsync(new byte[32]);
            server.Offline = true;
            async Task Send<T>(Func<UnaryResultOf<T>> call)
            {
                try { await call().Task; }
                catch (RpcException) { }
                Assert.IsFalse(Directory.Exists(waiting) && Directory.GetFiles(waiting).Length > 0, typeof(T).Name);
            }
            Guid Id() => Guid.NewGuid();
            await Send(() => Of(phone.Service<ILinkingService>().Link(new LinkRequest { RequestId = Id() })));
            await Send(() => Of(phone.Service<ILinkingService>().Unlink(new UnlinkRequest { RequestId = Id() })));
            await Send(() => Of(phone.Service<IAccountChoiceService>().Look(new ChoiceLookRequest { RequestId = Id() })));
            await Send(() => Of(phone.Service<IAccountChoiceService>().GoOn(new ChoiceGoOnRequest { RequestId = Id() })));
            await Send(() => Of(phone.Service<ISignInService>().BeginSignIn(new BeginSignInRequest { RequestId = Id() })));
            await Send(() => Of(phone.Service<ISignInService>().SignIn(new SignInRequest { RequestId = Id() })));
            await Send(() => Of(phone.Service<ILinkEndingService>().EndLogin(new EndLoginRequest { RequestId = Id(), Code = "code" })));
            var secret = typeof(LinkRequest).Assembly.GetTypes().Where(t => typeof(IChangeRequest).IsAssignableFrom(t) && t.IsClass)
                .Where(t => t.GetProperties().Any(p => p.PropertyType == typeof(LoginProof) || p.Name == nameof(LoginRequest.DeviceSecret) || t.Namespace == typeof(LinkRequest).Namespace && t.Name == nameof(EndLoginRequest))).Select(t => t.Name);
            CollectionAssert.AreEquivalent(new[] { "LoginRequest", "LinkRequest", "UnlinkRequest", "ChoiceLookRequest", "ChoiceGoOnRequest", "BeginSignInRequest", "SignInRequest", "EndLoginRequest" }, secret, "a new request with a secret: GameConnection.MayLieOnThePhone, and a line above");
        }

        private readonly struct UnaryResultOf<T>
        {
            public UnaryResultOf(Task<T> task) => Task = task;
            public Task<T> Task { get; }
        }

        private static UnaryResultOf<T> Of<T>(MagicOnion.UnaryResult<T> call) => new UnaryResultOf<T>(call.ResponseAsync);

        // The words for what happened

        [Test]
        public void EachPieceOfNews()
        {
            var words = PaperMenu.Words;
            LinkNews News(LinkNewsKind kind, LoginProvider login = LoginProvider.None) => new LinkNews { Id = 1, Kind = kind, Provider = login, AtMs = 1_798_210_983_000 };
            var kept = new LinksInfo { Logins = new[] { new LinkedLogin { Provider = LoginProvider.Apple, KeptUntilMs = 1_798_210_983_000 + 14 * Day } }, OnlyThisPhone = true };
            var none = new LinksInfo();
            StringAssert.Contains("another phone opened this account with Google", LinkWords.Of(words, News(LinkNewsKind.PhoneAdded, LoginProvider.Google), none));
            StringAssert.Contains("Google was linked", LinkWords.Of(words, News(LinkNewsKind.Linked, LoginProvider.Google), none));
            StringAssert.Contains("until 2027-01-08", LinkWords.Of(words, News(LinkNewsKind.Unlinked, LoginProvider.Apple), kept));
            StringAssert.Contains("our support has ended it", LinkWords.Of(words, News(LinkNewsKind.Unlinked, LoginProvider.Google), kept), "it opens nothing any more");
            StringAssert.Contains("Menu, Your data, Keep my account".Replace("Your data", words.Text(TextIds.PersonalData)).Replace("Menu", words.Text(TextIds.Menu)), LinkWords.Of(words, News(LinkNewsKind.DeletionPlanned), none));
            var ended = LinkWords.Of(words, News(LinkNewsKind.EndedByProvider, LoginProvider.Apple), kept);
            StringAssert.Contains("ended at Apple", ended);
            StringAssert.Contains("until 2027-01-08", ended);
            StringAssert.Contains("link another login", ended);
            StringAssert.DoesNotContain("another login", LinkWords.Of(words, News(LinkNewsKind.EndedByProvider, LoginProvider.Apple), none));
            StringAssert.Contains("taken back", LinkWords.Of(words, News(LinkNewsKind.DeletionTakenBack), none));
            foreach (var unknown in new[] { News((LinkNewsKind)99), News(LinkNewsKind.Linked, (LoginProvider)9), News(LinkNewsKind.None) }) StringAssert.Contains("something about the logins", LinkWords.Of(words, unknown, none));
            foreach (LinkNewsKind kind in Enum.GetValues(typeof(LinkNewsKind))) StringAssert.DoesNotContain("{", LinkWords.Of(words, News(kind, LoginProvider.Apple), kept));
        }

        /// <summary>News come to the player on Home, once in a run of the app, and stay on the page until they were read there.</summary>
        [Test]
        public void NewsAreSaidAndRead()
        {
            using var menu = Open(out var links, null, (m, l) =>
            {
                l.News.Add(new LinkNews { Id = 3, Kind = LinkNewsKind.PhoneAdded, Provider = LoginProvider.Apple, AtMs = m.Server.TimeMs - Day });
                l.News.Add(new LinkNews { Id = 5, Kind = LinkNewsKind.DeletionPlanned, AtMs = m.Server.TimeMs });
            });
            Look(menu);
            StringAssert.Contains("asked to delete it", menu.Part("Box").Text2);
            Tap(menu, "Close");
            Look(menu);
            Assert.IsFalse(menu.Has("Box"), "once is enough");
            Tap(menu, "Tabs/Menu");
            Assert.AreEqual("!", menu.Part("Column/Linking").Mark);
            Tap(menu, "Column/Linking");
            StringAssert.Contains("asked to delete it", menu.Part("News/0").Text);
            StringAssert.Contains("another phone opened", menu.Part("News/1").Text);
            Tap(menu, "Seen");
            Assert.IsEmpty(links.News);
            Assert.IsFalse(menu.Has("News"));
        }

        // Line 6

        /// <summary>Under 13 there is no button, no mark and no word about it. The same where nothing can be linked at all.</summary>
        [Test]
        public void NotForChildren([Values(PrivacyErrorCodes.NotForThisAccount, PrivacyErrorCodes.Closed, "no provider")] string why)
        {
            using var menu = Open(out var links, null, (_, l) =>
            {
                if (why == "no provider") l.Open.Clear();
                else l.Closed = why;
            });
            for (var day = 0; day < 9; day++)
            {
                Look(menu);
                Assert.IsFalse(menu.Has("Box"), "nothing is said on Home either");
                menu.Server.TimeMs += Day;
            }
            Tap(menu, "Tabs/Menu");
            Assert.IsFalse(menu.Has("Column/Linking"));
            Assert.IsTrue(menu.Has("Column/Player"));
        }

        /// <summary>Before the server has said it there is no page, for nobody knows whether it is one for this player.</summary>
        [Test]
        public void NotBeforeItIsKnown()
        {
            using var menu = new PaperMenu(MenuPagesPlaces.All().Concat(MoveAccountPage.Places(_watch)).ToArray());
            menu.Player.WithMenuPages();
            _ = new LinkCalls(menu.Player);
            menu.Start();
            Tap(menu, "Tabs/Menu");
            Assert.IsFalse(menu.Has("Column/Linking"));
            Look(menu);
            Assert.IsTrue(menu.Has("Column/Linking"), "and as soon as it is known, it stands there");
        }

        /// <summary>A linked account that counts as a child's since then (R81): nothing new, but its owner can still see and lock out.</summary>
        [Test]
        public void ALinkedAccountKeepsItsPage()
        {
            using var menu = Open(out var links, null, (m, l) =>
            {
                l.Add(Me, LoginProvider.Google);
                l.Closed = PrivacyErrorCodes.NotForThisAccount;
                l.Phones.Add(new OtherPhone { AddedAtMs = m.Server.TimeMs });
            });
            ToThePage(menu);
            Assert.AreEqual("off", menu.Part("Login/Apple/Do").Tint);
            Assert.IsTrue(menu.Has("SignOut"));
        }

        // Line 7

        /// <summary>The yes to a deletion leads to the end of the link: a new sign-in, its code to the server, and how to do it by hand for what is left.</summary>
        [Test]
        public void DeletionAsksAgain()
        {
            using var menu = Deleting(out var links, out var calls);
            StringAssert.Contains("At Apple or Google", string.Join("\n", menu.Ids.Where(i => i.StartsWith("Stays/", StringComparison.Ordinal)).Select(i => menu.Part(i).Text)), "it is said before the yes");
            Tap(menu, "Wait", "Sure");
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "DeleteAccount"));
            Assert.AreEqual("End the link", menu.Part("Title").Text);
            StringAssert.Contains("Settings", menu.Part("End/Apple").Text2);
            StringAssert.Contains("myaccount.google.com/connections", menu.Part("End/Google").Text2);
            Assert.IsFalse(menu.Has("End/Google/Do"), "the server cannot end that one");
            Assert.IsEmpty(_windows.Asked);

            Tap(menu, "End/Apple/Do");
            Assert.AreEqual(new[] { LoginProvider.Apple }, _windows.Asked);
            Assert.AreEqual((Words(TextIds.EndDone), false), (menu.Part("End/Apple").Text2, menu.Has("End/Apple/Do")));
            Assert.IsTrue(menu.Has("End/Google"));
            Tap(menu, "Back");
            Assert.AreEqual(Words(TextIds.PersonalData), menu.Part("Title").Text, "and not the page with the red buttons");
            Assert.IsTrue(menu.Has("EndLinks") && menu.Has("Keep"));
        }

        /// <summary>No code, a refusal: the deletion runs all the same, and the page says how to do it by hand.</summary>
        [Test]
        public void TheEndOfALinkHoldsUpNothing()
        {
            using var menu = Deleting(out _, out _);
            Tap(menu, "Wait", "Sure");
            _windows.Code = "";
            Tap(menu, "End/Apple/Do");
            Assert.AreEqual(Words(TextIds.EndNoCode), menu.Part("Box").Text2);
            Tap(menu, "Close");
            Assert.AreEqual(0, menu.Server.Calls.Count(c => c == "EndLogin"));
            _windows.Code = "another";
            Tap(menu, "End/Apple/Do");
            Assert.AreEqual(Words("refused.linking_not_proven"), menu.Part("Box").Text2);
            Tap(menu, "Close");
            Assert.IsTrue(menu.Has("End/Apple/Do"));
        }

        /// <summary>Without a link the deletion is as it always was.</summary>
        [Test]
        public void ADeletionWithoutALinkAsksNothing()
        {
            using var menu = Deleting(out _, out _, false);
            Tap(menu, "Wait", "Sure");
            Assert.AreEqual(Words(TextIds.PersonalData), menu.Part("Title").Text);
            Assert.IsFalse(menu.Has("EndLinks"));
        }

        [Test]
        public void PiecesOfTheEnd()
        {
            foreach (var (name, glass) in PaperMenu.WithoutHigh)
            {
                using var menu = Deleting(out _, out _, true, glass);
                Tap(menu, "Wait", "Sure");
                menu.WritePieces("Move-End", name);
                Tap(menu, "End/Apple/Do");
                menu.WritePieces("Move-Ended", name);
                Tap(menu, "Back");
                menu.WritePieces("Move-EndData", name);
            }
        }

        private PaperMenu Deleting(out LinkCalls links, out MenuCalls calls, bool linked = true, Glass? glass = null)
        {
            var menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, MenuPagesPlaces.All().Concat(MoveAccountPage.Places(_watch)).ToArray());
            var own = calls = menu.Player.WithMenuPages();
            var live = links = new LinkCalls(menu.Player);
            if (linked) live.Live.AddRange(LoginWindows.Both);
            own.Links = () => (live.Live.ToArray(), live.Live.Where(l => l == LoginProvider.Apple).ToArray());
            menu.Start();
            menu.Desk.Go("PersonalData");
            menu.Pass(1000);
            Tap(menu, "Delete");
            return menu;
        }

        // Line 8

        /// <summary>Apple's rule: its button is no smaller than any other, and nobody has to look for it. It stands first, in the same shape.</summary>
        [Test]
        public void AppleIsEqual()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                NewWatch();
                using var menu = Open(out _, glass);
                ToThePage(menu);
                var (apple, google) = (menu.Place("Login/Apple/Do"), menu.Place("Login/Google/Do"));
                Assert.GreaterOrEqual(apple.Width, google.Width, name);
                Assert.GreaterOrEqual(apple.Height, google.Height, name);
                Assert.Less(apple.Y, google.Y, name);
                Assert.AreEqual((menu.Part("Login/Google/Do").Part, menu.Part("Login/Google/Do").Tint), (menu.Part("Login/Apple/Do").Part, menu.Part("Login/Apple/Do").Tint), name);
                Assert.LessOrEqual(apple.Bottom, menu.Place("Tabs/Menu").Y, name + ": seen without moving the list");
            }
        }

        // Line 9

        /// <summary>On the third day, once. Not before, not again after a new start, and never when the account is linked.</summary>
        [Test]
        public void RemindsOnce()
        {
            using var menu = Open(out var links);
            for (var day = 1; day <= 9; day++)
            {
                Look(menu);
                Look(menu);
                Assert.AreEqual(day == PlayDays.Some, menu.Has("Box"), "day " + day);
                if (day == PlayDays.Some)
                {
                    Assert.AreEqual((Words(TextIds.RemindTitle), Words(TextIds.Remind)), (menu.Part("Box").Text, menu.Part("Box").Text2));
                    Tap(menu, "Close");
                }
                NewWatch(); // the app is started again each day
                menu.Server.TimeMs += Day;
            }
        }

        [Test]
        public void NobodyIsRemindedForNothing([Values("linked", "taken off", "another phone", "no window", "set aside")] string why)
        {
            using var menu = Open(out var links, null, (m, l) =>
            {
                if (why == "linked") l.Add(Me, LoginProvider.Google);
                if (why == "taken off") l.Add(Me, LoginProvider.Google, "me", m.Server.TimeMs + 14 * Day);
                if (why == "another phone") l.Phones.Add(new OtherPhone());
                if (why == "no window") _windows.There.Clear();
                if (why != "set aside") return;
                _phone.NextForSwitch(Me, Guid.NewGuid(), null, 1, "");
                _phone.Arrive(Guid.NewGuid(), 1);
            });
            for (var day = 0; day < 9; day++)
            {
                Look(menu);
                Assert.IsFalse(menu.Has("Box"));
                menu.Server.TimeMs += Day;
            }
        }

        /// <summary>The button leads to the page.</summary>
        [Test]
        public void TheReminderLeadsThere()
        {
            using var menu = Open(out _);
            for (var day = 1; day < PlayDays.Some; day++)
            {
                menu.Server.TimeMs += Day;
                Look(menu);
            }
            Tap(menu, "Yes");
            Assert.IsTrue(menu.Has("Login/Apple/Do"));
        }

        /// <summary>The windows of the feature SignIn reach the pages and the start, with every end they can have.</summary>
        [Test]
        public void TheRealWindowsAreConnected()
        {
            var game = Path.Combine(PaperMenu.Repo, "client/Assets/Game");
            StringAssert.Contains("SignInFeature.Windows.AskAsync(", File.ReadAllText(Path.Combine(game, "MoveAccount/RealWindows.cs")));
            StringAssert.Contains("LoginWindows.Use(new RealWindows());", File.ReadAllText(Path.Combine(game, "MoveAccount/MoveAccountFeature.cs")));
            CollectionAssert.AreEquivalent(Enum.GetNames(typeof(Game.PhoneSignIn.SignInEnd)), Enum.GetNames(typeof(LoginEnd)), "each end has the same name on both sides");
        }

        [Test]
        public void EveryTextExists()
        {
            foreach (var id in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()!).Where(id => !id.EndsWith(".", StringComparison.Ordinal))) Assert.IsTrue(PaperMenu.Words.HasText(id), id);
            foreach (LoginEnd end in Enum.GetValues(typeof(LoginEnd)))
                if (end != LoginEnd.Done && end != LoginEnd.Cancelled) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Ends + end.ToString().ToLowerInvariant()), end.ToString());
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                NewWatch();
                using var menu = Open(out var links, glass);
                void Write(string page)
                {
                    menu.Desk.Refresh();
                    menu.Pass(1000);
                    menu.WritePieces("Move-" + page, name);
                }
                ToThePage(menu);
                Write("Nothing");
                Tap(menu, "Login/Apple/Do", "Login/Google/Do");
                Write("TwoSteps");
                Tap(menu, "Yes");
                links.Phones.Add(new OtherPhone { AddedAtMs = menu.Server.TimeMs - Day });
                Write("Both");
                Tap(menu, "Login/Google/" + links.Logins[1].Id + "/Do");
                Write("TakeOff");
                Tap(menu, "Sure");
                links.News.Add(new LinkNews { Id = 3, Kind = LinkNewsKind.Unlinked, Provider = LoginProvider.Google, AtMs = menu.Server.TimeMs });
                links.News.Add(new LinkNews { Id = 5, Kind = LinkNewsKind.EndedByProvider, Provider = LoginProvider.Google, AtMs = menu.Server.TimeMs });
                Write("News");
                menu.Scroll(700);
                menu.WritePieces("Move-Kept", name);
            }
        }
    }
}
