using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Grpc.Core;
using MessagePack;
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

        /// <summary>
        /// The server has done it and its answer is still on the way. Whoever asks meanwhile finds no session, and that must not make
        /// a new player, whether the answer comes late or never.
        /// </summary>
        [Test]
        public async Task ACallBesideADeletionLogsNobodyIn([Values(false, true)] bool answerLost, [Values(false, true)] bool login)
        {
            var phone = await LoggedIn();
            if (answerLost) _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            var deletion = HeldBack(phone, out var comes);
            Func<Task> beside = login ? () => phone.LoginAsync(Secret) : async () => await phone.Service<IPlayerService>().GetState();
            var asked = Fault(beside);
            if (!login) await asked; // a login waits until the deletion is back: one that overtakes it would make a new player
            CollectionAssert.DoesNotContain(_server.Calls.Skip(1), "Login");
            comes.SetResult(true);
            Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await asked));
            try { Assert.IsTrue((await deletion).IsDone); }
            catch (RpcException e) when (answerLost) { Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(e)); }
            CollectionAssert.DoesNotContain(_server.Calls.Skip(1), "Login");
            await NothingIsSent(phone);
        }

        /// <summary>A call that is answered while the deletion is under way says nothing about it: it can have been there first.</summary>
        [Test]
        public async Task AnAnswerBesideADeletionProvesNothing()
        {
            var phone = await LoggedIn();
            var first = new TaskCompletionSource<bool>();
            _server.Slow = () => _server.Calls.Last() == "GetState" ? first.Task : Task.CompletedTask;
            for (var i = 0; i < 4; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            await Fault(async () => await Delete(phone));
            var before = phone.Service<IPlayerService>().GetState().ResponseAsync;
            var deletion = HeldBack(phone, out var comes);
            first.SetResult(true);
            await before;
            Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await Fault(async () => await phone.Service<IPlayerService>().GetState())));
            comes.SetResult(true);
            Assert.IsTrue((await deletion).IsDone);
            await NothingIsSent(phone);
        }

        /// <summary>
        /// Asked for one account, answered when the phone has another one, or none: no page may show it, or book it on whoever is there now.
        /// The answer was there all the same, so nothing goes out a second time.
        /// </summary>
        [Test]
        public async Task AnAnswerOfAnotherAccountReachesNobody([Values(false, true)] bool change, [Values(false, true)] bool newGame, [Values(false, true)] bool deleted)
        {
            var phone = await LoggedIn();
            var comes = new TaskCompletionSource<bool>();
            _server.Slow = () => comes.Task;
            var asked = Fault(async () =>
            {
                if (change) await phone.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() });
                else await phone.Service<IPlayerService>().GetState();
            });
            _server.Slow = null;
            if (deleted) await Delete(phone);
            else
            {
                _server.Erase(); // the session is over, and the next login makes another player
                await Fault(async () => await phone.Service<IPlayerService>().GetState());
            }
            if (deleted && newGame) await phone.SignInAnewAsync(Secret);
            Assert.AreEqual(deleted && !newGame, phone.IsSignedOut);
            var calls = _server.Calls.Length;
            comes.SetResult(true);
            Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await asked));
            Assert.AreEqual(calls, _server.Calls.Length);
            Assert.IsEmpty(Files());
        }

        /// <summary>A deletion that another call found out about first still says that it is done, as long as nobody new is there.</summary>
        [Test]
        public async Task ADeletionIsHeardByWhoeverAskedForIt([Values(false, true)] bool newGame)
        {
            var phone = await LoggedIn();
            var deletion = HeldBack(phone, out var comes);
            await Fault(async () => await phone.Service<IPlayerService>().GetState());
            Assert.IsTrue(phone.IsSignedOut);
            if (newGame) await phone.SignInAnewAsync(Secret);
            comes.SetResult(true);
            if (newGame) Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await Fault(() => deletion)));
            else Assert.IsTrue((await deletion).IsDone);
            Assert.AreEqual(!newGame, phone.IsSignedOut);
        }

        /// <summary>Retry on the start screen is a login. Before it, the connection asks whether the account is still there.</summary>
        [Test]
        public async Task ALoginAfterAnOpenDeletionAsksFirst([Values(false, true)] bool happened)
        {
            var phone = await LoggedIn();
            for (var i = 0; i < 4; i++) _server.Accidents.Enqueue(i == 0 && happened ? FakeServer.Accident.LostAnswer : FakeServer.Accident.LostOnTheWay);
            await Fault(async () => await Delete(phone));
            if (happened)
            {
                Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await Fault(() => phone.LoginAsync(Secret))));
                await NothingIsSent(phone);
                return;
            }
            await phone.LoginAsync(Secret);
            Assert.IsFalse(phone.IsSignedOut);
            Assert.AreEqual(1, _server.Players);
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

        /// <summary>
        /// The month of birth waits on the phone only until the server has answered, so that closing the app is no way to another date.
        /// Meanwhile another date is not sent: the first one goes instead.
        /// </summary>
        [Test]
        public async Task TheMonthOfBirthWaitsUntilItIsAnswered()
        {
            var phone = await LoggedIn();
            var answer = new AnswerAgeRequest { RequestId = Guid.NewGuid(), Year = 1998, Month = 5, Salt = new byte[32] };
            _server.Offline = true;
            await Fault(async () => await phone.Service<IPrivacyService>().AnswerAge(answer));
            Assert.AreEqual(1, Files().Length);
            _server.Offline = false;
            await phone.Service<IPrivacyService>().AnswerAge(new AnswerAgeRequest { RequestId = Guid.NewGuid(), Year = 1950, Month = 1, Salt = new byte[32] });
            Assert.AreEqual("AnswerAge", _server.Calls.Last());
            Assert.AreEqual(MessagePackSerializer.Serialize(answer), _server.Arrived.Last().Bytes);
            Assert.IsEmpty(Files());
            var sent = _server.Calls.Length;
            await phone.ResendWaitingAsync();
            Assert.AreEqual(sent, _server.Calls.Length);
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

        /// <summary>The server does it at once, and its first answer waits.</summary>
        private Task<DeletionInfo> HeldBack(GameConnection phone, out TaskCompletionSource<bool> comes)
        {
            var (hold, slow, first) = (comes = new TaskCompletionSource<bool>(), _server.Slow, true);
            _server.Slow = () =>
            {
                if (!first) return slow?.Invoke() ?? Task.CompletedTask;
                first = false;
                return hold.Task;
            };
            return Delete(phone);
        }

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
