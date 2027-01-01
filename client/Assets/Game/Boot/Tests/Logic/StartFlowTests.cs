using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using Game.Strings;
using Game.UiKit;
using Game.UiKit.Tests;
using Grpc.Core;
using MessagePack;
using NUnit.Framework;

namespace Game.Boot.Tests
{
    /// <summary>
    /// The first start, and the start after a deletion: the real flow, net code and notes on the phone, with a stand-in for the server
    /// that keeps the rules of server/Game.Server/Privacy. App() is the app started once more on the same phone.
    /// </summary>
    public sealed class StartFlowTests
    {
        private const long Day = 86_400_000;

        private static readonly StringTable Words = WordFiles.LoadAsync(WordFiles.In(Repo), f => Task.FromResult(File.ReadAllText(Path.Combine(Repo, f))), id => throw new AssertionException("no words: " + id)).Result;

        private readonly List<StartStep> _steps = new List<StartStep>();
        private FakeServer _server = null!;
        private FakeSecretStore _store = null!;
        private GameConnection _connection = null!;
        private StartFlow _now = null!;
        private string _folder = "";
        private PlayerAgeBand? _band;
        private PlayerAgeBand? _bandOfDevice;
        private DeletionInfo _deletion = new DeletionInfo();
        private string? _ageRefused;
        private bool _faultyAnswer;
        private long _phoneMs; // so far the clock of the phone is ahead of the server's
        private Action<string> _notesReport = null!;
        private readonly List<string> _reported = new List<string>();
        private readonly HashSet<string> _held = new HashSet<string>(); // files that the phone does not let go of

        private static string Repo
        {
            get
            {
                var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
                while (folder != null && !File.Exists(Path.Combine(folder.FullName, "strings", "text.en.json"))) folder = folder.Parent;
                return folder!.FullName;
            }
        }

        [SetUp]
        public void NewPhone()
        {
            LoginWindows.Use(null); // no window for a sign-in on this phone, so a new one makes a guest at once. The editor has its stand-ins: FirstStartTests
            SignIn.Leave();
            _steps.Clear();
            _reported.Clear();
            _held.Clear();
            (_faultyAnswer, _phoneMs) = (false, 0);
            _notesReport = problem => throw new AssertionException(problem);
            (_server, _store) = (new FakeServer(), new FakeSecretStore());
            (_band, _bandOfDevice, _deletion, _ageRefused) = (PlayerAgeBand.Adult, null, new DeletionInfo(), null);
            _folder = Path.Combine(Path.GetTempPath(), "game-start-" + Guid.NewGuid().ToString("N"));
            _server.Read("IPrivacyService/GetPrivacy", Privacy)
                .Change<AnswerAgeRequest, PrivacyInfo>("IPrivacyService/AnswerAge", Answer)
                .Change<DeleteAccountRequest, DeletionInfo>("IPrivacyService/DeleteAccount", r =>
                {
                    if (r.Choice == DeletionChoice.AfterWait) return _deletion = new DeletionInfo { IsRunning = true, CanTakeBack = true, EndsAtMs = _server.TimeMs + 14 * Day, LatestAtMs = _server.TimeMs + 17 * Day };
                    Erase();
                    return new DeletionInfo { IsDone = true };
                })
                .Change<KeepAccountRequest, DeletionInfo>("IPrivacyService/KeepAccount", _ => _deletion = new DeletionInfo());
        }

        [TearDown]
        public void Clean()
        {
            SignIn.Leave();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        // Criterion 1

        /// <summary>Not when the app comes back to the front, not when it is started again, and not when somebody taps Retry. Only Start.</summary>
        [Test]
        public async Task ADeletedAccountStaysDeleted()
        {
            var flow = App();
            await flow.RunAsync();
            var old = flow.State!.PlayerId;
            Assert.AreEqual((StartStep.Ready, true), (flow.Step, SignIn.IsIn));
            await DeleteAsync();
            Assert.AreEqual((StartStep.AccountGone, false), (flow.Step, SignIn.IsIn), "the first page stands in front at once");
            var asked = _server.Calls.Length;

            await flow.RefreshAsync();
            await flow.RunAsync();
            for (var starts = 0; starts < 3; starts++)
            {
                flow = App();
                await flow.RunAsync();
                await flow.RefreshAsync();
                await flow.RunAsync();
                Assert.AreEqual((StartStep.AccountGone, false), (flow.Step, SignIn.IsIn));
                Assert.AreEqual(("Your account is deleted", "Start"), (Page(flow).Title, Page(flow).Start));
                Assert.IsNull(Page(flow).Retry);
            }
            Assert.AreEqual((asked, 0), (_server.Calls.Length, _server.Players), "nothing was sent, and nobody was made");

            await flow.StartAsync();
            Assert.AreEqual(1, _server.Players);
            Assert.AreEqual(StartStep.AgeQuestion, flow.Step, "a new game, and its first question");
            await AnswerAsync(flow, 5, 1998);
            Assert.AreEqual((StartStep.Ready, true), (flow.Step, SignIn.IsIn));
            Assert.AreNotEqual(old, SignIn.Player);

            var next = App();
            await next.RunAsync();
            Assert.AreEqual((StartStep.Ready, flow.State!.PlayerId, 1), (next.Step, next.State!.PlayerId, _server.Players), "from now on as always");
        }

        /// <summary>Start without a network, with a locked phone and with a server in trouble: the page stays, says why, and Start goes on working.</summary>
        [Test]
        public async Task StartThatDoesNotWorkStaysThere([Values(false, true)] bool closed)
        {
            await App().RunAsync();
            await DeleteAsync();
            var flow = _now;
            if (closed) await (flow = App()).RunAsync();
            _server.Offline = true;
            await flow.StartAsync();
            Assert.AreEqual(StartStep.AccountGone, flow.Step);
            StringAssert.Contains(Words.Text(TextIds.OfflineBody), Page(flow).Body);
            _server.Offline = false;
            _store.Trouble = SecretState.Later;
            await flow.StartAsync();
            Assert.AreEqual(StartStep.AccountGone, flow.Step);
            StringAssert.Contains(Words.Text(TextIds.PhoneLocked), Page(flow).Body);
            _store.Trouble = null;
            Assert.AreEqual(0, _server.Players);
            await Task.WhenAll(flow.StartAsync(), flow.StartAsync());
            Assert.AreEqual(1, _server.Players);
            Assert.AreEqual(StartStep.AgeQuestion, flow.Step);
        }

        /// <summary>The secret may be lost too by then. The old account is gone anyway, so nothing else is asked.</summary>
        [Test]
        public async Task StartWithALostKeyMakesANewOne()
        {
            await App().RunAsync();
            await DeleteAsync();
            _store.Trouble = SecretState.Lost;
            var flow = App();
            await flow.RunAsync();
            await flow.StartAsync();
            Assert.AreEqual((StartStep.AgeQuestion, 1), (flow.Step, _server.Players));
        }

        /// <summary>Whoever finds it out, wherever the player is: the menus may not even be there, as in a fight.</summary>
        [Test]
        public async Task FoundOutAnywhere([Values(false, true)] bool byAnotherCall)
        {
            var flow = App();
            await flow.RunAsync();
            LoseAnswers(4);
            await DeleteAsync();
            Assert.AreEqual((StartStep.Ready, true), (flow.Step, SignIn.IsIn), "nobody knows yet");
            if (byAnotherCall)
            {
                try { await _connection.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() }); }
                catch (RpcException e) { Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(e)); }
            }
            else await flow.RefreshAsync();
            Assert.AreEqual((StartStep.AccountUnsure, false, 0), (flow.Step, SignIn.IsIn, _server.Players));
            CollectionAssert.DoesNotContain(_steps, StartStep.Trouble);
        }

        // Criterion 2

        /// <summary>Every place on the phone. What stays is no part of the account: the key of the phone (R46), its settings, and that there was a deletion.</summary>
        [Test]
        public async Task WhatBelongedToItIsGone()
        {
            var flow = App();
            await flow.RunAsync();
            var player = flow.State!.PlayerId;
            Assert.AreEqual(player.ToString(), Text("account.txt"));
            Assert.AreEqual("Adult", Text("start/age-band.txt"));
            Put("pulls/1.pull");
            Put("result/1.result");
            Put("taps/1.taps");
            Put("arena-taps/1.taps");
            Put("export/my-data.json");
            Put("comfort.json");
            _server.Offline = true;
            try { await _connection.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() }); }
            catch (RpcException) { }
            _server.Offline = false;
            Assert.AreEqual(1, Files().Count(f => f.StartsWith("waiting/", StringComparison.Ordinal)));
            var secret = _store.Secret;

            await DeleteAsync();

            Assert.AreEqual(new[] { "comfort.json", "start/deletion.txt" }, Files());
            StringAssert.DoesNotContain(player.ToString(), Text("start/deletion.txt"));
            Assert.IsTrue(flow.State == null && flow.Daily == null && flow.OldPlayer == null, "and nothing is remembered");
            Assert.IsFalse(SignIn.IsIn, "so the menus have ended");
            Assert.AreEqual(Guid.Empty, SignIn.Player);
            try { await _connection.Service<IPlayerService>().GetState(); Assert.Fail("the session still works"); }
            catch (RpcException e) { Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(e)); }

            Assert.AreSame(secret, _store.Secret, "by this the server remembers the age band of the phone");
            await flow.StartAsync();
            Assert.AreSame(secret, _store.Secret, "also after Start");
            Assert.AreNotEqual(player, flow.OldPlayer, "and it opens nothing of the old account");
        }

        /// <summary>When nobody knew, it goes as soon as it is known. When the account is still there, it all stays.</summary>
        [Test]
        public async Task WhatBelongedToItGoesWhenItIsKnown([Values(false, true)] bool happened)
        {
            await App().RunAsync();
            Put("pulls/1.pull");
            LoseAnswers(4, happened);
            await DeleteAsync();
            var flow = App();
            await flow.RunAsync();
            CollectionAssert.Contains(Files(), "pulls/1.pull");
            await flow.StartAsync();
            Assert.AreEqual(!happened, Files().Contains("pulls/1.pull"));
            Assert.AreEqual(!happened, Files().Contains("start/age-band.txt"));
        }

        /// <summary>
        /// Everything that the app writes on the phone, so that a new place cannot be forgotten: whoever adds one says here whether it
        /// belongs to the account. If it does, BootFeature takes it away.
        /// </summary>
        [Test]
        public void EveryPlaceOnThePhoneIsKnown()
        {
            var game = Path.Combine(Repo, "client/Assets/Game");
            var found = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Tests/"))
                .SelectMany(f => File.ReadLines(f).Where(l => Regex.IsMatch(l, @"PhoneFolder\.Path|persistentDataPath|temporaryCachePath|\bPlayerPrefs\b")).Select(l => Path.GetFileName(f) + ": " + Regex.Match(l, "\"([^\"]+)\"").Groups[1].Value)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            Assert.AreEqual(new[]
            {
                "ArenaScreensFeature.cs: arena-taps", // the account: the taps of an open fight of the Arena. It says so to AccountPlaces
                "BootFeature.cs: ", // the folder itself, for the notes of the start and for what follows
                "EditorOnlyWindow.cs: export", // the account: only in the editor. On a phone the folder comes from the native part: HandOverTests.NobodyElseReads. It says so to AccountPlaces
                "FirstSessionFeature.cs: first-session", // the account: which free draw was seen, and that the first fight is over. It says so to AccountPlaces
                "GameComfort.cs: comfort.json", // the phone: sound and size of letters
                "GameNet.cs: account.txt", // the account: DeviceAccount.Forget
                "GameNet.cs: house-server.txt", // the phone: only in a test build, the address of the computer at home that runs the server
                "GameNet.cs: waiting", // the account, also the month of birth until it is answered: WaitingRequests.Drop
                "HomeFeature.cs: home", // the account: on which day the login reward was shown last. It says so to AccountPlaces
                "ImpactFeature.cs: cut-ins.json", // the phone: how the cut-ins are shown. How often each was seen lies beside it, in the folder cut-ins: the account, in BootFeature
                "MoveAccountFeature.cs: move-account", // the account: on how many days it was played, and whether the player was reminded. It says so to AccountPlaces
                "NewsFeature.cs: news", // the account: which news were read, and what was said to be open. It says so to AccountPlaces
                "OverlayScreen.cs: BattleOverlay: ", // the phone: how fast a fight runs
                "PhoneFolder.cs: ", // where older versions kept all of this: PhoneFolderTests
                "PurchasesFeature.cs: purchases", // the account: which pack waits for a parent or for cash, and until when. It says so to AccountPlaces
                "ResultsFeature.cs: result", // the account: the end of a fight that nobody has seen yet, in BootFeature
                "ResumeFeature.cs: taps", // the account: the taps of a fight that is open. It says so to AccountPlaces
                "StoryFeature.cs: story", // the account: which scenes were seen. It says so to AccountPlaces
                "SummonFeature.cs: ", // the account: pulls, in BootFeature
            }, found);
            var boot = File.ReadAllText(Path.Combine(game, "Boot/BootFeature.cs"));
            StringAssert.Contains("\"pulls\"", boot);
            StringAssert.Contains("\"pulls\"", File.ReadAllText(Path.Combine(game, "SummonScreens/Logic/SummonPlaces.cs")));
            StringAssert.Contains("\"result\"", boot);
            StringAssert.Contains("\"cut-ins\"", boot);
            StringAssert.Contains("\"cut-ins\"", File.ReadAllText(Path.Combine(game, "Impact/Logic/SeenCutIns.cs")));
            StringAssert.Contains("AccountPlaces.All()", boot);
            StringAssert.Contains(".Concat(PhoneFolder.OldOfTheAccount())", boot);
            StringAssert.Contains("AccountPlaces.Add(\"ArenaScreens\", () => Folder)", File.ReadAllText(Path.Combine(game, "ArenaScreens/ArenaScreensFeature.cs")));
            StringAssert.Contains("AccountPlaces.Add(\"FirstSession\", () => Folder)", File.ReadAllText(Path.Combine(game, "FirstSession/FirstSessionFeature.cs")));
            StringAssert.Contains("AccountPlaces.Add(\"HandOver\", () => Folder)", File.ReadAllText(Path.Combine(game, "HandOver/HandOverFeature.cs")));
            StringAssert.Contains("AccountPlaces.Add(\"Home\", () => Folder)", File.ReadAllText(Path.Combine(game, "Home/HomeFeature.cs")));
            StringAssert.Contains("AccountPlaces.Add(\"MoveAccount\", () => Folder)", File.ReadAllText(Path.Combine(game, "MoveAccount/MoveAccountFeature.cs")));
            StringAssert.Contains("AccountPlaces.Add(\"News\", () => Folder)", File.ReadAllText(Path.Combine(game, "News/NewsFeature.cs")));
            StringAssert.Contains("AccountPlaces.Add(\"Purchases\", () => Folder)", File.ReadAllText(Path.Combine(game, "Purchases/PurchasesFeature.cs")));
            StringAssert.Contains("AccountPlaces.Add(\"Resume\", () => Folder)", File.ReadAllText(Path.Combine(game, "Resume/ResumeFeature.cs")));
            StringAssert.Contains("AccountPlaces.Add(\"Story\", () => Folder)", File.ReadAllText(Path.Combine(game, "Story/StoryFeature.cs")));
        }

        // Criterion 3

        /// <summary>
        /// No answer came, and the app was closed. The next start says that nobody knows it and signs in nobody. After Start the
        /// number of the player shows what happened, and nothing is deleted a second time.
        /// </summary>
        [Test]
        public async Task ALostAnswerIsSaidAtTheNextStart([Values(false, true)] bool happened, [Values(false, true)] bool closedAgain)
        {
            await App().RunAsync();
            var old = _now.State!.PlayerId;
            LoseAnswers(4, happened);
            await DeleteAsync();
            var deletions = Deletions();
            Assert.AreEqual(happened ? 1 : 0, deletions);
            var calls = _server.Calls.Length;

            var flow = App();
            await flow.RunAsync();
            await flow.RunAsync();
            Assert.AreEqual((StartStep.AccountUnsure, false, calls), (flow.Step, SignIn.IsIn, _server.Calls.Length));
            StringAssert.Contains("We do not know whether it is deleted", Page(flow).Body);
            Assert.AreEqual(happened ? 0 : 1, _server.Players);

            await flow.StartAsync();
            if (closedAgain)
            {
                // It was closed before the player could read it: it is said again.
                flow = App();
                await flow.RunAsync();
                Assert.AreEqual(StartStep.AccountUnsure, flow.Step);
                await flow.StartAsync();
            }
            Assert.AreEqual(happened ? StartStep.NewGame : StartStep.StillThere, flow.Step);
            Assert.IsFalse(SignIn.IsIn, "it is read first");
            if (happened) StringAssert.Contains("Your old account is deleted", Page(flow).Body);
            else
            {
                StringAssert.Contains("It is not deleted", Page(flow).Body);
                StringAssert.Contains("open Menu, Personal data, Delete the account", Page(flow).Body, "the way there, in the words of the menus");
            }
            await flow.GoOn();
            Assert.AreEqual(happened ? StartStep.AgeQuestion : StartStep.Ready, flow.Step);
            Assert.AreEqual(happened, flow.State!.PlayerId != old);

            flow = App();
            await flow.RunAsync();
            Assert.AreEqual(happened ? StartStep.AgeQuestion : StartStep.Ready, flow.Step, "that was that");
            Assert.AreEqual((deletions, 1), (Deletions(), _server.Players));
        }

        /// <summary>The app was not closed: Retry sends the deletion that never arrived, because the player still waits for it. It ends on the first page, and not in Trouble.</summary>
        [Test]
        public async Task ADeletionThatArrivesWithRetryEndsOnTheFirstPage()
        {
            var flow = App();
            await flow.RunAsync();
            _server.Offline = true;
            await DeleteAsync();
            await flow.RefreshAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step);
            _server.Offline = false;
            await flow.RunAsync();
            Assert.AreEqual((StartStep.AccountGone, 1, 0), (flow.Step, Deletions(), _server.Players));
            CollectionAssert.DoesNotContain(_steps, StartStep.Trouble);
        }

        /// <summary>The session ended in the ordinary way beside a deletion that never arrived. Nobody says "deleted", and the same account goes on.</summary>
        [Test]
        public async Task ASessionThatEndedIsNotCalledADeletion()
        {
            var flow = App();
            await flow.RunAsync();
            var old = flow.State!.PlayerId;
            _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            _server.EndSession();
            await DeleteAsync();
            Assert.AreEqual(StartStep.AccountUnsure, flow.Step);
            StringAssert.DoesNotContain("is deleted.", Page(flow).Title);
            await flow.StartAsync();
            Assert.AreEqual((StartStep.StillThere, old), (flow.Step, flow.State!.PlayerId));
            await flow.GoOn();
            Assert.AreEqual((StartStep.Ready, old), (flow.Step, SignIn.Player));
        }

        /// <summary>A note that nobody can read any more was still a deletion.</summary>
        [Test]
        public async Task ABrokenNoteAsksToo([Values("", "deletion-1\nAsked", "something else")] string text, [Values(false, true)] bool unfinished)
        {
            await App().RunAsync();
            Put("start/deletion.txt" + (unfinished ? ".new" : ""), text);
            var calls = _server.Calls.Length;
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual((StartStep.AccountUnsure, calls), (flow.Step, _server.Calls.Length));
            await flow.StartAsync();
            Assert.AreEqual(StartStep.StillThere, flow.Step);
        }

        /// <summary>The phone does not give the note out now.</summary>
        [Test]
        public async Task ANoteThatIsClosedAsksToo()
        {
            await App().RunAsync();
            Put("start/deletion.txt");
            using var closed = new FileStream(Path.Combine(_folder, "start/deletion.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var flow = new StartFlow(new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }), _connection, _ => { }, new PhoneNotes(Path.Combine(_folder, "start"), _ => { }), () => _server.TimeMs);
            await flow.RunAsync();
            Assert.AreEqual(StartStep.AccountUnsure, flow.Step);
        }

        /// <summary>Somebody else deleted it, such as support. The login has made a new account already, so at least it is said.</summary>
        [Test]
        public async Task AnotherPlayerWithoutADeletionIsSaidToo()
        {
            await App().RunAsync();
            Put("pulls/1.pull");
            Erase();
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual(StartStep.NewGame, flow.Step);
            CollectionAssert.DoesNotContain(Files(), "pulls/1.pull");
            await flow.GoOn();
            Assert.AreEqual(StartStep.AgeQuestion, flow.Step);
        }

        // A deletion with a wait

        [Test]
        public async Task ARunningDeletionIsShownAtEveryStart([Values(false, true)] bool keep)
        {
            await App().RunAsync();
            await DeleteAsync(DeletionChoice.AfterWait);
            Assert.AreEqual(StartStep.Ready, _now.Step);
            for (var starts = 0; starts < 2; starts++)
            {
                await App().RunAsync();
                Assert.AreEqual((StartStep.Leaving, false), (_now.Step, SignIn.IsIn));
                StringAssert.Contains("On 2027-01-08", Page(_now).Body);
                Assert.AreEqual("Keep my account", Page(_now).Keep);
            }
            if (keep) await _now.KeepAsync();
            else await _now.GoOn();
            Assert.AreEqual((StartStep.Ready, true), (_now.Step, SignIn.IsIn));
            Assert.AreEqual(!keep, _deletion.IsRunning);
            await App().RunAsync();
            Assert.AreEqual(keep ? StartStep.Ready : StartStep.Leaving, _now.Step);
            _deletion = new DeletionInfo { IsRunning = true, EndsAtMs = _server.TimeMs + 1, LatestAtMs = _server.TimeMs + Day };
            await App().RunAsync();
            Assert.IsNull(Page(_now).Keep, "there is no way back any more");
            StringAssert.Contains("no way back", Page(_now).Body);
        }

        /// <summary>IPrivacyService, DeletionInfo.IsRunning: from its day on nothing logs in by itself, whether the job was there already or not.</summary>
        [Test]
        public async Task AfterItsDayOnlyStartShowsWhatHappened([Values(false, true)] bool happened, [Values(false, true)] bool closed)
        {
            var flow = App();
            await flow.RunAsync();
            await DeleteAsync(DeletionChoice.AfterWait);
            _server.TimeMs += 14 * Day;
            if (happened) Erase();
            else _server.EndSession();
            var logins = _server.Calls.Count(c => c == "Login");
            if (closed) await (flow = App()).RunAsync();
            else await flow.RefreshAsync();
            Assert.AreEqual((StartStep.AccountUnsure, false, logins), (flow.Step, SignIn.IsIn, _server.Calls.Count(c => c == "Login")));
            StringAssert.Contains("was to be deleted on 2027-01-08", Page(flow).Body);
            await flow.StartAsync();
            Assert.AreEqual(happened ? StartStep.NewGame : StartStep.Leaving, flow.Step, "a payment may hold it up, and then it still runs");
            Assert.AreEqual(1, _server.Players);
        }

        // Criterion 4 and 5

        /// <summary>Month, year, both once more. Then only the band is on the phone, and nobody is asked again.</summary>
        [Test]
        public async Task TheFirstStartAsksForTheMonthAndYearOfBirth()
        {
            _band = null;
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual((StartStep.AgeQuestion, false), (flow.Step, SignIn.IsIn));
            Assert.IsFalse(Parts(flow).Any(e => e.State == State.Selected), "it starts empty");
            await flow.TapAgeAsync("next");
            Assert.IsFalse(Parts(flow).Any(e => e.Id == "year"), "without a month there is no next");
            await flow.TapAgeAsync("month-5");
            await flow.TapAgeAsync("next");
            Assert.AreEqual("----", Part(flow, "year").Text, "and no year stands there before");
            foreach (var digit in "199") await flow.TapAgeAsync("year-" + digit);
            await flow.TapAgeAsync("next");
            Assert.AreEqual("off", Part(flow, "next").Tint);
            await flow.TapAgeAsync("year-9");
            await flow.TapAgeAsync("erase");
            await flow.TapAgeAsync("year-8");
            await flow.TapAgeAsync("next");
            Assert.AreEqual("May 1998", Part(flow, "chosen").Text);
            await flow.TapAgeAsync("change");
            Assert.AreEqual(State.Selected, Part(flow, "month-5").State, "until the yes everything can be put right");
            await flow.TapAgeAsync("next");
            await flow.TapAgeAsync("next");
            CollectionAssert.DoesNotContain(_server.Calls, "AnswerAge");
            await flow.TapAgeAsync("send");

            Assert.AreEqual((StartStep.Ready, true), (flow.Step, SignIn.IsIn));
            var sent = Answers().Single();
            Assert.AreEqual((5, 1998), (sent.Month, sent.Year));
            Assert.That(sent.Salt.Distinct().Count(), Is.GreaterThan(8));
            Assert.IsNull(sent.PhoneSays);
            Assert.AreEqual("Adult", Text("start/age-band.txt"));
            Assert.AreEqual((0, 0), (flow.Age.Month, flow.Age.Year), "the date is forgotten");
            foreach (var file in Files()) StringAssert.DoesNotContain("1998", Text(file), file);
        }

        /// <summary>Whoever has answered never sees the question again on this account, whatever they do.</summary>
        [Test]
        public async Task ThereIsNoWayBackToTheQuestion()
        {
            _band = null;
            var flow = App();
            await flow.RunAsync();
            await AnswerAsync(flow, 3, 2016);
            Assert.AreEqual(PlayerAgeBand.Child, _band);
            foreach (var id in new[] { "back", "change", "month-1", "send" }) await flow.TapAgeAsync(id);
            await flow.RefreshAsync();
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Ready, flow.Step);
            for (var starts = 0; starts < 2; starts++)
            {
                await App().RunAsync();
                Assert.AreEqual(StartStep.Ready, _now.Step);
                await _now.TapAgeAsync("send");
            }
            Assert.AreEqual(1, Answers().Length);
        }

        /// <summary>The answer went out and nothing came back. Retry sends the very same one; there is no other date in between.</summary>
        [Test]
        public async Task ALostAnswerToTheQuestionIsSentAgainAsItWas([Values(false, true)] bool arrived)
        {
            _band = null;
            var flow = App();
            await flow.RunAsync();
            LoseAnswers(4, arrived);
            await AnswerAsync(flow, 3, 2016);
            Assert.AreEqual(StartStep.Offline, flow.Step);
            foreach (var id in new[] { "change", "month-1", "send" }) await flow.TapAgeAsync(id);
            await flow.RunAsync();
            Assert.AreEqual((StartStep.Ready, (PlayerAgeBand?)PlayerAgeBand.Child), (flow.Step, _band));
            var bytes = _server.Arrived.Where(a => a.Call.EndsWith("/AnswerAge", StringComparison.Ordinal)).Select(a => Convert.ToBase64String(a.Bytes)).ToArray();
            Assert.AreEqual((arrived ? 2 : 1, 1), (bytes.Length, bytes.Distinct().Count()));
        }

        /// <summary>
        /// The app is closed at any moment after the yes: before the answer has left, while it is on its way, and after all tries. The
        /// next start sends the very same one and asks nothing, whatever the clock says and also in a newer version. Then it is gone.
        /// </summary>
        [Test]
        public async Task ClosingTheAppIsNoWayToAnotherDate([Values(false, true)] bool arrived, [Values(false, true)] bool gaveUp, [Values(0, -3, 30)] int days)
        {
            _band = null;
            var flow = App();
            await flow.RunAsync();
            LoseAnswers(gaveUp ? 4 : 1, arrived);
            if (!gaveUp) _server.Slow = () => new TaskCompletionSource<bool>().Task; // the app ends before it hears anything
            var answering = AnswerAsync(flow, 3, 2016);
            Assert.AreEqual(gaveUp, answering.IsCompleted || await Task.WhenAny(answering, Task.Delay(gaveUp ? 5000 : 50)) == answering);
            _server.Slow = null;
            Assert.AreEqual(1, Waiting());
            _server.TimeMs += days * Day;

            _server.Offline = true;
            await App("1.1").RunAsync();
            Assert.AreEqual((StartStep.Offline, 1), (_now.Step, Waiting()));
            _server.Offline = false;
            _steps.Clear();
            await App("1.1").RunAsync();
            Assert.AreEqual((StartStep.Ready, (PlayerAgeBand?)PlayerAgeBand.Child), (_now.Step, _band));
            CollectionAssert.DoesNotContain(_steps, StartStep.AgeQuestion);
            Assert.AreEqual((arrived ? 2 : 1, 1), (Answers().Length, Answers().Select(a => a.RequestId).Distinct().Count()));
            Assert.AreEqual((0, "Child"), (Waiting(), Text("start/age-band.txt")));
        }

        /// <summary>Nobody can say what it was, so it is asked again. The broken file goes.</summary>
        [Test]
        public async Task ABrokenAnswerIsAskedAgain([Values(0, 5, 40)] int bytes)
        {
            await AnswerThatWaits();
            var file = Path.Combine(_folder, Files().Single(f => f.StartsWith("waiting/", StringComparison.Ordinal)));
            File.WriteAllBytes(file, File.ReadAllBytes(file).Take(bytes).ToArray());
            await App().RunAsync();
            Assert.AreEqual((StartStep.AgeQuestion, 0, 0), (_now.Step, Waiting(), Answers().Length));
        }

        /// <summary>The key is lost and the player begins anew: the answer that waits counts for the new game.</summary>
        [Test]
        public async Task ANewGameTakesTheAnswerThatWaits()
        {
            await AnswerThatWaits();
            _store.Trouble = SecretState.Lost;
            await App().RunAsync();
            await _now.StartAnewAsync();
            Assert.AreEqual((StartStep.Ready, (PlayerAgeBand?)PlayerAgeBand.Child, 0), (_now.Step, _band, Waiting()));
        }

        /// <summary>With the account it goes too, whether the phone knows at once or finds it out later.</summary>
        [Test]
        public async Task TheAnswerThatWaitsGoesWithTheAccount([Values(false, true)] bool known)
        {
            await AnswerThatWaits();
            _band = PlayerAgeBand.Adult; // answered on another way, so that the player can delete
            if (!known) LoseAnswers(4);
            await DeleteAsync();
            if (known) Assert.AreEqual(0, Waiting());
            await App().RunAsync();
            await _now.StartAsync();
            Assert.AreEqual((0, 0), (Waiting(), Answers().Length));
        }

        /// <summary>A rule of the server says no for good: asked again. It takes none now, or has a fault: the answer stays, and nobody is asked for another.</summary>
        [Test]
        public async Task OnlyARuleOfTheServerEndsTheWaiting()
        {
            await AnswerThatWaits(2050);
            await App().RunAsync();
            Assert.AreEqual((StartStep.AgeQuestion, 0, 1), (_now.Step, Waiting(), Answers().Length));

            _server.Offline = true;
            await AnswerAsync(_now, 3, 2016);
            _server.Offline = false;
            _ageRefused = PrivacyErrorCodes.Closed;
            await App().RunAsync();
            Assert.AreEqual((StartStep.Ready, 1), (_now.Step, Waiting()));
            _ageRefused = null;
            _faultyAnswer = true;
            await App().RunAsync();
            Assert.AreEqual((StartStep.Trouble, 1), (_now.Step, Waiting()));
            _faultyAnswer = false;
            await _now.RunAsync();
            Assert.AreEqual((StartStep.Ready, (PlayerAgeBand?)PlayerAgeBand.Child, 0), (_now.Step, _band, Waiting()));
        }

        /// <summary>The phone is full: the log says that, and nothing of what was typed.</summary>
        [Test]
        public async Task TheDateIsInNoLog()
        {
            _band = null;
            await App().RunAsync();
            Directory.Delete(Path.Combine(_folder, "waiting"));
            Put("waiting"); // a file where the folder should be
            _server.Offline = true;
            await AnswerAsync(_now, 3, 2016);
            Assert.IsNotEmpty(_reported);
            foreach (var line in _reported) StringAssert.DoesNotContain("2016", line);
        }

        private async Task AnswerThatWaits(int year = 2016)
        {
            _band = null;
            await App().RunAsync();
            _server.Offline = true;
            await AnswerAsync(_now, 3, year);
            _server.Offline = false;
            Assert.AreEqual((StartStep.Offline, 1), (_now.Step, Waiting()));
        }

        private int Waiting() => Files().Count(f => f.StartsWith("waiting/", StringComparison.Ordinal));

        /// <summary>A date that cannot be right is said in the words for it, and typed anew.</summary>
        [Test]
        public async Task AYearThatCannotBeIsPutRight()
        {
            _band = null;
            var flow = App();
            await flow.RunAsync();
            await AnswerAsync(flow, 5, 2050);
            Assert.AreEqual(StartStep.AgeQuestion, flow.Step);
            Assert.AreEqual(Words.Text("refused.privacy_not_born_yet"), Part(flow, "ask").Text);
            Assert.AreEqual("2050", Part(flow, "year").Text);
            for (var i = 0; i < 4; i++) await flow.TapAgeAsync("erase");
            foreach (var digit in "1998") await flow.TapAgeAsync("year-" + digit);
            await flow.TapAgeAsync("next");
            await flow.TapAgeAsync("send");
            Assert.AreEqual((StartStep.Ready, (PlayerAgeBand?)PlayerAgeBand.Adult), (flow.Step, _band));
        }

        /// <summary>Deleting and starting again is no way to an older band: the server knows the phone by its key, and says nothing about it.</summary>
        [Test]
        public async Task ANewGameIsNoWayToAnotherAge()
        {
            _band = null;
            await App().RunAsync();
            await AnswerAsync(_now, 3, 2016);
            await DeleteAsync();
            await App().RunAsync();
            await _now.StartAsync();
            Assert.AreEqual(StartStep.AgeQuestion, _now.Step);
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual((StartStep.Ready, (PlayerAgeBand?)PlayerAgeBand.Child), (_now.Step, _band));
        }

        /// <summary>With another key the server does not know the phone. The phone still knows the band, and says it.</summary>
        [Test]
        public async Task ALostKeyIsNoWayToAnotherAge()
        {
            _band = null;
            await App().RunAsync();
            await AnswerAsync(_now, 3, 2016);
            _store.Trouble = SecretState.Lost;
            await App().RunAsync();
            (_band, _bandOfDevice) = (null, null);
            await _now.StartAnewAsync();
            Assert.AreEqual(StartStep.AgeQuestion, _now.Step, "the player chose it, so nobody says that the old account is deleted");
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual(PlayerAgeBand.Child, Answers().Last().PhoneSays);
            Assert.AreEqual((StartStep.Ready, (PlayerAgeBand?)PlayerAgeBand.Child), (_now.Step, _band));
        }

        /// <summary>
        /// Google: a screen that does not say which age opens what, and has no date in it before. So no number but those to tap, and
        /// none of the words that would tell what depends on it.
        /// </summary>
        [Test]
        public async Task TheQuestionGivesNoHint()
        {
            _band = null;
            var flow = App();
            await flow.RunAsync();
            var seen = new List<string>();
            void Look() => seen.AddRange(Parts(flow).Where(e => !e.Id.StartsWith("year-", StringComparison.Ordinal) && e.Id != "year" && e.Id != "chosen").Select(e => e.Text ?? ""));
            Look();
            await flow.TapAgeAsync("month-1");
            await flow.TapAgeAsync("next");
            Look();
            foreach (var digit in "2020") await flow.TapAgeAsync("year-" + digit);
            await flow.TapAgeAsync("next");
            Look();
            var all = string.Join(" ", seen);
            StringAssert.Contains("In which year were you born?", all);
            Assert.IsFalse(Regex.IsMatch(all, @"\d|\b(old|older|young|age|adult|child|parent|allowed|must|need|least|because|only|buy|friends)\b", RegexOptions.IgnoreCase), all);
            foreach (var year in new[] { "1900", "2026" })
            {
                var question = new AgeQuestion();
                foreach (var id in new[] { "month-1", "next" }.Concat(year.Select(d => "year-" + d)).Append("next")) question.Tap(id);
                Assert.IsTrue(question.Tap("send"), "every year is taken alike: " + year);
            }
        }

        /// <summary>
        /// An account from before the question, and one whose app was closed in front of it. As long as there is no answer nobody gets
        /// into the game, the phone claims no band, and the server takes the youngest (PrivacyInfo.Band, AgeServiceTests). Then never again.
        /// </summary>
        [Test]
        public async Task AnOldAccountIsAskedOnce()
        {
            await App().RunAsync();
            var player = _now.State!.PlayerId;
            _band = null;
            for (var starts = 0; starts < 3; starts++)
            {
                SignIn.Leave();
                Directory.Delete(Path.Combine(_folder, "start"), true);
                await App().RunAsync();
                Assert.AreEqual((StartStep.AgeQuestion, false), (_now.Step, SignIn.IsIn));
                CollectionAssert.DoesNotContain(Files(), "start/age-band.txt");
                await _now.RefreshAsync();
                Assert.AreEqual(StartStep.AgeQuestion, _now.Step, "coming back is no way round it");
            }
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual((StartStep.Ready, player), (_now.Step, SignIn.Player));
            await App().RunAsync();
            Assert.AreEqual((StartStep.Ready, 1), (_now.Step, Answers().Length));
        }

        /// <summary>The server cannot take an answer now. Then nobody stands in front of a question that leads nowhere; the server goes on as for the youngest.</summary>
        [Test]
        public async Task AQuestionThatIsClosedIsNotAsked()
        {
            (_band, _ageRefused) = (null, PrivacyErrorCodes.Closed);
            await App().RunAsync();
            Assert.AreEqual(StartStep.Ready, _now.Step);
            CollectionAssert.DoesNotContain(Files(), "start/age-band.txt");
        }

        // Found in the review

        /// <summary>The player chose a new account, and the net was gone just then. It is still that choice at Retry and at the next start: nobody says "deleted", and the band stays.</summary>
        [Test]
        public async Task TheChoiceOfANewAccountIsKept([Values(false, true)] bool closed)
        {
            _band = null;
            await App().RunAsync();
            await AnswerAsync(_now, 3, 2016);
            Put("pulls/1.pull");
            _store.Trouble = SecretState.Lost;
            await App().RunAsync();
            Assert.AreEqual(StartStep.SecretLost, _now.Step);
            _server.Erase();
            (_band, _bandOfDevice) = (null, null);
            _server.Offline = true;
            await _now.StartAnewAsync();
            Assert.AreEqual(StartStep.Offline, _now.Step);
            _server.Offline = false;
            if (closed) App();
            await _now.RunAsync();
            Assert.AreEqual(StartStep.AgeQuestion, _now.Step);
            CollectionAssert.DoesNotContain(Files(), "pulls/1.pull", "it was the old account's");
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual(((PlayerAgeBand?)PlayerAgeBand.Child, (PlayerAgeBand?)PlayerAgeBand.Child), (_band, Answers().Last().PhoneSays));
            Erase();
            await App().RunAsync();
            Assert.AreEqual(StartStep.NewGame, _now.Step, "the choice counted once");
        }

        /// <summary>The account went while the app runs, and nobody here asked for it. The connection logs in anew and gets another player: that is said, and the question comes.</summary>
        [Test]
        public async Task AnotherPlayerInTheMiddleOfTheGameIsSaid([Values(false, true)] bool byAnotherCall)
        {
            await App().RunAsync();
            var old = SignIn.Player;
            _server.Change<ClaimLoginRequest, DailyReply>("IDailyService/ClaimLogin", _ => new DailyReply());
            Erase();
            if (byAnotherCall)
            {
                try
                {
                    await _connection.Service<IDailyService>().ClaimLogin(new ClaimLoginRequest { RequestId = Guid.NewGuid() });
                    Assert.Fail("what the old player wanted was done for the new one");
                }
                catch (RpcException e) { Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(e)); }
                Assert.AreEqual(1, _server.Calls.Count(c => c == "ClaimLogin"), "and only for the old one it was tried");
            }
            else await _now.RefreshAsync();
            for (var i = 0; i < 200 && _now.Step != StartStep.NewGame; i++) await Task.Delay(10); // nobody waits for what the connection found out by itself
            Assert.AreEqual((StartStep.NewGame, false, 1), (_now.Step, SignIn.IsIn, _server.Players));
            CollectionAssert.DoesNotContain(_steps, StartStep.Trouble);
            await App().RunAsync();
            Assert.AreEqual(StartStep.NewGame, _now.Step, "nobody has read it yet");
            await _now.GoOn();
            Assert.AreEqual(StartStep.AgeQuestion, _now.Step);
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual((StartStep.Ready, (PlayerAgeBand?)PlayerAgeBand.Adult), (_now.Step, Answers().Single().PhoneSays));
            Assert.AreNotEqual(old, SignIn.Player);
            Assert.AreEqual(0, Waiting());
        }

        /// <summary>The day is counted by the server. A clock of the phone that is behind, was turned back, or is a day wrong makes no new account.</summary>
        [Test]
        public async Task AClockThatIsWrongMakesNoNewAccount([Values(0, -20, 20)] int always, [Values(0, -1, -19)] int turned)
        {
            _phoneMs = always * Day;
            await App().RunAsync();
            await DeleteAsync(DeletionChoice.AfterWait);
            Erase();
            _server.TimeMs += 14 * Day;
            _phoneMs += turned * Day;
            await App().RunAsync();
            Assert.AreEqual((StartStep.AccountUnsure, 0), (_now.Step, _server.Players));
        }

        [Test]
        public async Task AClockThatIsWrongMakesNoNewAccountInTheGame([Values(0, -20, 20)] int always, [Values(0, -1)] int turned)
        {
            _phoneMs = always * Day;
            await App().RunAsync();
            await DeleteAsync(DeletionChoice.AfterWait);
            Erase();
            _server.TimeMs += 14 * Day;
            _phoneMs += turned * Day;
            await _now.RefreshAsync();
            Assert.AreEqual((StartStep.AccountUnsure, 0), (_now.Step, _server.Players));
        }

        /// <summary>And one that is far wrong keeps nobody out before the day.</summary>
        [Test]
        public async Task AClockThatIsWrongLeavesTheRunningDeletion([Values(0, -20, 20)] int always)
        {
            _phoneMs = always * Day;
            await App().RunAsync();
            await DeleteAsync(DeletionChoice.AfterWait);
            _server.TimeMs += 10 * Day;
            await App().RunAsync();
            Assert.AreEqual(StartStep.Leaving, _now.Step);
        }

        /// <summary>"Delete later", no answer, and the app is not opened for weeks. If it never arrived, it goes out at the next start.</summary>
        [Test]
        public async Task ALostAnswerToADeletionWithAWait([Values(false, true)] bool arrived, [Values(false, true)] bool weeks)
        {
            await App().RunAsync();
            LoseAnswers(4, arrived);
            await DeleteAsync(DeletionChoice.AfterWait);
            Assert.AreEqual(arrived, _deletion.IsRunning);
            StringAssert.Contains("Promised", Text("start/deletion.txt"));
            if (weeks) _server.TimeMs += 20 * Day;
            if (weeks && arrived) Erase();
            await App().RunAsync();
            Assert.AreEqual((weeks ? StartStep.AccountUnsure : StartStep.Leaving, weeks && arrived ? 0 : 1), (_now.Step, _server.Players));
            if (!weeks) return;
            await _now.StartAsync();
            Assert.AreEqual(arrived ? StartStep.NewGame : StartStep.StillThere, _now.Step);
        }

        /// <summary>The app ended right after the note was written. The next start does what was left, and only then the note may go.</summary>
        [Test]
        public async Task WhatWasLeftGoesAtTheNextStart()
        {
            await App().RunAsync();
            var (account, band) = (Text("account.txt"), Text("start/age-band.txt"));
            await DeleteAsync();
            Put("pulls/1.pull");
            Put("export/my-data.json");
            Put("account.txt", account);
            Put("start/age-band.txt", band);
            await App().RunAsync();
            Assert.AreEqual(new[] { "start/deletion.txt" }, Files());
            await _now.StartAsync();
            Assert.AreEqual(StartStep.AgeQuestion, _now.Step);
            await AnswerAsync(_now, 5, 1998);
            Assert.IsNull(Answers().Single().PhoneSays);
        }

        /// <summary>First the note, then the rest: the other way round a start in between would sign in.</summary>
        [Test]
        public async Task TheNoteComesFirst()
        {
            await App().RunAsync();
            Put("pulls/1.pull");
            Directory.Delete(Path.Combine(_folder, "start"), true);
            Put("start"); // a file where the folder should be, so that writing a note is reported at that moment
            var all = new List<bool>();
            _notesReport = _ => all.Add(Files().Contains("account.txt") && Files().Contains("pulls/1.pull"));
            await DeleteAsync();
            Assert.AreEqual(new[] { true, true }, all.Take(2).ToArray(), "the note that it went out, and the note that it is done");
            Assert.AreEqual(new[] { "start" }, Files());
        }

        /// <summary>Nobody knows whether it is deleted, and the key is lost too. The new account must not find the file of the old one.</summary>
        [Test]
        public async Task ALostKeyAfterALostAnswerLeavesNothing()
        {
            await App().RunAsync();
            Put("export/my-data.json");
            Put("pulls/1.pull");
            LoseAnswers(4);
            await DeleteAsync();
            _store.Trouble = SecretState.Lost;
            await App().RunAsync();
            await _now.StartAsync();
            Assert.AreEqual(StartStep.SecretLost, _now.Step);
            await _now.StartAnewAsync();
            Assert.AreEqual(StartStep.AgeQuestion, _now.Step);
            Assert.AreEqual(new[] { "account.txt", "start/age-band.txt" }, Files());
        }

        /// <summary>A deletion runs and the question is open: one after the other, and Go on does something.</summary>
        [Test]
        public async Task ARunningDeletionAndAnOpenQuestion([Values(false, true)] bool keep)
        {
            await App().RunAsync();
            await DeleteAsync(DeletionChoice.AfterWait);
            _band = null;
            await App().RunAsync();
            Assert.AreEqual(StartStep.Leaving, _now.Step);
            if (keep) await _now.KeepAsync();
            else await _now.GoOn();
            Assert.AreEqual((StartStep.AgeQuestion, false), (_now.Step, SignIn.IsIn));
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual((StartStep.Ready, true, !keep), (_now.Step, SignIn.IsIn, _deletion.IsRunning));
        }

        /// <summary>Two quick taps on Next are no yes: Send does not lie under the same finger, and Next does not send.</summary>
        [Test]
        public async Task ADoubleTapIsNoAnswer()
        {
            _band = null;
            await App().RunAsync();
            await _now.TapAgeAsync("month-5");
            await _now.TapAgeAsync("next");
            foreach (var digit in "1998") await _now.TapAgeAsync("year-" + digit);
            var next = Part(_now, "next").Rect;
            await _now.TapAgeAsync("next");
            await _now.TapAgeAsync("next");
            Assert.AreEqual((StartStep.AgeQuestion, 0), (_now.Step, Answers().Length));
            var send = Part(_now, "send").Rect;
            Assert.IsTrue(send.X + send.Width <= next.X || next.X + next.Width <= send.X);
        }

        [Test]
        public async Task TheDateIsForgottenAlsoAfterRetry()
        {
            _band = null;
            await App().RunAsync();
            LoseAnswers(4);
            await AnswerAsync(_now, 3, 2016);
            await _now.RunAsync();
            Assert.AreEqual((StartStep.Ready, 0, 0), (_now.Step, _now.Age.Month, _now.Age.Year));
            await DeleteAsync();
            await _now.StartAsync();
            Assert.AreEqual((StartStep.AgeQuestion, 0, 0), (_now.Step, _now.Age.Month, _now.Age.Year));
        }

        /// <summary>The storage of the key never opens again. As always the player may give it up after three tries.</summary>
        [Test]
        public async Task AClosedStorageHasAWayOutAfterADeletion([Values(false, true)] bool sure)
        {
            await App().RunAsync();
            if (!sure) LoseAnswers(4);
            await DeleteAsync();
            _store.Trouble = SecretState.Later;
            await App().RunAsync();
            for (var i = 0; i < 3; i++)
            {
                Assert.IsNull(Page(_now).GiveUp);
                await _now.StartAsync();
            }
            Assert.IsNotNull(Page(_now).GiveUp);
            _now.GiveUp();
            Assert.AreEqual(StartStep.SecretLost, _now.Step);
            await _now.StartAnewAsync();
            Assert.AreEqual((StartStep.AgeQuestion, 1), (_now.Step, _server.Players));
        }

        /// <summary>The game is closed for repairs, and the day comes nearer: the way back does not wait for the game.</summary>
        [Test]
        public async Task KeepingTheAccountDoesNotWaitForTheGame()
        {
            await App().RunAsync();
            await DeleteAsync(DeletionChoice.AfterWait);
            App();
            foreach (var accident in new[] { FakeServer.Accident.None, FakeServer.Accident.None, FakeServer.Accident.BadRequest }) _server.Accidents.Enqueue(accident);
            await _now.RunAsync();
            Assert.AreEqual(StartStep.Leaving, _now.Step);
            _server.Accidents.Clear();
            _server.Accidents.Enqueue(FakeServer.Accident.None);
            _server.Accidents.Enqueue(FakeServer.Accident.BadRequest);
            await _now.KeepAsync();
            Assert.IsFalse(_deletion.IsRunning);
            Assert.AreEqual(StartStep.Trouble, _now.Step);
            await _now.RunAsync();
            Assert.AreEqual(StartStep.Ready, _now.Step);
        }

        /// <summary>The server did it, and the repeat met a fault of the server or an update. That says nothing about the first try.</summary>
        [Test]
        public async Task AFaultAfterALostAnswerLeavesItOpen([Values(FakeServer.Accident.Fault, FakeServer.Accident.UnknownCall)] FakeServer.Accident fault)
        {
            await App().RunAsync();
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            _server.Accidents.Enqueue(fault);
            try { await DeleteAsync(); }
            catch (RpcException) { }
            await App().RunAsync();
            Assert.AreEqual((StartStep.AccountUnsure, 0), (_now.Step, _server.Players));
        }

        /// <summary>The start is cut at every single call. It always ends with the truth, and with one account.</summary>
        [Test]
        public async Task CutAtEveryCall([Values(0, 1, 2, 3, 4, 5, 6, 7)] int at, [Values(false, true)] bool arrived)
        {
            await App().RunAsync();
            LoseAnswers(4, arrived);
            await DeleteAsync();
            await App().RunAsync();
            for (var i = 0; i < at; i++) _server.Accidents.Enqueue(FakeServer.Accident.None);
            LoseAnswers(4);
            await _now.StartAsync();
            _server.Accidents.Clear();
            await App().RunAsync();
            await _now.StartAsync();
            Assert.AreEqual((arrived ? StartStep.NewGame : StartStep.StillThere, 1), (_now.Step, _server.Players));
        }

        /// <summary>Retry while the deletion is on its way: its own answer comes first, and no login goes out beside it.</summary>
        [Test]
        public async Task RetryWaitsForTheDeletion()
        {
            await App().RunAsync();
            _server.Offline = true;
            await _now.RefreshAsync();
            _server.Offline = false;
            var answer = new TaskCompletionSource<bool>();
            _server.Slow = () => answer.Task;
            var deleting = DeleteAsync();
            _server.Slow = null;
            var logins = _server.Calls.Count(c => c == "Login");
            var retry = _now.RunAsync();
            await Task.Delay(50);
            Assert.AreEqual((logins, false), (_server.Calls.Count(c => c == "Login"), retry.IsCompleted));
            answer.SetResult(true);
            await deleting;
            await retry;
            Assert.AreEqual((StartStep.AccountGone, 0, logins), (_now.Step, _server.Players, _server.Calls.Count(c => c == "Login")));
        }

        /// <summary>The question is also asked in the menus (AgePopUp). What the phone knows goes along there too, and the band that comes back is kept.</summary>
        [Test]
        public async Task AnAnswerFromTheMenusKnowsThePhone()
        {
            (_band, _ageRefused) = (null, PrivacyErrorCodes.Closed);
            await App().RunAsync();
            Put("start/age-band.txt", "YoungTeen");
            await App().RunAsync();
            Assert.AreEqual(StartStep.Ready, _now.Step);
            _ageRefused = null;
            await _connection.Service<IPrivacyService>().AnswerAge(new AnswerAgeRequest { RequestId = Guid.NewGuid(), Year = 2016, Month = 3, Salt = new byte[32] });
            Assert.AreEqual(PlayerAgeBand.YoungTeen, Answers().Single().PhoneSays);
            Assert.AreEqual("Child", Text("start/age-band.txt"));
        }

        // T-098: what the last review left over

        /// <summary>
        /// A file of the old account that the phone does not let go of. Start says so twice, and the third time the player goes on. What is
        /// left is written down, and a later start takes away that and nothing of the new account.
        /// </summary>
        [Test]
        public async Task LeftoverFilesStopNobody([Values(false, true)] bool sure, [Values(false, true)] bool closed)
        {
            await App().RunAsync();
            Put("pulls/1.pull");
            Put("pulls/2.pull");
            Put("result/1.result");
            _held.Add("pulls/1.pull");
            _notesReport = _ => { };
            if (!sure) LoseAnswers(4);
            await DeleteAsync();
            if (closed) await App().RunAsync();
            else await _now.RefreshAsync();
            for (var tries = 1; tries < 3; tries++)
            {
                await _now.StartAsync();
                Assert.AreEqual((sure ? StartStep.AccountGone : StartStep.Trouble, false), (_now.Step, SignIn.IsIn), "try " + tries);
                if (sure) StringAssert.Contains(Words.Text(TextIds.GoneTrouble), Page(_now).Body);
                if (sure) Assert.AreEqual(0, _server.Players);
                else await _now.RunAsync(); // Retry, back to Start
            }
            CollectionAssert.DoesNotContain(Files(), "pulls/2.pull", "one that stays does not hold the others");
            CollectionAssert.DoesNotContain(Files(), "result/1.result");
            await _now.StartAsync();
            if (!sure)
            {
                Assert.AreEqual(StartStep.NewGame, _now.Step);
                await _now.GoOn();
            }
            Assert.AreEqual((StartStep.AgeQuestion, 1), (_now.Step, _server.Players));
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual(StartStep.Ready, _now.Step);
            var player = SignIn.Player;
            Put("pulls/3.pull"); // of the new account

            await App().RunAsync();
            Assert.AreEqual((StartStep.Ready, player), (_now.Step, SignIn.Player), "nobody has to tap Start again");
            Assert.AreEqual(new[] { "account.txt", "pulls/1.pull", "pulls/3.pull", "start/age-band.txt", "start/leftover.txt" }, Files(), "the note stays as long as the file");
            _held.Clear();
            await App().RunAsync();
            Assert.AreEqual(new[] { "account.txt", "pulls/3.pull", "start/age-band.txt" }, Files());
            Assert.AreEqual((StartStep.Ready, player), (_now.Step, SignIn.Player));
        }

        /// <summary>Whichever file it is, before or after the others, in the same place or another.</summary>
        [Test]
        public async Task OneHeldFileKeepsNoOther([Values("cut-ins/times.json", "pulls/1.pull", "pulls/2.pull", "pulls/3.pull", "export/my-data.json")] string held)
        {
            await App().RunAsync();
            foreach (var file in new[] { "cut-ins/times.json", "pulls/1.pull", "pulls/2.pull", "pulls/3.pull", "export/my-data.json" }) Put(file);
            _held.Add(held);
            _notesReport = _ => { };
            await DeleteAsync();
            Assert.AreEqual(new[] { held, "start/deletion.txt" }.OrderBy(f => f, StringComparer.Ordinal), Files());
        }

        /// <summary>The new account may write a file of the same name when the phone lets go of the old one. That one is its own.</summary>
        [Test]
        public async Task ANewFileInTheOldPlaceStays()
        {
            await App().RunAsync();
            Put("cut-ins/times.json", "old");
            _held.Add("cut-ins/times.json");
            _notesReport = _ => { };
            await DeleteAsync();
            for (var tries = 0; tries < 3; tries++) await _now.StartAsync();
            await AnswerAsync(_now, 5, 1998);
            _held.Clear();
            Put("cut-ins/times.json", "new");
            File.SetLastWriteTimeUtc(Path.Combine(_folder, "cut-ins/times.json"), DateTime.UtcNow.AddSeconds(5));
            await App().RunAsync();
            Assert.AreEqual("new", Text("cut-ins/times.json"));
            CollectionAssert.DoesNotContain(Files(), "start/leftover.txt");
        }

        /// <summary>
        /// The phone does not let go of what waited for the old account. The player goes on and is asked, and at no later start anything of it
        /// goes out: else a child could play with the answer of whoever had the phone before. canMark false: the phone cannot even write down
        /// that it is over. Then Start does not go on, because nothing else would hold it back.
        /// </summary>
        [Test]
        public async Task WhatWaitedAndIsHeldNeverGoesOut([Values(false, true)] bool sure, [Values(false, true)] bool canMark)
        {
            await AnswerThatWaits();
            _server.Change<ClaimLoginRequest, DailyReply>("IDailyService/ClaimLogin", _ => new DailyReply());
            _server.Offline = true;
            try { await _connection.Service<IDailyService>().ClaimLogin(new ClaimLoginRequest { RequestId = Guid.NewGuid() }); }
            catch (RpcException) { }
            _server.Offline = false;
            var waited = Files().Where(f => f.StartsWith("waiting/", StringComparison.Ordinal)).ToArray();
            Assert.AreEqual(2, waited.Length);
            foreach (var file in waited)
            {
                _held.Add(file);
                if (!canMark) Directory.CreateDirectory(Path.Combine(_folder, file + ".gone")); // no file can be written there
            }
            _notesReport = _ => { };
            if (!sure) LoseAnswers(4);
            await DeleteAsync();
            for (var starts = 0; starts < 2; starts++)
            {
                await App().RunAsync();
                for (var taps = 0; taps < 4 && !canMark; taps++)
                {
                    await _now.StartAsync();
                    if (_now.Step == StartStep.Trouble) await _now.RunAsync();
                }
                if (canMark && _now.WaitsForStart) await _now.StartAsync();
                if (_now.Step == StartStep.NewGame) await _now.GoOn();
                Assert.AreEqual(canMark ? StartStep.AgeQuestion : sure ? StartStep.AccountGone : StartStep.AccountUnsure, _now.Step, "start " + starts);
                if (sure && !canMark) Assert.AreEqual(0, _server.Players, "and nobody was made for nothing");
            }
            _held.Clear();
            await App().RunAsync();
            if (!canMark) await _now.StartAsync();
            if (_now.Step == StartStep.NewGame) await _now.GoOn();
            Assert.AreEqual((StartStep.AgeQuestion, 0), (_now.Step, Waiting()), "asked, and the old files are gone");
            Assert.AreEqual(0, Answers().Length);
            CollectionAssert.DoesNotContain(_server.Calls, "ClaimLogin");
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual((StartStep.Ready, 1998), (_now.Step, Answers().Single().Year));
        }

        /// <summary>Three tries for each deletion, also when the app was never closed in between.</summary>
        [Test]
        public async Task TheNextDeletionCountsItsOwnTries()
        {
            await App().RunAsync();
            Put("pulls/1.pull");
            _held.Add("pulls/1.pull");
            _notesReport = _ => { };
            await DeleteAsync();
            for (var tries = 0; tries < 3; tries++) await _now.StartAsync();
            await AnswerAsync(_now, 5, 1998);
            Assert.AreEqual(StartStep.Ready, _now.Step);
            await DeleteAsync();
            await _now.StartAsync();
            Assert.AreEqual((StartStep.AccountGone, 0), (_now.Step, _server.Players));
        }

        /// <summary>
        /// How often each cut-in was seen belongs to the account, in the file and in the app that runs. How the player wants them belongs to
        /// the phone. The other half, that Impact forgets when it is asked: ImpactTests.TheCountsGoWithTheAccount.
        /// </summary>
        [Test]
        public async Task TheCountsOfCutInsGo([Values(false, true)] bool closed)
        {
            await App().RunAsync();
            Put("cut-ins.json");
            Put("cut-ins/times.json");
            Put("cut-ins/times.json.new");
            var forgot = 0;
            AccountPlaces.AddMemory("Impact", () => forgot++);
            if (closed) LoseAnswers(4);
            await DeleteAsync();
            if (closed)
            {
                Assert.AreEqual((0, true), (forgot, Files().Contains("cut-ins/times.json")), "nobody knows yet");
                await App().RunAsync();
                await _now.StartAsync();
            }
            Assert.Greater(forgot, 0);
            Assert.AreEqual(new[] { "cut-ins.json" }, Files().Where(f => f.StartsWith("cut-ins", StringComparison.Ordinal)).ToArray());
        }

        /// <summary>Nearer than a day nobody logs in by itself. The page then says what is still to come, and only after that hour what was to be.</summary>
        [Test]
        public async Task TheLastDayIsStillAhead([Values(1, 23)] int hoursBefore)
        {
            const long hour = Day / 24;
            await App().RunAsync();
            await DeleteAsync(DeletionChoice.AfterWait);
            _server.TimeMs += (14 * Day) - (hoursBefore * hour);
            await App().RunAsync();
            Assert.AreEqual(StartStep.AccountUnsure, _now.Step);
            StringAssert.Contains("is to be deleted on 2027-01-08", Page(_now).Body);
            StringAssert.DoesNotContain("was to be", Page(_now).Body);
            _server.TimeMs += hoursBefore * hour;
            StringAssert.Contains("was to be deleted on 2027-01-08", Page(_now).Body);
            _phoneMs = -Day; // somebody turns the clock back
            await App().RunAsync();
            Assert.AreEqual(StartStep.AccountUnsure, _now.Step);
        }

        /// <summary>The phone has seen a later time than its clock says now: the day is over, however early the clock is.</summary>
        [Test]
        public async Task TheLatestTimeSeenEndsTheLastDay([Values(-1, 1)] int hourSeen)
        {
            const long hour = Day / 24;
            await App().RunAsync();
            var player = SignIn.Player;
            var ends = _server.TimeMs + (2 * hour);
            Put("start/deletion.txt", string.Join("\n", "deletion-2", "Promised", player, ends, 0, ends + (hourSeen * hour)));
            await App().RunAsync();
            Assert.AreEqual(StartStep.AccountUnsure, _now.Step);
            StringAssert.Contains(hourSeen < 0 ? "is to be deleted on" : "was to be deleted on", Page(_now).Body);
        }

        /// <summary>
        /// The session ended beside a deletion, and nobody knows why. If the account is still there, the month and year that were typed
        /// still count. If it is gone, they go with it, and in both cases nothing else that waited goes out.
        /// </summary>
        [Test]
        public async Task AnUnsureDeletionKeepsTheAnswer([Values(false, true)] bool happened, [Values(false, true)] bool closed, [Values(false, true)] bool lostKey)
        {
            await AnswerThatWaits();
            _server.Change<ClaimLoginRequest, DailyReply>("IDailyService/ClaimLogin", _ => new DailyReply());
            _server.Offline = true;
            try { await _connection.Service<IDailyService>().ClaimLogin(new ClaimLoginRequest { RequestId = Guid.NewGuid() }); }
            catch (RpcException) { }
            _server.Offline = false;
            Assert.AreEqual(2, Waiting());
            _server.Accidents.Enqueue(happened ? FakeServer.Accident.LostAnswer : FakeServer.Accident.LostOnTheWay);
            if (!happened) _server.EndSession();
            await DeleteAsync();
            Assert.AreEqual((StartStep.AccountUnsure, 1), (_now.Step, Waiting()), "only the answer about the age");
            if (closed) await App().RunAsync();
            if (lostKey) _store.Trouble = SecretState.Lost;
            await _now.StartAsync();
            if (lostKey)
            {
                _store.Trouble = null;
                _store.Secret = null; // the old one opens nothing any more
                await _now.StartAnewAsync();
            }
            var isOld = !happened && !lostKey;
            Assert.AreEqual((isOld ? 1 : 0, 0), (Answers().Length, Waiting()), "it never lands on another account");
            CollectionAssert.DoesNotContain(_server.Calls, "ClaimLogin");
            if (isOld) Assert.AreEqual((StartStep.StillThere, (PlayerAgeBand?)PlayerAgeBand.Child), (_now.Step, _band));
            if (_now.Step == StartStep.StillThere || _now.Step == StartStep.NewGame) await _now.GoOn();
            Assert.AreEqual(isOld ? StartStep.Ready : StartStep.AgeQuestion, _now.Step);
        }

        /// <summary>The same when the phone has forgotten whose account it was: then nobody can say that the answer belongs to this one.</summary>
        [Test]
        public async Task AnAnswerOfNobodyKnownIsDropped()
        {
            await AnswerThatWaits();
            Erase();
            Put("start/deletion.txt", "broken");
            File.Delete(Path.Combine(_folder, "account.txt"));
            await App().RunAsync();
            await _now.StartAsync();
            Assert.AreEqual((StartStep.AgeQuestion, 0, 0), (_now.Step, Waiting(), Answers().Length));
        }

        /// <summary>
        /// The app is not closed after a deletion. The end of the last fight is out of reach then, and now it is gone too. The other half, that
        /// the keeper forgets when it is asked: ResultTests.TheKeeperForgetsWithTheAccount.
        /// </summary>
        [Test]
        public async Task TheOldFightLeavesTheMemory()
        {
            await App().RunAsync();
            var isIn = true;
            AccountPlaces.AddMemory("Results", () => isIn = false);
            await _now.RefreshAsync();
            Assert.IsTrue(isIn);
            await DeleteAsync();
            Assert.IsFalse(isIn);
        }

        // Criterion 6

        /// <summary>Nothing lies over another, every button is large enough for a finger, and tools/ui gets every page to measure.</summary>
        [Test]
        public async Task EveryPageOfTheQuestionStandsOnThreeGlasses()
        {
            _band = null;
            var flow = App();
            await flow.RunAsync();
            Check("Month", "month-5", "next");
            Check("Year", "year-1", "year-9", "year-9", "year-8");
            Check("Typed", "next");
            Check("Both", "change");
            var wrong = new AgeQuestion();
            wrong.Wrong(PrivacyErrorCodes.TooLongAgo);
            Draw("Wrong", StartLayout.For(Words.Text(TextIds.Title), wrong, Words));

            void Check(string name, params string[] taps)
            {
                var page = StartLayout.For(Words.Text(TextIds.Title), flow.Age, Words);
                var hero = page.Elements.Single(e => e.Id == "hero").Rect;
                Assert.GreaterOrEqual(page.Elements.Single(e => e.Id == "box").Rect.Y, hero.Y + .28f * hero.Height, name + ": her face is free");
                Draw(name, page);
                foreach (var tap in taps) Assert.IsTrue(flow.TapAgeAsync(tap).IsCompleted);
            }
        }

        private static void Draw(string name, ScreenLayout layout)
        {
            var box = layout.Elements.Single(e => e.Id == "box").Rect;
            var inside = layout.Elements.SkipWhile(e => e.Id != "box").Skip(1).ToArray();
            foreach (var e in inside)
            {
                Assert.IsTrue(e.Rect.X >= box.X && e.Rect.Y >= box.Y && e.Rect.X + e.Rect.Width <= box.X + box.Width && e.Rect.Bottom <= box.Bottom, e.Id + " is in the box");
                foreach (var other in inside.Where(o => o != e))
                    Assert.IsTrue(e.Rect.Bottom <= other.Rect.Y || other.Rect.Bottom <= e.Rect.Y || e.Rect.X + e.Rect.Width <= other.Rect.X || other.Rect.X + other.Rect.Width <= e.Rect.X, name + ": " + e.Id + " and " + other.Id);
                if (e.Part != "text") Assert.That(e.Rect.Height, Is.GreaterThanOrEqualTo(120), e.Id);
            }
            foreach (var (glassName, glass) in KitFiles.Glasses)
                PreviewFile.Write(Path.Combine(KitFiles.Assets, "../Build"), "Start-Age" + name, glassName, Composer.Pieces(layout, new Placing(glass, layout), KitFiles.Plain()).ToArray(), KitFiles.Plain(), glass);
        }

        private static StartPage Page(StartFlow flow) => StartPage.For(flow, Words, false);

        private static IReadOnlyList<Element> Parts(StartFlow flow) => flow.Age.Parts(Words);

        private static Element Part(StartFlow flow, string id) => Parts(flow).Single(e => e.Id == id);

        private static async Task AnswerAsync(StartFlow flow, int month, int year)
        {
            await flow.TapAgeAsync("month-" + month);
            await flow.TapAgeAsync("next");
            foreach (var digit in year.ToString(System.Globalization.CultureInfo.InvariantCulture)) await flow.TapAgeAsync("year-" + digit);
            await flow.TapAgeAsync("next");
            await flow.TapAgeAsync("send");
        }

        private AnswerAgeRequest[] Answers() => _server.Arrived.Where(a => a.Call.EndsWith("/AnswerAge", StringComparison.Ordinal)).Select(a => MessagePackSerializer.Deserialize<AnswerAgeRequest>(a.Bytes)).ToArray();

        private int Deletions() => _server.Calls.Count(c => c == "DeleteAccount");

        /// <summary>All the tries of one call. first: the server got the first one, and only its answer was lost.</summary>
        private void LoseAnswers(int tries, bool first = true)
        {
            for (var i = 0; i < tries; i++) _server.Accidents.Enqueue(i == 0 && first ? FakeServer.Accident.LostAnswer : FakeServer.Accident.LostOnTheWay);
        }

        private async Task DeleteAsync(DeletionChoice choice = DeletionChoice.Now)
        {
            try { await _connection.Service<IPrivacyService>().DeleteAccount(new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = choice, Seen = new DeletionWarningInfo { Choice = choice, WaitMs = choice == DeletionChoice.AfterWait ? 14 * Day : 0 } }); }
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.NoAnswer || ServerFaults.CodeOf(e) == GameConnection.SignedOutCode) { }
        }

        /// <summary>As the server does it: the account goes, and the band stays with the phone.</summary>
        private void Erase()
        {
            _server.Erase();
            (_bandOfDevice, _band, _deletion) = (_band ?? _bandOfDevice, null, new DeletionInfo());
        }

        private PrivacyInfo Privacy() => new PrivacyInfo { NowMs = _server.TimeMs, AgeAnswered = _band != null, Band = _band, AgeRefused = _ageRefused, Deletion = _deletion };

        private PrivacyInfo Answer(AnswerAgeRequest r)
        {
            Exception No(string code) => FakeServer.Refused(code, PrivacyRefused.Trailer, new PrivacyRefused { Now = Privacy() });
            if (_faultyAnswer) throw new RpcException(new Status(StatusCode.Internal, ErrorCodes.Internal));
            if (_ageRefused != null) throw No(_ageRefused);
            if (_band != null) throw No(PrivacyErrorCodes.AnsweredBefore);
            if (r.Year > 2026) throw No(PrivacyErrorCodes.NotBornYet);
            var says = r.Year > 2013 ? PlayerAgeBand.Child : PlayerAgeBand.Adult;
            _band = new[] { says, r.PhoneSays ?? says, _bandOfDevice ?? says }.Min();
            return Privacy();
        }

        private string[] Files() => Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Select(f => f.Substring(_folder.Length + 1).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToArray();

        private string Text(string file) => File.ReadAllText(Path.Combine(_folder, file));

        private void Put(string file, string text = "something")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_folder, file))!);
            File.WriteAllText(Path.Combine(_folder, file), text);
        }

        private void Remove(string file)
        {
            if (_held.Contains(file.Substring(_folder.Length + 1).Replace('\\', '/'))) throw new IOException("held");
            File.Delete(file);
        }

        /// <summary>The app is started: the same phone, the same server, and nothing in memory.</summary>
        private StartFlow App(string version = "1.0")
        {
            SignIn.Leave();
            _connection = _server.Connect(new WaitingRequests(Path.Combine(_folder, "waiting"), version, () => _server.TimeMs + _phoneMs, _reported.Add, Remove), () => _server.TimeMs + _phoneMs);
            var notes = new PhoneNotes(Path.Combine(_folder, "start"), problem => _notesReport(problem), Remove, Path.Combine(_folder, "cut-ins"), Path.Combine(_folder, "pulls"), Path.Combine(_folder, "result"), Path.Combine(_folder, "taps"), Path.Combine(_folder, "arena-taps"), Path.Combine(_folder, "export"));
            var flow = _now = new StartFlow(new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }), _connection, _ => { }, notes, () => _server.TimeMs + _phoneMs);
            flow.Changed += () => _steps.Add(flow.Step);
            flow.TellSignIn(() => flow == _now);
            return flow;
        }
    }
}
