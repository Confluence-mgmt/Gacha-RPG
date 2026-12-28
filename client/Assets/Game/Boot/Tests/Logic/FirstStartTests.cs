using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using Game.Strings;
using Game.UiKit;
using Game.UiKit.Tests;
using MessagePack;
using NUnit.Framework;

namespace Game.Boot.Tests
{
    /// <summary>T-119: "I already have an account" on a phone without one, before anything is made there.</summary>
    public sealed class FirstStartTests
    {
        private static readonly Guid Mine = Guid.NewGuid(), Second = Guid.NewGuid();

        private readonly List<string> _said = new List<string>();
        private readonly List<string> _numbers = new List<string>();
        private readonly Dictionary<string, Guid> _linked = new Dictionary<string, Guid>();
        private PaperLogins _windows = null!;
        private FakeServer _server = null!;
        private FakeSecretStore _store = null!;
        private GameConnection _connection = null!;
        private string _folder = "";
        private string? _refuse;
        private StringTable _words = null!;

        [SetUp]
        public void NewPhone()
        {
            SignIn.Leave();
            _said.Clear();
            _numbers.Clear();
            _linked.Clear();
            _linked["Apple token of me"] = Mine;
            _refuse = null;
            _words = WordFiles.LoadAsync(WordFiles.In(Repo), f => Task.FromResult(File.ReadAllText(Path.Combine(Repo, f))), id => throw new AssertionException("no words: " + id)).Result;
            _windows = new PaperLogins(LoginProvider.Apple, LoginProvider.Google);
            (_server, _store) = (new FakeServer(), new FakeSecretStore());
            _folder = Path.Combine(Path.GetTempPath(), "game-first-" + Guid.NewGuid().ToString("N"));
            _server.Change<BeginSignInRequest, SignInNumber>("ISignInService/BeginSignIn", r =>
            {
                if (r.DeviceSecret.Length != 32) throw FakeServer.Refused(ErrorCodes.BadRequest);
                var number = r.Provider + Convert.ToBase64String(r.DeviceSecret);
                _numbers.Add(number);
                return new SignInNumber { Number = number, Nonce = new string('a', 64), EndsAtMs = _server.TimeMs + 600_000 };
            }).Change<SignInRequest, SignInReply>("ISignInService/SignIn", r =>
            {
                if (_refuse != null) throw FakeServer.Refused(_refuse);
                // As the real one: the number is good once, for this key and this maker.
                if (!_numbers.Remove(r.Login.Number) || r.Login.Number != r.Login.Provider + Convert.ToBase64String(r.DeviceSecret)) throw FakeServer.Refused(LinkingErrorCodes.NumberOver);
                if (!_linked.TryGetValue(r.Login.Provider + " " + r.Login.Token, out var owner)) return new SignInReply();
                if (_server.Opens(r.DeviceSecret) is { } there && there != owner) throw FakeServer.Refused(LinkingErrorCodes.SecretTaken);
                _server.LetIn(r.DeviceSecret, owner);
                return new SignInReply { Found = true, Session = new LoginReply { PlayerId = owner, SessionToken = "first" } };
            });
        }

        [TearDown]
        public void Clean()
        {
            _windows.Dispose();
            SignIn.Leave();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>Line 2 of the ticket. Before the choice the server has heard nothing, and with the old account no guest was ever made.</summary>
        [Test]
        public async Task NoGuestLeftBehind()
        {
            var flow = App();
            await flow.RunAsync();
            await flow.RunAsync();
            Assert.AreEqual((StartStep.FirstStart, 0, true), (flow.Step, _server.Arrived.Count, _store.Secret == null));
            var page = StartPage.For(flow, _words, false);
            Assert.AreEqual(("New game", "I already have an account"), (page.NewGame, page.HaveAccount));

            flow.HaveAccount();
            Assert.AreEqual((StartStep.ChooseLogin, 0), (flow.Step, _server.Arrived.Count));
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual((StartStep.Ready, Mine, 1), (flow.Step, SignIn.Player, _server.Players), "the old account, and nobody else");
            Assert.AreEqual(0, _server.Calls.TakeWhile(c => c != "SignIn").Count(c => c == "Login"));
            Assert.IsTrue(_server.Arrived.Where(a => a.Call.StartsWith("/ISignInService/", StringComparison.Ordinal)).All(a => a.Token == null));

            await (flow = App()).RunAsync();
            Assert.AreEqual((StartStep.Ready, Mine, 1), (flow.Step, SignIn.Player, _server.Players), "from now on as always");
            Assert.IsEmpty(_said);
        }

        /// <summary>The window is closed, or it was opened by mistake: the player goes on as a guest, and with one that never saw the key of the try.</summary>
        [Test]
        public async Task CancellingGoesOnAsAGuest([Values(false, true)] bool closedMeanwhile)
        {
            _windows.Ends = LoginEnd.Cancelled;
            var flow = App();
            await flow.RunAsync();
            flow.HaveAccount();
            await flow.SignInWithAsync(LoginProvider.Google);
            Assert.AreEqual((StartStep.ChooseLogin, true, 0), (flow.Step, flow.Problem == null, _server.Players), "no word: they know");
            var tried = MessagePackSerializer.Deserialize<BeginSignInRequest>(_server.Arrived.Single().Bytes).DeviceSecret;
            if (closedMeanwhile)
            {
                await (flow = App()).RunAsync();
                Assert.AreEqual((StartStep.FirstStart, 0), (flow.Step, _server.Players), "still nobody was made");
            }
            await flow.NewGameAsync();
            Assert.AreEqual((StartStep.Ready, 1), (flow.Step, _server.Players));
            Assert.IsNull(_server.Opens(tried), "a key that the server may know from a sign-in makes no guest");
            var guest = SignIn.Player;
            await (flow = App()).RunAsync();
            Assert.AreEqual((StartStep.Ready, guest), (flow.Step, SignIn.Player));
        }

        /// <summary>
        /// The first page belongs to a phone that never had an account. Whoever has one never sees it again and stays the same player: at any later start, without a network, while the phone keeps
        /// its storage closed, and with the 32 bytes that a version before this page left there.
        /// </summary>
        [Test]
        public async Task NobodyWithAnAccountIsAskedAgain([Values(false, true)] bool isFromBefore)
        {
            if (isFromBefore) _windows.There.Clear();
            var flow = App();
            await flow.RunAsync();
            if (!isFromBefore) await flow.NewGameAsync();
            var (guest, key) = (SignIn.Player, _store.Secret!);
            Assert.AreEqual((StartStep.Ready, 32), (flow.Step, key.Length));
            if (isFromBefore) _windows.There.AddRange(LoginWindows.Both);

            foreach (var how in new[] { "as ever", "offline", "closed", "without the note", "as ever" })
            {
                _server.Offline = how == "offline";
                _store.Trouble = how == "closed" ? SecretState.Later : (SecretState?)null;
                if (how == "without the note") File.Delete(Path.Combine(_folder, "account.txt"));
                var steps = new List<StartStep>();
                flow = App();
                flow.Changed += () => steps.Add(flow.Step);
                await flow.RunAsync();
                CollectionAssert.DoesNotContain(steps, StartStep.FirstStart, how);
                Assert.AreEqual(how == "offline" ? StartStep.Offline : how == "closed" ? StartStep.SecretLater : StartStep.Ready, flow.Step, how);
                if (flow.Step == StartStep.Ready) Assert.AreEqual(guest, SignIn.Player, how);
            }
            Assert.AreEqual(1, _server.Players, "nobody else was made");
            CollectionAssert.AreEqual(key, _store.Secret!);
        }

        [TestCase(LoginEnd.NoAccount)]
        [TestCase(LoginEnd.NoNetwork)]
        [TestCase(LoginEnd.NotAvailable)]
        [TestCase(LoginEnd.TooLate)]
        [TestCase(LoginEnd.Failed)]
        public async Task EachEndOfTheWindowIsSaid(LoginEnd end)
        {
            _windows.Ends = end;
            var flow = await Choosing();
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual((StartStep.ChooseLogin, 0), (flow.Step, _server.Players));
            StringAssert.Contains(_words.Text(flow.Problem!), StartPage.For(flow, _words, false).Body);
        }

        [TestCase(LinkingErrorCodes.Off)]
        [TestCase(LinkingErrorCodes.NotProven)]
        [TestCase(LinkingErrorCodes.NumberOver)]
        [TestCase(LinkingErrorCodes.ProviderAway)]
        [TestCase(LinkingErrorCodes.SecretTaken)]
        [TestCase(PrivacyErrorCodes.NotForThisAccount)]
        [TestCase(PrivacyErrorCodes.Closed)]
        [TestCase(ErrorCodes.BadRequest)]
        [TestCase(ErrorCodes.Internal)]
        public async Task EachNoOfTheServerIsSaid(string code)
        {
            _refuse = code;
            var flow = await Choosing();
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual((StartStep.ChooseLogin, 0), (flow.Step, _server.Players));
            Assert.IsNotNull(flow.Problem);
            StringAssert.Contains(_words.Text(flow.Problem!), StartPage.For(flow, _words, false).Body);
            _refuse = null;
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual(Mine, SignIn.Player, "and again");
        }

        /// <summary>A good login without an account: nothing was made, and both ways are open.</summary>
        [Test]
        public async Task NothingIsLinked()
        {
            var flow = await Choosing();
            await flow.SignInWithAsync(LoginProvider.Google);
            Assert.AreEqual((StartStep.NothingLinked, 0), (flow.Step, _server.Players));
            flow.HaveAccount();
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual((StartStep.Ready, Mine, 1), (flow.Step, SignIn.Player, _server.Players));
        }

        /// <summary>No answer to the sign-in, although the server did it. The next try goes with the same key, so no phone too many hangs on the account.</summary>
        [Test]
        public async Task ALostAnswerCostsNothing([Values(false, true)] bool closedMeanwhile)
        {
            var flow = await Choosing();
            _server.Accidents.Enqueue(FakeServer.Accident.None);
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual((StartStep.ChooseLogin, TextIds.OfflineBody, 1), (flow.Step, flow.Problem, _server.Players));
            if (closedMeanwhile)
            {
                flow = App();
                await flow.RunAsync();
                Assert.AreEqual(StartStep.FirstStart, flow.Step);
                flow.HaveAccount();
            }
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual((StartStep.Ready, Mine, 1), (flow.Step, SignIn.Player, _server.Players));
        }

        /// <summary>The answer to the sign-in with Apple got lost, so that key opens Apple's account. Then the player takes Google, which opens another one: that works, also after a new start.</summary>
        [Test]
        public async Task AnotherLoginAfterALostAnswer([Values(false, true)] bool closedMeanwhile)
        {
            var flow = await Choosing();
            _server.Accidents.Enqueue(FakeServer.Accident.None);
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            await flow.SignInWithAsync(LoginProvider.Apple);
            if (closedMeanwhile)
            {
                flow = App();
                await flow.RunAsync();
                flow.HaveAccount();
            }
            _linked["Google token of me"] = Second;
            await flow.SignInWithAsync(LoginProvider.Google);
            Assert.AreEqual((StartStep.ChooseLogin, TextIds.Refused + LinkingErrorCodes.SecretTaken), (flow.Step, flow.Problem));
            await flow.SignInWithAsync(LoginProvider.Google);
            Assert.AreEqual((StartStep.Ready, Second), (flow.Step, SignIn.Player), "please try again, and then it does");
        }

        /// <summary>Nobody knows whether the account was deleted, and the key is lost: a sign-in could not go on from there, so it is not offered.</summary>
        [Test]
        public async Task NoSignInWhileADeletionIsUnsure()
        {
            new PhoneNotes(Path.Combine(_folder, "start"), _said.Add).Deletion = new DeletionNote(DeletionKind.Asked, Mine);
            _store.Trouble = SecretState.Lost;
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual(StartStep.AccountUnsure, flow.Step);
            await flow.StartAsync();
            Assert.AreEqual((StartStep.SecretLost, false), (flow.Step, flow.CanSignIn));
            Assert.IsNull(StartPage.For(flow, _words, false).HaveAccount);
        }

        /// <summary>The clock of a new phone may be hours wrong, and nobody has asked the server for the time yet.</summary>
        [Test]
        public async Task AWrongClockStopsNoSignIn([Values(-5, 0, 5)] int hours)
        {
            var flow = App(hours * 3_600_000L);
            await flow.RunAsync();
            flow.HaveAccount();
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual(Mine, SignIn.Player);
            Assert.That(_windows.MinutesLeft.Single(), Is.GreaterThan(5).And.LessThanOrEqualTo(10));
        }

        /// <summary>Without a window there is nothing to choose, so the first start is as it always was.</summary>
        [Test]
        public async Task WithoutAWindowNobodyIsAsked()
        {
            _windows.There.Clear();
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual((StartStep.Ready, 1), (flow.Step, _server.Players));
        }

        /// <summary>Only a phone that never had an account is asked. Not one that is locked, and not one whose files say that there was one.</summary>
        [Test]
        public async Task OnlyANewPhoneIsAsked([Values("locked", "a note", "a key")] string how)
        {
            if (how == "locked") _store.Trouble = SecretState.Later;
            if (how == "a key") _store.Secret = new byte[32];
            if (how == "a note") new DeviceAccount(new FakeSecretStore(), Path.Combine(_folder, "account.txt"), _said.Add).Remember(Mine);
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual(how == "locked" ? StartStep.SecretLater : how == "a key" ? StartStep.Ready : StartStep.SecretLost, flow.Step);
        }

        /// <summary>The key is lost, and the account was linked: a sign-in brings it back. Until it does, everything is as before.</summary>
        [Test]
        public async Task ALostKeyComesBackByTheLogin([Values(false, true)] bool noted)
        {
            if (noted) new DeviceAccount(new FakeSecretStore(), Path.Combine(_folder, "account.txt"), _said.Add).Remember(Mine);
            _store.Trouble = SecretState.Lost;
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual((StartStep.SecretLost, true), (flow.Step, flow.CanSignIn));
            flow.HaveAccount();
            _windows.Ends = LoginEnd.Cancelled;
            await flow.SignInWithAsync(LoginProvider.Apple);
            await flow.NewGameAsync();
            Assert.AreEqual((StartStep.SecretLost, 0), (flow.Step, _server.Players), "back to the question, and no guest without a yes");
            flow.HaveAccount();
            _windows.Ends = LoginEnd.Done;
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual((StartStep.Ready, Mine, 1), (flow.Step, SignIn.Player, _server.Players));
        }

        /// <summary>The player gave up waiting for a locked key. It may still come back, so no sign-in takes its place.</summary>
        [Test]
        public async Task AKeyThatMayComeBackIsNotReplaced()
        {
            _store.Trouble = SecretState.Later;
            var flow = App();
            for (var i = 0; i < 3; i++) await flow.RunAsync();
            flow.GiveUp();
            Assert.AreEqual((StartStep.SecretLost, false), (flow.Step, flow.CanSignIn));
            flow.HaveAccount();
            Assert.AreEqual(StartStep.SecretLost, flow.Step);
            Assert.IsEmpty(_store.Saves);
        }

        /// <summary>A phone that cannot keep the key does not even ask the server.</summary>
        [Test]
        public async Task WithoutAPlaceForTheKeyNobodySignsIn()
        {
            _store.SaveProblem = "full";
            var flow = await Choosing();
            await flow.SignInWithAsync(LoginProvider.Apple);
            Assert.AreEqual((StartStep.ChooseLogin, TextIds.PhoneLocked, 0), (flow.Step, flow.Problem, _server.Arrived.Count));
        }

        /// <summary>Another phone signed this one out. The account may still be there, so nobody says that it was deleted.</summary>
        [Test]
        public async Task ASignedOutPhoneIsToldSo()
        {
            var flow = await Choosing();
            await flow.SignInWithAsync(LoginProvider.Apple);
            _server.SignOut(KeyInUse());
            _server.EndSession();
            await (flow = App()).RunAsync();
            Assert.AreEqual((StartStep.NewGame, true), (flow.Step, flow.IsUnasked));
            var body = StartPage.For(flow, _words, false).Body!;
            StringAssert.Contains("another phone signed this one out", body);
            StringAssert.Contains("Move the account", body);
        }

        /// <summary>Every new page on three glasses: nothing over another, large enough for a finger, and both logins the same.</summary>
        [Test]
        public void EveryPageStandsOnThreeGlasses()
        {
            var both = LoginWindows.Both;
            foreach (var (name, page) in new[]
            {
                ("First", For(StartStep.FirstStart)), ("Login", For(StartStep.ChooseLogin)), ("LoginNo", For(StartStep.ChooseLogin, TextIds.LoginEnds + "noaccount")),
                ("Nothing", For(StartStep.NothingLinked)), ("LostLogin", For(StartStep.SecretLost)), ("NewUnasked", For(StartStep.NewGame)),
            })
            {
                var layout = StartLayout.For(_words.Text(TextIds.Title), page);
                var box = layout.Elements.Single(e => e.Id == "box").Rect;
                var inside = layout.Elements.SkipWhile(e => e.Id != "box").Skip(1).ToArray();
                foreach (var e in inside)
                {
                    Assert.IsTrue(e.Rect.Y >= box.Y && e.Rect.Bottom <= box.Bottom, name + ": " + e.Id);
                    foreach (var other in inside.Where(o => o != e)) Assert.IsTrue(e.Rect.Bottom <= other.Rect.Y || other.Rect.Bottom <= e.Rect.Y, name + ": " + e.Id + " and " + other.Id);
                }
                if (page.Apple != null)
                {
                    var (apple, google) = (inside.Single(e => e.Id == "apple"), inside.Single(e => e.Id == "google"));
                    Assert.AreEqual((google.Rect.Width, google.Rect.Height, google.Part, google.Rect.X), (apple.Rect.Width, apple.Rect.Height, apple.Part, apple.Rect.X));
                    Assert.Less(apple.Rect.Y, google.Rect.Y);
                }
                foreach (var (glassName, glass) in KitFiles.Glasses)
                    PreviewFile.Write(Path.Combine(KitFiles.Assets, "../Build"), "Start-" + name, glassName, Composer.Pieces(layout, new Placing(glass, layout), KitFiles.Plain()).ToArray(), KitFiles.Plain(), glass);
            }

            StartPage For(StartStep step, string? problem = null) => StartPage.For(step, _words, step == StartStep.SecretLost ? Mine : (Guid?)null, false, problem: problem, logins: both, canSignIn: true, unasked: true);
        }

        private async Task<StartFlow> Choosing()
        {
            var flow = App();
            await flow.RunAsync();
            flow.HaveAccount();
            return flow;
        }

        /// <summary>From the last login that arrived.</summary>
        private byte[] KeyInUse() => MessagePackSerializer.Deserialize<LoginRequest>(_server.Arrived.Last(a => a.Call == GameConnection.LoginCall).Bytes).DeviceSecret;

        private StartFlow App(long phoneAheadMs = 0)
        {
            SignIn.Leave();
            long Now() => _server.TimeMs + phoneAheadMs;
            _connection = _server.Connect(new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", Now, _said.Add), Now);
            var flow = new StartFlow(new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }), _connection, e => throw new AssertionException(e.ToString()), new PhoneNotes(Path.Combine(_folder, "start"), _said.Add), Now);
            flow.TellSignIn(() => true);
            return flow;
        }

        private static string Repo
        {
            get
            {
                var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
                while (folder != null && !File.Exists(Path.Combine(folder.FullName, "strings", "text.en.json"))) folder = folder.Parent;
                return folder!.FullName;
            }
        }
    }
}
