using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Grpc.Core;
using NUnit.Framework;

namespace Game.Net.Tests
{
    /// <summary>What the connection says about a deletion, and when: whoever listens writes it on the phone, so that also the next start of the app knows it.</summary>
    public sealed class OpenDeletionTests
    {
        private static readonly byte[] Secret = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

        private const long Day = 86_400_000;

        private readonly List<string> _said = new List<string>();
        private FakeServer _server = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _said.Clear();
            _server = new FakeServer();
            _folder = Path.Combine(Path.GetTempPath(), "game-net-" + Guid.NewGuid().ToString("N"));
            _server.Change<DeleteAccountRequest, DeletionInfo>("IPrivacyService/DeleteAccount", r =>
            {
                if (r.Seen == null) throw FakeServer.Refused(PrivacyErrorCodes.NotWarned);
                if (r.Choice == DeletionChoice.AfterWait) return new DeletionInfo { IsRunning = true, CanTakeBack = true, EndsAtMs = _server.TimeMs + 3 * Day };
                _server.Erase();
                return new DeletionInfo { IsDone = true };
            }).Change<KeepAccountRequest, DeletionInfo>("IPrivacyService/KeepAccount", _ => new DeletionInfo());
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>The app can end at any moment. So it is said before anything leaves the phone.</summary>
        [Test]
        public async Task ItIsSaidBeforeItGoes()
        {
            var phone = await LoggedIn();
            var sentThen = -1;
            phone.DeletionMoved += () =>
            {
                if (sentThen < 0) sentThen = _server.Calls.Count(c => c == "DeleteAccount");
            };
            await Delete(phone);
            Assert.AreEqual(0, sentThen);
            Assert.AreEqual(new[] { "open", "gone for sure" }, _said);
        }

        /// <summary>A later start would send it again, long after the player said yes.</summary>
        [Test]
        public async Task OneAtOnceNeverLiesOnThePhone()
        {
            var phone = await LoggedIn();
            _server.Offline = true;
            await Fault(() => Delete(phone));
            Assert.AreEqual(new[] { "open" }, _said);
            Assert.IsEmpty(Directory.Exists(_folder) ? Directory.GetFiles(_folder) : Array.Empty<string>());
        }

        /// <summary>The code of a sign-in at Apple or Google is a secret for minutes. It goes out again while the app runs, and never into a file.</summary>
        [Test]
        public async Task ACodeOfASignInNeverLiesOnThePhone()
        {
            var phone = await LoggedIn();
            _server.Offline = true;
            await Fault(async () => await phone.Service<ILinkEndingService>().EndLogin(new EndLoginRequest { RequestId = Guid.NewGuid(), Provider = LoginProvider.Apple, Code = "code" }));
            Assert.IsEmpty(Directory.Exists(_folder) ? Directory.GetFiles(_folder) : Array.Empty<string>());
        }

        /// <summary>The session was over. Whether the deletion was the reason, nobody knows.</summary>
        [Test]
        public async Task ALostAnswerIsNotCalledSure()
        {
            var phone = await LoggedIn();
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            await Fault(() => Delete(phone));
            Assert.AreEqual(new[] { "open", "gone perhaps" }, _said);
        }

        [Test]
        public async Task ARefusalAndAnAnswerFromLaterEndIt()
        {
            var phone = await LoggedIn();
            await Fault(() => Delete(phone, seen: null));
            Assert.AreEqual(new[] { "open", "nothing" }, _said);
            _said.Clear();
            for (var i = 0; i < 4; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            await Fault(() => Delete(phone));
            await phone.Service<IPlayerService>().GetState();
            Assert.AreEqual(new[] { "open", "nothing" }, _said, "the account answered, so it is there");
        }

        [Test]
        public async Task ADeletionWithAWaitSaysItsDay()
        {
            var phone = await LoggedIn();
            await Delete(phone, DeletionChoice.AfterWait);
            Assert.AreEqual(new[] { "ends " + _server.TimeMs, "ends " + (_server.TimeMs + 3 * Day) }, _said, "before it goes the day of the warning, and then that of the answer");
            await phone.Service<IPrivacyService>().KeepAccount(new KeepAccountRequest { RequestId = Guid.NewGuid() });
            Assert.AreEqual("nothing", _said.Last());
            _said.Clear();
            await Fault(() => Delete(phone, null, DeletionChoice.AfterWait));
            Assert.AreEqual(new[] { "ends " + _server.TimeMs, "nothing" }, _said, "a refusal takes the day back");
        }

        /// <summary>IPrivacyService, DeletionInfo.IsRunning: after its day a session that is gone is no reason to log in, because that would make a new account.</summary>
        [Test]
        public async Task AfterItsDayNothingLogsInByItself([Values(false, true)] bool before)
        {
            var phone = await LoggedIn();
            await Delete(phone, DeletionChoice.AfterWait);
            _server.TimeMs += 2 * Day - (before ? 1 : 0); // a day to spare: a clock can be a time zone wrong
            if (before) _server.EndSession();
            else _server.Erase();
            _said.Clear();
            if (before)
            {
                await phone.Service<IPlayerService>().GetState();
                Assert.IsFalse(phone.IsSignedOut);
                Assert.AreEqual(1, _server.Players);
                return;
            }
            Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await Fault(async () => await phone.Service<IPlayerService>().GetState())));
            Assert.AreEqual(new[] { "gone perhaps" }, _said);
            Assert.AreEqual(0, _server.Players);
            CollectionAssert.DoesNotContain(_server.Calls.Skip(1), "Login");
        }

        private async Task<GameConnection> LoggedIn()
        {
            var phone = _server.Connect(new WaitingRequests(_folder, "1.0", () => _server.TimeMs, _ => { }));
            phone.DeletionMoved += () => _said.Add(phone.IsSignedOut ? phone.IsDeletionSure ? "gone for sure" : "gone perhaps"
                : phone.IsDeletionOpen ? "open" : phone.AccountEndsAtMs is { } end ? "ends " + end : "nothing");
            await phone.LoginAsync(Secret);
            return phone;
        }

        private static Task Delete(GameConnection phone, DeletionChoice choice = DeletionChoice.Now) => Delete(phone, new DeletionWarningInfo(), choice);

        private static async Task Delete(GameConnection phone, DeletionWarningInfo? seen, DeletionChoice choice = DeletionChoice.Now) =>
            await phone.Service<IPrivacyService>().DeleteAccount(new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = choice, Seen = seen });

        /// <summary>Not Assert.ThrowsAsync: that stops Unity's main thread, and the call waits for it.</summary>
        private static async Task<RpcException> Fault(Func<Task> call)
        {
            try { await call(); }
            catch (RpcException e) { return e; }
            throw new AssertionException("it went well");
        }
    }
}
