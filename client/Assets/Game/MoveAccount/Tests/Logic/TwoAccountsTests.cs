using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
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
    /// <summary>
    /// T-119: two accounts and one login. The real page, start, keys and net code, with a stand-in for the server and the storage of the phone. The app can be killed at
    /// each step, and is started again on the same phone.
    /// </summary>
    public sealed class TwoAccountsTests
    {
        private static readonly Guid Other = Guid.NewGuid();

        private PaperLogins _windows = null!;
        private Storage _store = null!;
        private string _folder = "";
        private bool _diesTidying;
        private readonly List<string> _said = new List<string>();
        private readonly List<Exception> _faults = new List<Exception>();

        [SetUp]
        public void NewPhone()
        {
            SignIn.Leave();
            _windows = new PaperLogins(LoginProvider.Apple, LoginProvider.Google);
            _store = new Storage();
            _said.Clear();
            _faults.Clear();
            _folder = Path.Combine(Path.GetTempPath(), "game-two-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void Clean()
        {
            _windows.Dispose();
            SignIn.Leave();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>The app once: from its start to its end.</summary>
        private sealed class Run : IDisposable
        {
            public Run(PaperMenu menu, LinkCalls links, StartFlow flow, DeviceAccount phone, LinkWatch watch) => (Menu, Links, Flow, Phone, Watch) = (menu, links, flow, phone, watch);

            public PaperMenu Menu { get; }
            public LinkCalls Links { get; }
            public StartFlow Flow { get; }
            public DeviceAccount Phone { get; }
            public LinkWatch Watch { get; }
            public Guid First { get; set; }
            public void Dispose() => Menu.Dispose();
        }

        /// <summary>A guest who plays, and whose login opens another account.</summary>
        private Run Start(Glass? glass = null)
        {
            DeviceAccount phone = null!;
            var watch = new LinkWatch(() => phone, new PlayDays(Path.Combine(_folder, "move-account"), _said.Add));
            var menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, MenuPagesPlaces.All().Concat(MoveAccountPage.Places(watch)).ToArray());
            menu.Player.WithMenuPages();
            var links = new LinkCalls(menu.Player);
            links.Add(Other, LoginProvider.Apple);
            _windows.There.Clear(); // the first start is not what is tested here
            var (flow, account) = App(menu.Server, menu.Desk.Server);
            phone = account;
            flow.RunAsync().GetAwaiter().GetResult();
            _windows.There.AddRange(LoginWindows.Both);
            Assert.AreEqual(StartStep.Ready, flow.Step);
            var run = new Run(menu, links, flow, phone, watch) { First = SignIn.Player };
            Assert.AreNotEqual(Other, run.First);
            menu.Desk.Start();
            menu.Pass(1000);
            watch.Tick(100, menu.Desk);
            menu.Pass(1000);
            return run;
        }

        /// <summary>The app started on this phone. Also once more, when it was killed.</summary>
        private (StartFlow, DeviceAccount) App(FakeServer server, GameConnection? connection = null)
        {
            (_store.Dead, _diesTidying) = (false, false);
            _store.DiesIn = int.MaxValue;
            SignIn.Leave();
            var account = new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _said.Add);
            var notes = new PhoneNotes(Path.Combine(_folder, "start"), _said.Add, file =>
            {
                if (_diesTidying) throw new Killed();
                File.Delete(file);
            }, new[] { "taps", "pulls", "result", "story", "move-account" }.Select(p => Path.Combine(_folder, p)).ToArray());
            var flow = new StartFlow(account, connection ?? server.Connect(new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => server.TimeMs, _said.Add)), _faults.Add, notes, () => server.TimeMs);
            flow.TellSignIn(() => true);
            return (flow, account);
        }

        private static void Tap(PaperMenu menu, params string[] ids)
        {
            foreach (var id in ids)
            {
                Assert.IsTrue(menu.Tap(id), id + " of " + string.Join(", ", menu.Ids));
                menu.Pass(1000);
            }
        }

        /// <summary>The login is taken, and the player wants to see both.</summary>
        private void LookAtBoth(Run run)
        {
            Tap(run.Menu, "Tabs/Menu", "Column/Linking", "Login/Apple/Do");
            Assert.AreEqual(Words(TextIds.Taken, ("login", "Apple")), run.Menu.Part("Box").Text2);
            Tap(run.Menu, "Yes");
            Assert.AreEqual("Two accounts", run.Menu.Part("Title").Text);
        }

        private static string Words(string id, params (string, object?)[] with) => PaperMenu.Words.Text(id, with);

        // Line 3

        [Test]
        public void NothingByAccident()
        {
            using var run = Start();
            var menu = run.Menu;
            LookAtBoth(run);
            Assert.AreEqual(("Player 111111", "Luna"), (menu.Part("Mine/Name").Text, menu.Part("Other/Name").Text));
            StringAssert.Contains("42", menu.Part("Other/Rank").Text);
            StringAssert.Contains("004242", menu.Part("Other/Rank").Text);
            Assert.AreEqual(("Bought crystals: 460", "Free crystals: 1,000"), (menu.Part("Mine/Line/0").Text, menu.Part("Mine/Line/1").Text));
            Assert.AreEqual(("Bought crystals: 0", "Free crystals: 12,340"), (menu.Part("Other/Line/0").Text, menu.Part("Other/Line/1").Text));
            Assert.AreEqual((2, 3), (menu.Ids.Count(i => i.StartsWith("Mine/Unit/", StringComparison.Ordinal)), menu.Ids.Count(i => i.StartsWith("Other/Unit/", StringComparison.Ordinal))));

            // Beside each other, and neither button says "this one".
            var (mine, other) = (menu.Place("Mine/Do"), menu.Place("Other/Do"));
            Assert.AreEqual((mine.Y, mine.Width, mine.Height), (other.Y, other.Width, other.Height));
            Assert.AreEqual((menu.Part("Mine/Do").Part, menu.Part("Mine/Do").Tint, menu.Part("Mine/Do").State), (menu.Part("Other/Do").Part, menu.Part("Other/Do").Tint, menu.Part("Other/Do").State));
            Assert.IsFalse(menu.Has("Main"));

            Tap(menu, "Mine/Do");
            Assert.IsTrue(menu.Has("Login/Apple/Do"), "stay here: back on the page");
            Assert.AreEqual((0, 0, run.First), (run.Links.Went.Count, run.Phone.Aside.Count, SignIn.Player));

            Tap(menu, "Login/Apple/Do", "Yes", "Other/Do");
            Assert.IsEmpty(run.Links.Went, "it asks once more");
            StringAssert.StartsWith("460 crystals that you bought stay", menu.Part("Box").Text2);
            StringAssert.Contains(Words(TextIds.SureOnly), menu.Part("Box").Text2, "no login opens the one of now");
            StringAssert.DoesNotContain(Words(TextIds.SureYounger), menu.Part("Box").Text2);
            Tap(menu, "Close");
            Assert.IsEmpty(run.Links.Went);
            Assert.IsNull(run.Phone.Next, "no key was made for nothing");
            menu.Tap("Other/Do");
            menu.Tap("Sure");
            menu.Pass(100);
            Assert.IsEmpty(run.Links.Went, "a second tap of the same finger is no yes");
        }

        /// <summary>What stays behind is named: the days of the card, payments on their way, and that the other account becomes younger.</summary>
        [Test]
        public void WhatStaysBehindIsNamed()
        {
            using var run = Start();
            run.Links.Mine = new AccountCard { Tag = 5, Rank = 1, HasBought = true, CardDays = 12, Ticket = true, OpenPayments = 1, CrystalsOwed = 30, Linked = new[] { LoginProvider.Google }, Name = "Moonwalker77" };
            run.Links.Other.DeletedAtMs = run.Menu.Server.TimeMs + 86_400_000;
            run.Links.Younger = true;
            LookAtBoth(run);
            var mine = string.Join("|", run.Menu.Ids.Where(i => i.StartsWith("Mine/Line/", StringComparison.Ordinal)).Select(i => run.Menu.Part(i).Text));
            foreach (var part in new[] { "Crystals owed: 30", "12 days left", "Unused choice ticket", "way: 1" }) StringAssert.Contains(part, mine);
            StringAssert.DoesNotContain("choice ticket", string.Join("|", run.Menu.Ids.Where(i => i.StartsWith("Other/Line/", StringComparison.Ordinal)).Select(i => run.Menu.Part(i).Text)), "the other one has none");
            StringAssert.Contains("To be deleted: 2026-12-26", string.Join("|", run.Menu.Ids.Where(i => i.StartsWith("Other/Line/", StringComparison.Ordinal)).Select(i => run.Menu.Part(i).Text)));
            Tap(run.Menu, "Other/Do");
            var text = run.Menu.Part("Box").Text2!;
            foreach (var part in new[] { Words(TextIds.SureDays, ("days", 12)), Words(TextIds.SureTicket), Words(TextIds.SurePayments, ("count", 1)), Words(TextIds.SureYounger), Words(TextIds.SureAside) }) StringAssert.Contains(part, text);
            StringAssert.DoesNotContain(Words(TextIds.SureOnly), text);

            // Without a ticket nobody speaks of one, neither beside the account nor in the question.
            NewPhone();
            using var none = Start();
            none.Links.Mine = new AccountCard { Tag = 5, Rank = 1, HasBought = true, CardDays = 12, Linked = new[] { LoginProvider.Google } };
            LookAtBoth(none);
            StringAssert.DoesNotContain("choice ticket", string.Join("|", none.Menu.Ids.Where(i => i.Contains("/Line/")).Select(i => none.Menu.Part(i).Text)));
            Tap(none.Menu, "Other/Do");
            StringAssert.Contains(Words(TextIds.SureDays, ("days", 12)), none.Menu.Part("Box").Text2!);
            StringAssert.DoesNotContain(Words(TextIds.SureTicket), none.Menu.Part("Box").Text2!);
        }

        /// <summary>A login that was taken off still opens the account of now for some days. Then "only this phone" would not be true.</summary>
        [Test]
        public void AKeptLoginIsNamedBeforeTheSwitch()
        {
            using var run = Start();
            run.Links.Add(run.First, LoginProvider.Google, "me", run.Menu.Server.TimeMs + 5 * 86_400_000L);
            run.Menu.Desk.Refresh();
            Tap(run.Menu, "Tabs/Menu", "Column/Linking");
            Assert.AreEqual(Words(TextIds.AboutKept, ("day", "2026-12-30")), run.Menu.Part("About").Text2);
            Tap(run.Menu, "Login/Apple/Do", "Yes");
            if (run.Menu.Has("Yes")) Tap(run.Menu, "Yes");
            Tap(run.Menu, "Other/Do");
            StringAssert.Contains(Words(TextIds.SureKept, ("day", "2026-12-30")), run.Menu.Part("Box").Text2);
            StringAssert.DoesNotContain(Words(TextIds.SureOnly), run.Menu.Part("Box").Text2);
        }

        [TestCase(AccountChoiceErrorCodes.Over)]
        [TestCase(AccountChoiceErrorCodes.Changed)]
        public void AChoiceThatIsOverChangesNothing(string code)
        {
            using var run = Start();
            LookAtBoth(run);
            run.Links.GoOnRefused = code;
            Tap(run.Menu, "Other/Do", "Sure");
            Assert.AreEqual(Words("refused." + code), run.Menu.Part("Box").Text2);
            Tap(run.Menu, "Close");
            Assert.IsTrue(run.Menu.Has("Login/Apple/Do"), "and back to where it begins");
            Assert.IsNull(run.Phone.Next);
            Assert.AreEqual(run.First, SignIn.Player);
            run.Links.GoOnRefused = null;
            Tap(run.Menu, "Login/Apple/Do", "Yes", "Other/Do", "Sure");
            Assert.AreEqual(Other, SignIn.Player);
            Assert.AreEqual(2, run.Links.Went.Select(w => Convert.ToBase64String(w.DeviceSecret)).Distinct().Count(), "a fresh key for each try (from the review of T-117)");
        }

        // Line 4

        /// <summary>There, back, and there again. At each moment every key on the phone opens the account that the phone says.</summary>
        [Test]
        public async Task ThereAndBack()
        {
            using var run = Start();
            LookAtBoth(run);
            Tap(run.Menu, "Other/Do", "Sure");
            Assert.AreEqual((Other, StartStep.Ready), (SignIn.Player, run.Flow.Step));
            var aside = run.Phone.Aside.Single();
            Assert.AreEqual((run.First, 111111), (aside.Player, aside.Tag));
            KeysAreRight(run);

            var (flow, phone) = App(run.Menu.Server);
            await flow.RunAsync();
            Assert.AreEqual((Other, run.First), (SignIn.Player, phone.Aside.Single().Player), "also after a new start");

            Assert.IsTrue(phone.GoBack(run.First, Other, 4242, "Luna", 9));
            await Settled(flow);
            Assert.AreEqual((run.First, StartStep.Ready, "Luna", Other), (SignIn.Player, flow.Step, phone.Aside.Single().Name, phone.Aside.Single().Player));
            KeysAreRight(run.Menu.Server, phone);
        }

        /// <summary>The menu offers the way back, asks, and leads there. Also to a player for whom nothing can be linked any more.</summary>
        [Test]
        public void TheMenuLeadsBack([Values(false, true)] bool closed)
        {
            using var run = Start();
            _ = run.Phone.NextForSwitch(run.First, Guid.NewGuid(), null, 77, "Kim");
            // As if this phone had come from there: the account of now is the other one.
            run.Menu.Server.LetIn(run.Phone.Next!.Secret, Other);
            Assert.IsTrue(run.Phone.Arrive(Other, run.Menu.Server.TimeMs));
            Settled(run.Flow).GetAwaiter().GetResult();
            Assert.AreEqual(Other, SignIn.Player);
            if (closed) (run.Links.Closed, _) = (PrivacyErrorCodes.NotForThisAccount, run.Links.Logins.RemoveAll(_ => true));
            run.Watch.Tick(100, run.Menu.Desk);
            run.Menu.Pass(1000);
            Tap(run.Menu, "Tabs/Menu", "Column/Linking");
            StringAssert.Contains("Kim #000077", run.Menu.Part("Aside/" + run.First).Text2);
            Assert.AreEqual(!closed, run.Menu.Has("About"), "nothing to link, but a way back");
            run.Menu.Scroll(2000);
            Tap(run.Menu, "Aside/" + run.First + "/Do", "Close");
            Assert.AreEqual(Other, SignIn.Player);
            Tap(run.Menu, "Aside/" + run.First + "/Do", "Sure");
            Assert.AreEqual(run.First, SignIn.Player);
            Assert.AreEqual(Other, run.Phone.Aside.Single().Player);
        }

        /// <summary>
        /// The app is killed before and after each write of the keys, before and after the server did it, and in the middle of the tidying up. Whatever was done
        /// by then, after the next start both keys are there and open their accounts, and no guest was made.
        /// </summary>
        [Test]
        public async Task NoKeyIsLost()
        {
            var seen = new HashSet<string>();
            foreach (var kill in Enumerable.Range(1, 12).Select(i => "write " + i).Concat(new[] { "before the server", "after the server", "tidying up", "the next login" }))
            {
                NewPhone();
                using var run = Start();
                Put("taps/1.taps");
                LookAtBoth(run);
                if (kill.StartsWith("write ", StringComparison.Ordinal)) _store.DiesIn = int.Parse(kill.Substring(6), System.Globalization.CultureInfo.InvariantCulture);
                var (server, killed) = (run.Menu.Server, false);
                if (kill == "before the server" || kill == "after the server" || kill == "the next login")
                {
                    if (kill == "after the server") server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
                    if (kill == "the next login") server.Accidents.Enqueue(FakeServer.Accident.None);
                    for (var i = 0; i < 40; i++) server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
                }
                _diesTidying = kill == "tidying up";
                run.Menu.Tap("Other/Do");
                run.Menu.Pass(1000);
                try { run.Menu.Tap("Sure"); }
                catch (Killed) { }
                run.Menu.Pass(1000);
                killed = _store.Dead || server.Accidents.Count > 0 || kill == "tidying up";
                server.Accidents.Clear();
                run.Menu.Faults.Clear();
                if (!killed)
                {
                    Assert.IsTrue(kill.StartsWith("write ", StringComparison.Ordinal), kill);
                    continue; // there are no more writes than that
                }
                seen.Add(kill);

                _faults.Clear();
                var (flow, phone) = App(server);
                await flow.RunAsync();
                Assert.AreEqual(StartStep.Ready, flow.Step, kill);
                Assert.IsEmpty(_faults, kill);
                Assert.IsFalse(File.Exists(Path.Combine(_folder, "taps/1.taps")) && SignIn.Player == Other, kill + ": nothing of the first one under the other");
                // Either nothing has happened, or all of it.
                var all = new[] { SignIn.Player }.Concat(phone.Aside.Select(a => a.Player)).ToArray();
                CollectionAssert.Contains(all, run.First, kill + ": the first one is still there");
                if (run.Links.Went.Count > 0) Assert.AreEqual((Other, run.First), (SignIn.Player, phone.Aside.Single().Player), kill + ": the server did it, so the phone goes on with it");
                Assert.IsNull(phone.Next, kill);
                KeysAreRight(server, phone);

                (flow, phone) = App(server);
                await flow.RunAsync();
                CollectionAssert.AreEquivalent(all, new[] { SignIn.Player }.Concat(phone.Aside.Select(a => a.Player)), kill + ": and it stays like that");
            }
            Assert.That(seen.Count(s => s.StartsWith("write ", StringComparison.Ordinal)), Is.GreaterThanOrEqualTo(4), "two writes at least, each killed before and after");
            CollectionAssert.IsSupersetOf(seen, new[] { "before the server", "after the server", "tidying up", "the next login" });
        }

        /// <summary>The way back is one write. Killed before it nothing has happened, and after it the other account is there.</summary>
        [Test]
        public async Task KilledOnTheWayBack([Values(1, 2, 3, 4)] int write)
        {
            using var run = Start();
            LookAtBoth(run);
            Tap(run.Menu, "Other/Do", "Sure");
            _store.DiesIn = write;
            try { run.Phone.GoBack(run.First, Other, 4242, "Luna", 9); }
            catch (Killed) { }
            _faults.Clear();
            var (flow, phone) = App(run.Menu.Server);
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
            CollectionAssert.AreEquivalent(new[] { run.First, Other }, new[] { SignIn.Player, phone.Aside.Single().Player });
            Assert.AreEqual(write == 1 ? Other : run.First, SignIn.Player);
            KeysAreRight(run.Menu.Server, phone);
        }

        /// <summary>The app ended after the yes, and the choice ran out before the next start, or the server had a fault. The guest plays on, and is not asked for ever.</summary>
        [Test]
        public async Task AnUnfinishedSwitchStopsNobody([Values(AccountChoiceErrorCodes.Over, AccountChoiceErrorCodes.Changed, ErrorCodes.RequestIdReused, ErrorCodes.Internal)] string code)
        {
            using var run = Start();
            Assert.IsNotNull(run.Phone.NextForSwitch(run.First, Guid.NewGuid(), null, 1, ""));
            run.Links.GoOnRefused = code;
            var (flow, phone) = App(run.Menu.Server);
            await flow.RunAsync();
            Assert.AreEqual((StartStep.Ready, run.First), (flow.Step, SignIn.Player));
            Assert.AreEqual(code == ErrorCodes.Internal, phone.Next != null, "a fault is no answer, so the next start asks again");
        }

        /// <summary>A fault of the server is no answer: it may have done it. The new key stays, and the next start asks the same again.</summary>
        [Test]
        public async Task AFaultOfTheServerKeepsTheKey()
        {
            using var run = Start();
            LookAtBoth(run);
            run.Links.GoOnRefused = ErrorCodes.Internal;
            Tap(run.Menu, "Other/Do", "Sure");
            Assert.IsNotNull(run.Phone.Next);
            run.Menu.Faults.Clear();
            run.Links.GoOnRefused = null;
            var (flow, phone) = App(run.Menu.Server);
            await flow.RunAsync();
            Assert.AreEqual((Other, run.First), (SignIn.Player, phone.Aside.Single().Player));
        }

        /// <summary>The new key was made for a switch of somebody who does not play here any more. It is no switch of this one.</summary>
        [Test]
        public async Task AKeyOfAnotherPlayerSwitchesNobody()
        {
            using var run = Start();
            Assert.IsNotNull(run.Phone.NextForSwitch(Guid.NewGuid(), Guid.NewGuid(), null, 1, ""));
            var (flow, phone) = App(run.Menu.Server);
            await flow.RunAsync();
            Assert.AreEqual((StartStep.Ready, run.First, 0), (flow.Step, SignIn.Player, run.Links.Went.Count));
            Assert.IsNull(phone.Next);
        }

        /// <summary>The app ended right after the switch, and there is no network now. What waited for the first account is off the phone before anybody signs in.</summary>
        [Test]
        public async Task WhatWaitedGoesBeforeTheLogin()
        {
            using var run = Start();
            var server = run.Menu.Server;
            var next = run.Phone.NextForSwitch(run.First, Guid.NewGuid(), null, 1, "")!;
            server.LetIn(next.Secret, Other);
            _store.DiesIn = 2;
            try { run.Phone.Arrive(Other, 1); }
            catch (Killed) { }
            var waiting = new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => server.TimeMs, _said.Add);
            waiting.Keep(Guid.NewGuid(), run.First, "/IDailyService/Open", new byte[] { 1 });
            waiting.Keep(Guid.NewGuid(), run.First, WaitingRequests.AgeCall, new byte[] { 1 });
            Assert.AreEqual(2, Files().Count(f => f.StartsWith("waiting/", StringComparison.Ordinal)));
            server.Offline = true;
            var (flow, _) = App(server);
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step);
            Assert.AreEqual(0, Files().Count(f => f.StartsWith("waiting/", StringComparison.Ordinal)));
        }

        /// <summary>The month of birth of the account of now has not reached the server yet. It would land on the other one, so the way back waits.</summary>
        [Test]
        public void TheWayBackWaitsForTheAge()
        {
            using var run = Start();
            _ = run.Phone.NextForSwitch(run.First, Guid.NewGuid(), null, 77, "Kim");
            run.Menu.Server.LetIn(run.Phone.Next!.Secret, Other);
            Assert.IsTrue(run.Phone.Arrive(Other, 1));
            Settled(run.Flow).GetAwaiter().GetResult();
            run.Watch.Tick(100, run.Menu.Desk);
            run.Menu.Pass(1000);
            Tap(run.Menu, "Tabs/Menu", "Column/Linking");
            run.Menu.Server.Offline = true;
            try { run.Menu.Desk.Server.Service<IPrivacyService>().AnswerAge(new AnswerAgeRequest { RequestId = Guid.NewGuid(), Year = 1990, Month = 1, Salt = new byte[32] }).GetAwaiter().GetResult(); }
            catch (RpcException) { }
            run.Menu.Server.Offline = false;
            Assert.IsTrue(run.Menu.Desk.Server.IsAgeWaiting);
            run.Menu.Scroll(2000);
            Tap(run.Menu, "Aside/" + run.First + "/Do");
            Assert.AreEqual(Words(TextIds.AsideAge), run.Menu.Part("Box").Text2);
            Assert.AreEqual(Other, SignIn.Player);
        }

        /// <summary>The phone keeps no key now: nothing goes to the server, and the player reads why.</summary>
        [Test]
        public void ALockedPhoneChangesNothing()
        {
            using var run = Start();
            LookAtBoth(run);
            _store.Problem = "locked";
            Tap(run.Menu, "Other/Do", "Sure");
            Assert.AreEqual(Words(TextIds.PhoneLocked), run.Menu.Part("Box").Text2);
            Assert.IsEmpty(run.Links.Went);
        }

        /// <summary>No key is thrown away for a further account, however many there are.</summary>
        [Test]
        public void TheRingIsFullOneDay()
        {
            using var run = Start();
            for (var i = 0; i < DeviceAccount.MostAside; i++)
            {
                var next = run.Phone.NextForSwitch(Guid.NewGuid(), Guid.NewGuid(), null, i, "Name " + i)!;
                run.Menu.Server.LetIn(next.Secret, Guid.NewGuid());
                Assert.IsTrue(run.Phone.Arrive(run.Menu.Server.Opens(next.Secret)!.Value, i));
            }
            Assert.IsNull(run.Phone.NextForSwitch(Guid.NewGuid(), Guid.NewGuid(), null, 0, ""));
            Assert.AreEqual(Enumerable.Range(0, DeviceAccount.MostAside).Reverse().ToArray(), run.Phone.Aside.Select(a => a.Tag).ToArray(), "the newest first, and all of them");
            Assert.That(_store.Secret!.Length, Is.LessThan(4096), "KeychainSecretStore.Room, DeviceSecretStore.LONGEST");
        }

        // Line 5

        /// <summary>
        /// Files, notes, waiting requests, answers that are still on their way and the pages: nothing of the first account is there under the other one, and nothing of it
        /// goes out with the session of the other one.
        /// </summary>
        [Test]
        public async Task NothingLeaksOver()
        {
            Put("start/age-band.txt", "YoungTeen");
            using var run = Start();
            var (menu, server) = (run.Menu, run.Menu.Server);
            foreach (var file in new[] { "taps/1.taps", "pulls/1.pull", "result/1.result", "story/seen.txt" }) Put(file);
            Put("comfort.json");
            // A deletion of the first one waits, and a request had no answer.
            run.Menu.Desk.Server.AccountEndsAtMs = server.TimeMs + 30L * 86_400_000;
            server.Offline = true;
            var lost = new OpenDailyRequest { RequestId = Guid.NewGuid() };
            try { await menu.Desk.Server.Service<IDailyService>().Open(lost); }
            catch (RpcException) { }
            server.Offline = false;
            LookAtBoth(run);

            var left = new List<bool>();
            void Follow()
            {
                left.Add(SignIn.IsIn);
                if (!SignIn.IsIn) menu.Desk.End(); // MenuRoot
            }
            SignIn.Changed += Follow;
            var before = server.Arrived.Count;
            Tap(menu, "Other/Do");
            menu.Tap("Sure");
            SignIn.Changed -= Follow;

            Assert.AreEqual(new[] { false, true }, left.ToArray(), "the menus end before the other one comes");
            Assert.AreEqual(Other, SignIn.Player);
            Assert.AreEqual(Other, run.Flow.State!.PlayerId);
            Assert.AreEqual(new[] { "account.txt", "comfort.json", "start/age-band.txt" }, Files(), "the settings and the age band are the phone's");
            Assert.AreEqual(("YoungTeen", PlayerAgeBand.YoungTeen), (File.ReadAllText(Path.Combine(_folder, "start/age-band.txt")), run.Links.Went.Single().PhoneSays!.Value), "and the server hears it");
            Assert.AreEqual(Other.ToString(), File.ReadAllText(Path.Combine(_folder, "account.txt")));
            Assert.IsNull(run.Menu.Desk.Server.AccountEndsAtMs);
            var after = server.Arrived.Skip(before).ToArray();
            var login = Array.FindIndex(after, a => a.Call == GameConnection.LoginCall);
            Assert.IsTrue(after.Skip(login).All(a => a.Call != "/IDailyService/Open" || MessagePackSerializer.Deserialize<OpenDailyRequest>(a.Bytes).RequestId != lost.RequestId), "what the first one had waiting is not sent for the other");
            Assert.AreEqual(1, after.Skip(login + 1).Select(a => a.Token).Distinct().Count(), "one session, that of the other one");
        }

        /// <summary>An answer for the first account that comes after the switch goes to nobody.</summary>
        [Test]
        public async Task ALateAnswerGoesToNobody()
        {
            using var run = Start();
            var (server, connection) = (run.Menu.Server, run.Menu.Desk.Server);
            var gate = new TaskCompletionSource<bool>();
            server.Slow = () => gate.Task;
            var late = connection.Service<IPlayerService>().GetState().ResponseAsync;
            server.Slow = () => Task.CompletedTask;
            var next = run.Phone.NextForSwitch(run.First, Guid.NewGuid(), null, 1, "")!;
            server.LetIn(next.Secret, Other);
            Assert.IsTrue(run.Phone.Arrive(Other, 1));
            await Settled(run.Flow);
            gate.SetResult(true);
            try
            {
                await late;
                Assert.Fail("somebody got the state of the account before");
            }
            catch (RpcException e) { Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(e)); }
            Assert.AreEqual(Other, SignIn.Player);
        }

        /// <summary>The network goes right after the switch, so nobody can sign in yet. The first account is out all the same: nothing goes out with its session.</summary>
        [Test]
        public async Task WithoutANetworkTheFirstOneIsOutToo()
        {
            using var run = Start();
            var (server, connection) = (run.Menu.Server, run.Menu.Desk.Server);
            var next = run.Phone.NextForSwitch(run.First, Guid.NewGuid(), null, 1, "")!;
            server.LetIn(next.Secret, Other);
            server.Offline = true;
            Assert.IsTrue(run.Phone.Arrive(Other, 1));
            await Settled(run.Flow);
            Assert.AreEqual((StartStep.Offline, false, Guid.Empty), (run.Flow.Step, SignIn.IsIn, connection.Player));
            server.Offline = false;
            var before = server.Arrived.Count;
            try { await connection.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() }); }
            catch (InvalidOperationException) { }
            Assert.AreEqual(before, server.Arrived.Count);
            await run.Flow.RunAsync();
            Assert.AreEqual((StartStep.Ready, Other), (run.Flow.Step, SignIn.Player));
        }

        /// <summary>The app comes back to the front, asks for the state, and at that moment the switch comes. What the old question brings does not stay.</summary>
        [Test]
        public async Task ASwitchBesideARefresh([Values(1, 2, 3)] int answers)
        {
            using var run = Start();
            var server = run.Menu.Server;
            var held = new Queue<TaskCompletionSource<bool>>();
            server.Slow = () =>
            {
                var gate = new TaskCompletionSource<bool>();
                held.Enqueue(gate);
                return gate.Task;
            };
            var refresh = run.Flow.RefreshAsync();
            for (var i = 1; i < answers && held.Count > 0; i++) held.Dequeue().SetResult(true);
            var next = run.Phone.NextForSwitch(run.First, Guid.NewGuid(), null, 1, "")!;
            server.LetIn(next.Secret, Other);
            Assert.IsTrue(run.Phone.Arrive(Other, 1));
            server.Slow = () => Task.CompletedTask;
            while (held.Count > 0) held.Dequeue().SetResult(true);
            await refresh;
            await Settled(run.Flow);
            Assert.AreEqual((StartStep.Ready, Other, Other), (run.Flow.Step, SignIn.Player, run.Flow.State!.PlayerId));
            Assert.IsEmpty(_faults);
        }

        /// <summary>An account that was set aside is deleted on another phone. Going back says so, and does not pass a new guest off as it.</summary>
        [Test]
        public async Task AnAccountAsideThatIsGone()
        {
            using var run = Start();
            var guest = _store.Secret!;
            LookAtBoth(run);
            Tap(run.Menu, "Other/Do", "Sure");
            run.Menu.Server.SignOut(guest);
            Assert.IsTrue(run.Phone.GoBack(run.First, Other, 1, "", 1));
            await Settled(run.Flow);
            Assert.AreEqual((StartStep.NewGame, true), (run.Flow.Step, run.Flow.IsUnasked));
            await run.Flow.GoOn();
            Assert.AreEqual(StartStep.Ready, run.Flow.Step);
            Assert.AreEqual(Other, run.Phone.Aside.Single().Player);
            await run.Flow.RunAsync();
            Assert.AreEqual(StartStep.Ready, run.Flow.Step, "it is said once");
        }

        /// <summary>A deletion of the account in use takes nothing from one that was set aside.</summary>
        [Test]
        public void ADeletionLeavesTheOneAside()
        {
            using var run = Start();
            LookAtBoth(run);
            Tap(run.Menu, "Other/Do", "Sure");
            Assert.IsTrue(run.Phone.Forget());
            var phone = new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _said.Add);
            Assert.AreEqual(SecretState.Found, phone.Open().State);
            Assert.AreEqual((run.First, true), (phone.Aside.Single().Player, phone.KnownPlayer == null));
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                NewPhone();
                using var run = Start(glass);
                run.Links.Mine.CardDays = 12;
                run.Links.Mine.Name = "ÆÆÆÆÆÆÆÆÆÆÆÆ";
                Tap(run.Menu, "Tabs/Menu", "Column/Linking", "Login/Apple/Do");
                run.Menu.WritePieces("Move-Taken", name);
                Tap(run.Menu, "Yes");
                run.Menu.WritePieces("Move-Two", name);
                run.Links.Younger = true;
                run.Links.Mine.Ticket = run.Links.Other.Ticket = true;
                (run.Links.Other.CrystalsOwed, run.Links.Other.CardDays, run.Links.Other.OpenPayments, run.Links.Other.DeletedAtMs) = (12_345, 365, 12, run.Menu.Server.TimeMs);
                Tap(run.Menu, "Mine/Do", "Login/Apple/Do", "Yes");
                run.Menu.WritePieces("Move-TwoFull", name);
                Tap(run.Menu, "Mine/Do", "Login/Apple/Do", "Yes", "Other/Do");
                run.Menu.WritePieces("Move-Sure", name);
                Tap(run.Menu, "Sure");
                run.Menu.Desk.Refresh();
                run.Watch.Tick(100, run.Menu.Desk);
                run.Menu.Pass(1000);
                run.Menu.Desk.Go("Linking");
                run.Menu.Pass(1000);
                run.Menu.Scroll(500);
                run.Menu.WritePieces("Move-Aside", name);
                run.Menu.Desk.Go("PlayerNowhere");
            }
        }

        private void KeysAreRight(Run run) => KeysAreRight(run.Menu.Server, run.Phone);

        /// <summary>Each key opens at the server whom the phone says. The secrets are read as a thief would have to: out of the storage.</summary>
        private void KeysAreRight(FakeServer server, DeviceAccount phone)
        {
            var bytes = _store.Secret!;
            Guid? OpenedBy(int at) => server.Opens(bytes.AsSpan(at, DeviceAccount.SecretBytes).ToArray());
            var opened = bytes.Length == DeviceAccount.SecretBytes ? new[] { OpenedBy(0) } : Enumerable.Range(0, bytes.Length - DeviceAccount.SecretBytes + 1).Select(OpenedBy).Where(p => p != null).ToArray();
            CollectionAssert.AreEquivalent(new[] { SignIn.Player }.Concat(phone.Aside.Select(a => a.Player)).ToArray(), opened);
        }

        private static async Task Settled(StartFlow flow)
        {
            for (var i = 0; i < 1000 && (flow.Step == StartStep.Connecting || flow.Step == StartStep.LoggingIn); i++) await Task.Delay(1);
        }

        private string[] Files() => Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Select(f => f.Substring(_folder.Length + 1).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToArray();

        private void Put(string file, string text = "something")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_folder, file))!);
            File.WriteAllText(Path.Combine(_folder, file), text);
        }

        private sealed class Killed : Exception { }

        /// <summary>The secure storage of a phone, one write in one step. The app can be killed before a write (odd numbers of DiesIn) and right after it (even ones).</summary>
        private sealed class Storage : ISecretStore
        {
            public byte[]? Secret { get; private set; }
            public string? Problem { get; set; }
            public int DiesIn { get; set; } = int.MaxValue;
            public bool Dead { get; set; }

            public SecretRead Read() => Dead ? throw new Killed() : Secret != null ? SecretRead.Found(Secret) : new SecretRead(SecretState.None);

            public string? SetAsideUnreadable() => throw new AssertionException("it can be read");

            public string? Save(byte[] secret, bool replace)
            {
                if (Dead) throw new Killed();
                if (Problem != null) return Problem;
                if (Secret != null && !replace) return "there is one already";
                Die();
                Secret = secret;
                Die();
                return null;
            }

            private void Die()
            {
                if (--DiesIn > 0) return;
                Dead = true;
                throw new Killed();
            }
        }
    }
}
