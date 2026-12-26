using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Grpc.Core;
using NUnit.Framework;

namespace Game.Net.Tests
{
    /// <summary>After the account was deleted: whoever asks, nothing is sent and nobody is made anew, until the player begins a new game.</summary>
    public sealed class SignedOutTests
    {
        private static readonly byte[] Secret = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

        private FakeServer _server = null!;
        private string _folder = "";
        private bool _waits;

        [SetUp]
        public void NewPhone()
        {
            (_server, _waits) = (new FakeServer(), false);
            _folder = Path.Combine(Path.GetTempPath(), "game-net-" + Guid.NewGuid().ToString("N"));
            _server.Change<DeleteAccountRequest, DeletionInfo>("IPrivacyService/DeleteAccount", r =>
            {
                if (r.Choice != DeletionChoice.Now || _waits) return new DeletionInfo { IsRunning = true };
                _server.Erase();
                return new DeletionInfo { IsDone = true };
            }).Change<AnswerAgeRequest, PrivacyInfo>("IPrivacyService/AnswerAge", _ => new PrivacyInfo { AgeAnswered = true });
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public async Task ADeletedAccountIsSignedOut()
        {
            var phone = await LoggedIn();
            Assert.IsFalse(phone.IsSignedOut);
            Assert.IsTrue((await Delete(phone)).IsDone);
            await NothingIsSent(phone);
        }

        /// <summary>The server did it and nobody heard. The repeat finds no session, and that must not make a new player.</summary>
        [Test]
        public async Task AlsoWhenTheAnswerIsLost()
        {
            var phone = await LoggedIn();
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await Fault(async () => await Delete(phone))));
            Assert.AreEqual(new[] { "Login", "DeleteAccount", "DeleteAccount" }, _server.Calls);
            await NothingIsSent(phone);
        }

        /// <summary>No answer at all, and then somebody else on the phone asks first.</summary>
        [Test]
        public async Task AlsoWhenAnotherCallFindsItOut()
        {
            var phone = await LoggedIn();
            for (var i = 0; i < 4; i++) _server.Accidents.Enqueue(i == 0 ? FakeServer.Accident.LostAnswer : FakeServer.Accident.LostOnTheWay);
            Assert.AreEqual(ServerFault.NoAnswer, ServerFaults.Of(await Fault(async () => await Delete(phone))));
            Assert.IsFalse(phone.IsSignedOut, "nobody knows yet");
            Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await Fault(async () => await phone.Service<IPlayerService>().GetState())));
            await NothingIsSent(phone);
        }

        /// <summary>A session that ends in the ordinary way is no deletion, neither before it nor after one that never happened.</summary>
        [Test]
        public async Task AnOrdinaryEndOfTheSessionStillLogsIn()
        {
            var phone = await LoggedIn();
            _server.EndSession();
            _waits = true;
            Assert.IsTrue((await Delete(phone)).IsRunning, "a deletion that finds no session at once logs in and goes on");
            for (var i = 0; i < 4; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            await Fault(async () => await Delete(phone));
            await phone.Service<IPlayerService>().GetState();
            _server.EndSession();
            await phone.Service<IPlayerService>().GetState();
            Assert.IsFalse(phone.IsSignedOut);
            Assert.AreEqual(1, _server.Players);
        }

        [Test]
        public async Task OnlyANewGameEndsIt()
        {
            var phone = await LoggedIn();
            var old = (await phone.Service<IPlayerService>().GetState()).PlayerId;
            await Delete(phone);
            var renewed = 0;
            phone.Renewed += () => renewed++;
            _server.Offline = true;
            Assert.AreEqual(ServerFault.NoAnswer, ServerFaults.Of(await Fault(() => phone.SignInAnewAsync(Secret))));
            Assert.IsTrue(phone.IsSignedOut, "without an answer nothing begins");
            _server.Offline = false;
            var login = await phone.SignInAnewAsync(Secret);
            Assert.AreNotEqual(old, login.PlayerId);
            Assert.IsFalse(phone.IsSignedOut);
            Assert.AreEqual(1, renewed, "StartFlow opens the day for the new player");
            Assert.AreEqual(login.PlayerId, (await phone.Service<IPlayerService>().GetState()).PlayerId);
            try { await phone.SignInAnewAsync(Secret); }
            catch (InvalidOperationException) { return; }
            Assert.Fail("a second new game would throw the first one away");
        }

        /// <summary>The day and month of birth go to the server and nowhere else. A repeat still has the same bytes as long as the app runs.</summary>
        [Test]
        public async Task TheMonthOfBirthNeverLiesOnThePhone()
        {
            var phone = await LoggedIn();
            var answer = new AnswerAgeRequest { RequestId = Guid.NewGuid(), Year = 1998, Month = 5, Salt = new byte[32] };
            _server.Offline = true;
            await Fault(async () => await phone.Service<IPrivacyService>().AnswerAge(answer));
            Assert.IsEmpty(Files());
            _server.Offline = false;
            await phone.ResendWaitingAsync();
            Assert.AreEqual("AnswerAge", _server.Calls.Last());
        }

        private async Task NothingIsSent(GameConnection phone)
        {
            Assert.IsTrue(phone.IsSignedOut);
            Assert.IsEmpty(Files(), "what waited belonged to the old player");
            var before = _server.Calls.Length;
            foreach (var call in new Func<Task>[]
            {
                async () => await phone.Service<IPlayerService>().GetState(),
                async () => await phone.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() }),
                () => phone.LoginAsync(Secret),
            }) Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await Fault(call)));
            await phone.ResendWaitingAsync();
            Assert.AreEqual(before, _server.Calls.Length);
            Assert.AreEqual(0, _server.Players);
        }

        private static async Task<DeletionInfo> Delete(GameConnection phone) =>
            await phone.Service<IPrivacyService>().DeleteAccount(new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = new DeletionWarningInfo() });

        private async Task<GameConnection> LoggedIn()
        {
            var phone = _server.Connect(new WaitingRequests(_folder, "1.0", () => _server.TimeMs, _ => { }));
            await phone.LoginAsync(Secret);
            return phone;
        }

        private string[] Files() => Directory.Exists(_folder) ? Directory.GetFiles(_folder) : Array.Empty<string>();

        /// <summary>Not Assert.ThrowsAsync: that stops Unity's main thread, and the call waits for it.</summary>
        private static async Task<RpcException> Fault(Func<Task> call)
        {
            try { await call(); }
            catch (RpcException e) { return e; }
            throw new AssertionException("it went well");
        }
    }
}
