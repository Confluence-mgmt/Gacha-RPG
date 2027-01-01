using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using Game.Strings;
using Game.UiKit;
using Game.UiKit.Tests;
using Grpc.Core;
using NUnit.Framework;

namespace Game.Boot.Tests
{
    /// <summary>
    /// The way from the start to Home, with the real net code, the real texts and a stand-in for the network. In dotnet and in
    /// Unity. With the scenes and the buttons: BootSceneTests. Against the real server: client/Dotnet/ServerTests.
    /// </summary>
    public sealed class BootFlowTests
    {
        private readonly List<string> _missing = new List<string>();
        private readonly List<StartStep> _steps = new List<StartStep>();
        private StringTable _texts = null!;
        private FakeServer _server = null!;
        private FakeSecretStore _store = null!;
        private GameConnection _connection = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            LoginWindows.Use(null); // no window for a sign-in on this phone, so a new one makes a guest at once. The editor has its stand-ins: FirstStartTests
            _missing.Clear();
            _steps.Clear();
            _texts = WordFiles.LoadAsync(WordFiles.In(Repo()), f => Task.FromResult(File.ReadAllText(Path.Combine(Repo(), f))), _missing.Add).Result;
            _server = new FakeServer();
            _store = new FakeSecretStore();
            _folder = Path.Combine(Path.GetTempPath(), "game-boot-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public async Task ShowsServerValue()
        {
            _server.Rank = 12;
            var flow = App();
            await flow.RunAsync();

            Assert.AreEqual(new[] { StartStep.Connecting, StartStep.LoggingIn, StartStep.Ready }, _steps);
            Assert.AreEqual(new[] { "Login", "GetPrivacy", "Open", "GetState" }, _server.Calls, "Open comes after each login");
            Assert.AreEqual(12, flow.State!.PlayerRank);
            StringAssert.StartsWith("2026-12-25 15:03:0", Time(flow));
            Assert.AreEqual(_server.TimeMs, flow.Daily!.ServerTimeMs);
            Assert.AreEqual(flow.State.PlayerId, flow.OldPlayer, "the note for the next phone");
        }

        [Test]
        public async Task TheNextStartIsTheSamePlayer()
        {
            var first = App();
            await first.RunAsync();
            var second = App();
            await second.RunAsync();
            Assert.AreEqual(first.State!.PlayerId, second.State!.PlayerId);
            Assert.AreEqual(1, _server.Players);
        }

        [Test]
        public async Task OfflineThenRetry()
        {
            _server.Offline = true;
            var flow = App();
            await flow.RunAsync();

            var page = Page(flow);
            Assert.AreEqual(StartStep.Offline, flow.Step);
            Assert.AreEqual("No connection", page.Title);
            Assert.AreEqual("Retry", page.Retry);
            Assert.IsNull(page.StartNew);

            await flow.RunAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step, "still no network");

            _server.Offline = false;
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
            Assert.AreEqual(1, _server.Players);
        }

        [Test]
        public async Task ALostAnswerOfOpenIsSentAgainAfterRetry()
        {
            _server.Accidents.Enqueue(FakeServer.Accident.None);
            _server.Accidents.Enqueue(FakeServer.Accident.None);
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step);

            await flow.RunAsync();

            Assert.AreEqual(StartStep.Ready, flow.Step);
            Assert.AreEqual(new[] { "Login", "GetPrivacy", "Open", "Login", "Open", "GetPrivacy", "Open", "GetState" }, _server.Calls);
            Assert.AreEqual(_server.Arrived[2].Bytes, _server.Arrived[4].Bytes);
            Assert.AreNotEqual(_server.Arrived[2].Bytes, _server.Arrived[6].Bytes, "a new login needs an Open of its own");
        }

        [Test]
        public Task AnOldAppIsToldToUpdate() => IsToldToUpdate(FakeServer.Accident.UpdateNeeded);

        [Test]
        public Task AnAppWhoseCallsAreGoneIsToldToUpdate() => IsToldToUpdate(FakeServer.Accident.UnknownCall);

        private async Task IsToldToUpdate(FakeServer.Accident accident)
        {
            _server.Accidents.Enqueue(accident);
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual(StartStep.UpdateNeeded, flow.Step);
            var page = Page(flow, hasStorePage: true);
            Assert.AreEqual("Update required", page.Title);
            Assert.AreEqual("Update", page.Update);
            Assert.AreEqual("Retry", page.Retry, "always a way on");
            Assert.IsNull(Page(flow).Update, "a button that leads nowhere");
            Assert.AreEqual("Retry", Page(flow).Retry);
        }

        [Test]
        public async Task AFaultInTheServerIsNotCalledOffline()
        {
            _server.Accidents.Enqueue(FakeServer.Accident.Fault);
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Trouble, flow.Step);
            Assert.AreEqual("Something went wrong", Page(flow).Title);
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
        }

        [Test]
        public async Task ALockedPhoneWaitsAndKeepsTheAccount()
        {
            await App().RunAsync();
            _store.Trouble = SecretState.Later;
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual(StartStep.SecretLater, flow.Step);
            Assert.IsNull(Page(flow).StartNew);
            await flow.StartAnewAsync();
            Assert.AreEqual(StartStep.SecretLater, flow.Step, "there is no way to a new account from here");

            _store.Trouble = null;
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
            Assert.AreEqual(1, _server.Players);
        }

        /// <summary>Some phones say "later" for a key that is broken for good. The app cannot know it, so the player decides.</summary>
        [Test]
        public async Task AfterThreeClosedDoorsThePlayerMayGiveUp()
        {
            var before = App();
            await before.RunAsync();
            var player = before.State!.PlayerId;
            _store.Trouble = SecretState.Later;
            _store.Saves.Clear();
            var flow = App();
            for (var tries = 1; tries <= 3; tries++)
            {
                await flow.RunAsync();
                Assert.AreEqual(StartStep.SecretLater, flow.Step);
                Assert.AreEqual(tries == 3, Page(flow).GiveUp != null, "try " + tries);
                if (tries == 3) break;
                flow.GiveUp();
                Assert.AreEqual(StartStep.SecretLater, flow.Step, "too early");
            }

            flow.GiveUp();
            Assert.AreEqual(StartStep.SecretLost, flow.Step);
            StringAssert.Contains("has not opened", Page(flow).Body);
            StringAssert.Contains(player.ToString(), Page(flow).Body);
            Assert.IsEmpty(_store.Saves, "only a question so far");

            await flow.RunAsync();
            Assert.AreEqual(StartStep.SecretLater, flow.Step, "Retry asks the phone again");
            await flow.StartAnewAsync();
            Assert.IsEmpty(_store.Saves);

            flow.GiveUp();
            await flow.StartAnewAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
            Assert.AreNotEqual(player, flow.State!.PlayerId);
            Assert.AreEqual(new[] { true }, _store.Saves);
        }

        /// <summary>The player gave up, tried once more, and now the phone does say that the key is gone: the words follow.</summary>
        [Test]
        public async Task AfterGivingUpRetryStartsFromTheBeginning()
        {
            _store.Trouble = SecretState.Later;
            var flow = App();
            for (var tries = 0; tries < 3; tries++) await flow.RunAsync();
            flow.GiveUp();
            Assert.IsTrue(flow.GaveUp);
            _store.Trouble = SecretState.Lost;
            await flow.RunAsync();
            Assert.IsFalse(flow.GaveUp);
            StringAssert.Contains("is gone", Page(flow).Body);
        }

        [Test]
        public async Task ADoorThatOpensStartsTheCountAnew()
        {
            var flow = App();
            _store.Trouble = SecretState.Later;
            await flow.RunAsync();
            await flow.RunAsync();
            _store.Trouble = null;
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
            _server.Offline = true;
            await flow.RefreshAsync();
            _store.Trouble = SecretState.Later;
            await flow.RunAsync();
            Assert.IsFalse(flow.CanGiveUp);
        }

        /// <summary>The session ends while a feature talks to the server. The daily screen is opened again without a word.</summary>
        [Test]
        public async Task ALoginInTheMiddleOfTheGameIsFollowedByOpen()
        {
            var flow = App();
            await flow.RunAsync();
            _server.EndSession();
            _server.TimeMs += 1000;
            var opened = new TaskCompletionSource<bool>();
            flow.Changed += () => opened.TrySetResult(true);

            await _connection.Service<IPlayerService>().GetState();
            Assert.AreSame(opened.Task, await Task.WhenAny(opened.Task, Task.Delay(10_000)), "nobody opened it");

            CollectionAssert.AreEquivalent(new[] { "Login", "GetPrivacy", "Open", "GetState", "GetState", "Login", "GetState", "Open" }, _server.Calls);
            Assert.AreEqual(_server.TimeMs, flow.Daily!.ServerTimeMs);
            Assert.AreEqual(StartStep.Ready, flow.Step);
        }

        /// <summary>The session ends once more while the answer of Open is on its way. That answer belongs to the login before, so Open is still due.</summary>
        [Test]
        public async Task ALoginWhileOpenIsOnItsWayIsNotMissed()
        {
            var flow = App();
            await flow.RunAsync();
            var gate = new TaskCompletionSource<bool>();
            _server.Slow = () => _server.Calls.Last() == "Open" ? gate.Task : Task.CompletedTask;
            _server.EndSession();
            var refresh = flow.RefreshAsync();
            Assert.AreEqual((2, "Open"), (_server.Calls.Count(c => c == "Login"), _server.Calls.Last()), "its answer is on its way");
            _server.EndSession();
            await _connection.Service<IPlayerService>().GetState();
            Assert.AreEqual((3, 2), (_server.Calls.Count(c => c == "Login"), _server.Calls.Count(c => c == "Open")));
            gate.SetResult(true);
            await refresh;
            Assert.AreEqual((3, 3), (_server.Calls.Count(c => c == "Login"), _server.Calls.Count(c => c == "Open")), "one after each login");
            Assert.AreEqual(StartStep.Ready, flow.Step);
        }

        [Test]
        public async Task ARefreshThatHadToLogInOpensOnce()
        {
            var flow = App();
            await flow.RunAsync();
            _server.EndSession();
            await flow.RefreshAsync();
            Assert.AreEqual(new[] { "Login", "GetPrivacy", "Open", "GetState", "GetState", "Login", "GetState", "Open" }, _server.Calls);
            await flow.RefreshAsync();
            Assert.AreEqual("GetState", _server.Calls.Last());
        }

        /// <summary>The account was deleted. The first page stands in front of whatever is there, and only Start leads on from it.</summary>
        [Test]
        public async Task ADeletedAccountComesToTheFirstPage([Values(false, true)] bool answerLost)
        {
            Deletes();
            var flow = App();
            await flow.RunAsync();
            if (answerLost)
                for (var i = 0; i < 4; i++) _server.Accidents.Enqueue(i == 0 ? FakeServer.Accident.LostAnswer : FakeServer.Accident.LostOnTheWay);
            _steps.Clear();
            await DeleteAsync();
            Assert.AreEqual(!answerLost, _connection.IsSignedOut);
            await flow.RefreshAsync();
            Assert.IsTrue(_connection.IsSignedOut);
            CollectionAssert.DoesNotContain(_steps, StartStep.Trouble);
            var page = answerLost ? StartStep.AccountUnsure : StartStep.AccountGone;
            Assert.AreEqual(page, flow.Step);
            _steps.Clear();
            await flow.RefreshAsync();
            Assert.IsEmpty(_steps, "nothing is asked and nothing is shown anew");
            Assert.AreEqual(page, flow.Step);
            Assert.AreEqual(0, _server.Players);

            await flow.StartAsync();
            if (answerLost)
            {
                Assert.AreEqual(StartStep.NewGame, flow.Step);
                await flow.GoOn();
            }
            Assert.AreEqual(StartStep.Ready, flow.Step);
            await flow.RefreshAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
            Assert.AreEqual(1, _server.Players);
        }

        /// <summary>Without a network the start screen came in front meanwhile. Retry finds out that the account is gone, and leads to the first page.</summary>
        [Test]
        public async Task RetryAfterADeletionLeadsToTheFirstPage()
        {
            Deletes();
            var flow = App();
            await flow.RunAsync();
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            await DeleteAsync();
            _server.Offline = true;
            await flow.RefreshAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step);
            _server.Offline = false;
            await flow.RunAsync();
            Assert.AreEqual((StartStep.AccountUnsure, 0), (flow.Step, _server.Players));
            Assert.IsTrue(_connection.IsSignedOut);
        }

        private void Deletes() => _server.Change<DeleteAccountRequest, DeletionInfo>("IPrivacyService/DeleteAccount", _ =>
        {
            _server.Erase();
            return new DeletionInfo { IsDone = true };
        });

        private async Task DeleteAsync()
        {
            try { await _connection.Service<IPrivacyService>().DeleteAccount(new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = new DeletionWarningInfo() }); }
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.NoAnswer) { }
        }

        [Test]
        public async Task ALostSecretAsksThePlayer()
        {
            var before = App();
            await before.RunAsync();
            _store.Trouble = SecretState.Lost;
            var arrived = _server.Arrived.Count;

            var flow = App();
            await flow.RunAsync();
            await flow.RunAsync();

            Assert.AreEqual(StartStep.SecretLost, flow.Step);
            Assert.AreEqual(arrived, _server.Arrived.Count, "nothing was sent");
            var page = Page(flow);
            StringAssert.Contains(before.State!.PlayerId.ToString(), page.Body);
            Assert.AreEqual("Start a new account", page.StartNew);

            await flow.StartAnewAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
            Assert.AreEqual(2, _server.Players);
            Assert.AreEqual(flow.State!.PlayerId, flow.OldPlayer, "the note names the new one");
        }

        /// <summary>The phone loses the key while another screen is shown: the player was not asked yet.</summary>
        [Test]
        public async Task OnlyTheQuestionLeadsToANewAccount()
        {
            _server.Offline = true;
            var flow = App();
            await flow.RunAsync();
            _store.Trouble = SecretState.Lost;
            _store.Saves.Clear();
            await flow.StartAnewAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step);
            Assert.IsEmpty(_store.Saves);
        }

        [Test]
        public async Task ComingBackAsksTheServerForTheTime()
        {
            var flow = App();
            await flow.RunAsync();
            _server.TimeMs += 3_600_000;
            _steps.Clear();
            await flow.RefreshAsync();
            Assert.AreEqual(new[] { StartStep.Ready }, _steps, "Home does not flicker");
            StringAssert.StartsWith("2026-12-25 16:03:0", Time(flow));

            _server.Offline = true;
            await flow.RefreshAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step);
        }

        /// <summary>Every feature asks Game.App.SignIn. It hears of the login and of every return, and nothing of a flow that was put away.</summary>
        [Test]
        public async Task SaysWhoIsSignedIn()
        {
            SignIn.Leave();
            var heard = 0;
            void Hear() => heard++;
            SignIn.Changed += Hear;
            try
            {
                var flow = App();
                var counts = true;
                flow.TellSignIn(() => counts);
                Assert.IsFalse(SignIn.IsIn);
                await flow.RunAsync();
                Assert.AreEqual((true, flow.State!.PlayerId, 1), (SignIn.IsIn, SignIn.Player, heard));
                // It logs in again by itself, and Open follows in the background: the answer of GetState may be here before it.
                var opened = new TaskCompletionSource<bool>();
                flow.Changed += () => opened.TrySetResult(true);
                _server.EndSession();
                await _connection.Service<IPlayerService>().GetState();
                Assert.AreSame(opened.Task, await Task.WhenAny(opened.Task, Task.Delay(10_000)), "nobody opened it");
                Assert.AreEqual(2, _server.Calls.Count(c => c == "Open"));
                Assert.AreEqual(1, heard, "nothing new about the player: nobody need ask for everything again");
                _server.TimeMs += 3_600_000;
                await flow.RefreshAsync();
                Assert.AreEqual(2, heard, "back in front: ask again");
                Assert.AreEqual(16, SignIn.Now.Hour);
                counts = false;
                _server.TimeMs += 3_600_000;
                await flow.RefreshAsync();
                Assert.AreEqual((2, 16), (heard, SignIn.Now.Hour));
            }
            finally
            {
                SignIn.Changed -= Hear;
                SignIn.Leave();
            }
        }

        [Test]
        public async Task ASecondPressDoesNothing()
        {
            var flow = App();
            await Task.WhenAll(flow.RunAsync(), flow.RunAsync());
            Assert.AreEqual(new[] { "Login", "GetPrivacy", "Open", "GetState" }, _server.Calls);
        }

        /// <summary>One screen with the name of the game: a quiet line, or a box with its buttons below each other and inside of it.</summary>
        [Test]
        public void EveryStepHasItsScreen()
        {
            foreach (StartStep step in Enum.GetValues(typeof(StartStep)))
                foreach (var canSignIn in new[] { false, true })
                {
                    var page = StartPage.For(step, _texts, Guid.NewGuid(), true, true, false, step == StartStep.AccountUnsure ? 1_798_210_983_000 : (long?)null, step == StartStep.AccountGone || step == StartStep.AccountUnsure ? TextIds.OfflineBody : null, new DeletionInfo { IsRunning = true, CanTakeBack = true }, logins: LoginWindows.Both, canSignIn: canSignIn);
                    var layout = StartLayout.For(_texts.Text(TextIds.Title), page);
                    var parts = layout.Elements.ToDictionary(e => e.Id);
                    Assert.AreEqual("Fragments of Infinity", parts["title"].Text);
                    Assert.AreEqual(page.Title == null, parts.ContainsKey("status"), step.ToString());
                    Assert.AreEqual(page.Title != null, parts.ContainsKey("box"), step.ToString());
                    // Kaeda and the name are large, and no box hides her face: in her painting it lies between .09 and .28 of the height.
                    // Only where three buttons stand under many words is there no room for her.
                    Assert.AreEqual(("mainBig", !(step == StartStep.SecretLost && canSignIn)), (parts["title"].Role, parts.ContainsKey("hero")), step.ToString());
                    if (parts.TryGetValue("hero", out var her))
                    {
                        var (hero, title) = (her.Rect, parts["title"].Rect);
                        Assert.AreEqual("figure_u01", her.Art);
                        Assert.GreaterOrEqual(hero.Height, 1400);
                        Assert.LessOrEqual(title.Bottom, hero.Y + .1f * hero.Height, step + ": the name stands over her");
                        if (page.Title != null) Assert.GreaterOrEqual(parts["box"].Rect.Y, hero.Y + .28f * hero.Height, step + ": her face is free");
                    }
                    if (page.Title != null)
                    {
                        var room = parts["body"].Rect;
                        Assert.LessOrEqual(page.Body!.Split('\n').Sum(p => LinesOf(p, room.Width)) * 48, room.Height, step + ": the box holds all of its words");
                        Assert.LessOrEqual(parts["title"].Rect.Bottom, parts["box"].Rect.Y, step + ": the name is free");
                    }
                    if (step == StartStep.AgeQuestion) continue; // its pages: StartFlowTests.EveryPageOfTheQuestionStandsOnThreeGlasses
                    var buttons = new[] { ("start", page.Start), ("apple", page.Apple), ("google", page.Google), ("new-game", page.NewGame), ("have-account", page.HaveAccount), ("keep", page.Keep), ("go-on", page.GoOn), ("update", page.Update), ("retry", page.Retry), ("start-new", page.StartNew), ("give-up", page.GiveUp) };
                    foreach (var (id, words) in buttons) Assert.AreEqual(words, parts.TryGetValue(id, out var b) ? b.Text : null, step + " " + id);
                    var places = buttons.Where(b => b.Item2 != null).Select(b => parts[b.Item1].Rect).OrderBy(r => r.Y).ToArray();
                    for (var i = 0; i < places.Length; i++)
                    {
                        Assert.That(places[i].Y, Is.GreaterThan(i == 0 ? parts["box"].Rect.Y + 500 : places[i - 1].Bottom), "one below the other, under the words");
                        Assert.That(places[i].Bottom, Is.LessThan(parts["box"].Rect.Bottom));
                    }
                    foreach (var (name, glass) in KitFiles.Glasses)
                        PreviewFile.Write(Path.Combine(KitFiles.Assets, "../Build"), "Start-" + step + (canSignIn ? "-sign" : ""), name, Composer.Pieces(layout, new Placing(glass, layout), KitFiles.Plain()).ToArray(), KitFiles.Plain(), glass);
                }
        }

        /// <summary>So many lines these words take with the letters of the app.</summary>
        private static int LinesOf(string words, float width)
        {
            var (look, lines) = (KitFiles.Plain(), 1);
            while (!Letters.Fit(new Piece("body", PieceKind.Word, new Box(0, 0, width, lines * 48 + .1f)) { Text = words, Role = "body", Lines = true }, look))
                Assert.Less(++lines, 40, words);
            return lines;
        }

        private static string Time(StartFlow flow) => flow.Clock!.Now.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Every id that these screens ask for is in /strings, and every placeholder gets its value.</summary>
        [Test]
        public void EveryTextExists()
        {
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()!).ToArray();
            Assert.IsNotEmpty(ids);
            Assert.That(ids.Where(id => !id.EndsWith(".", StringComparison.Ordinal)), Is.SubsetOf(_texts.TextIds.ToArray()));
            for (var month = 1; month <= 12; month++) Assert.IsTrue(_texts.HasText(TextIds.Months + month));
            foreach (var code in new[] { PrivacyErrorCodes.NoSuchMonth, PrivacyErrorCodes.NotBornYet, PrivacyErrorCodes.TooLongAgo }) Assert.IsTrue(_texts.HasText(TextIds.Refused + code), code);

            foreach (StartStep step in Enum.GetValues(typeof(StartStep)))
                foreach (var yes in new[] { true, false }) StartPage.For(step, _texts, Guid.NewGuid(), yes, yes, yes, yes ? 1 : (long?)null, yes ? TextIds.GoneTrouble : null, new DeletionInfo { CanTakeBack = yes });
            _texts.Text(TextIds.Title);
            Assert.IsEmpty(_missing);
        }

        /// <summary>No step leaves the player in front of a screen without words or without a way on.</summary>
        [Test]
        public void EveryStepHasWordsAndAWayOn()
        {
            foreach (StartStep step in Enum.GetValues(typeof(StartStep)))
            {
                var page = StartPage.For(step, _texts, null, false);
                Assert.AreEqual(step <= StartStep.Ready || step == StartStep.AgeQuestion, page.Status != null, step.ToString());
                if (page.Status != null) continue;
                Assert.IsNotEmpty(page.Title, step.ToString());
                Assert.IsNotEmpty(page.Body, step.ToString());
                // After a deletion and before a message is read, Retry would lead round what the player has to say or to read.
                Assert.IsNotNull(step == StartStep.AccountGone || step == StartStep.AccountUnsure ? page.Start : step >= StartStep.FirstStart ? page.NewGame : step > StartStep.SecretLost ? page.GoOn : page.Retry, step.ToString());
                Assert.AreEqual(step == StartStep.SecretLost, page.StartNew != null, step.ToString());
            }
        }

        private StartPage Page(StartFlow flow, bool hasStorePage = false) => StartPage.For(flow.Step, _texts, flow.OldPlayer, hasStorePage, flow.CanGiveUp, flow.GaveUp);

        /// <summary>The app is started: same phone, same server.</summary>
        private StartFlow App()
        {
            var waiting = new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => _server.TimeMs, _ => { });
            _connection = _server.Connect(waiting);
            var flow = new StartFlow(new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }), _connection, _ => { });
            flow.Changed += () => _steps.Add(flow.Step);
            return flow;
        }

        private static string Repo()
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "strings", "text.en.json"))) folder = folder.Parent;
            return folder!.FullName;
        }
    }
}
