using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Contracts;
using Grpc.Core;
using MagicOnion;
using NUnit.Framework;

namespace Game.Net.Tests
{
    /// <summary>In dotnet and in Unity. The same net code against the real server: client/Dotnet/ServerTests.</summary>
    public sealed class NetTests
    {
        private const long Hour = 3_600_000;

        private static readonly byte[] Secret = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

        private FakeServer _server = null!;
        private string _folder = "";
        private long _now;

        [SetUp]
        public void NewPhone()
        {
            _server = new FakeServer();
            _folder = Path.Combine(Path.GetTempPath(), "game-net-" + Guid.NewGuid().ToString("N"));
            _now = _server.TimeMs;
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public async Task RetryKeepsRequestId()
        {
            var phone = await LoggedIn();
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            _server.Accidents.Enqueue(FakeServer.Accident.TryAgain);
            var before = _server.Changes;

            var reply = await phone.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() });

            Assert.AreEqual(_server.TimeMs, reply.Daily.ServerTimeMs);
            Assert.AreEqual(new[] { "Login", "Open", "Open", "Open" }, _server.Calls);
            Assert.AreEqual(1, _server.Arrived.Skip(1).Select(a => BitConverter.ToString(a.Bytes)).Distinct().Count(), "a repeat is the same bytes");
            Assert.AreEqual(before + 1, _server.Changes, "it happened once");
            Assert.IsEmpty(Files());
        }

        [Test]
        public async Task ALostAnswerSurvivesTheEndOfTheApp()
        {
            var request = new OpenDailyRequest { RequestId = Guid.NewGuid() };
            await LoseTheAnswer(await LoggedIn(), request);
            Assert.AreEqual(1, Files().Length);
            var sent = _server.Arrived.Last().Bytes;
            var before = _server.Changes;

            _server.Offline = false;
            _now += 23 * Hour;
            var phone = await LoggedIn();
            await phone.ResendWaitingAsync();

            Assert.AreEqual(sent, _server.Arrived.Last().Bytes);
            Assert.AreEqual("Open", _server.Calls.Last());
            Assert.AreEqual(before + 1, _server.Changes, "the login only");
            Assert.IsEmpty(Files());
        }

        [Test]
        public async Task AfterADayItIsDropped() => await IsDropped(() => _now += 24 * Hour + 1);

        [Test]
        public async Task AfterTheClockWasTurnedBackItIsDropped() => await IsDropped(() => _now -= 1);

        [Test]
        public async Task AfterAnUpdateOfTheAppItIsDropped() => await IsDropped(() => { }, version: "1.1");

        [Test]
        public async Task ForAnotherPlayerItIsDropped() => await IsDropped(() => { }, secret: new byte[32]);

        [Test]
        public async Task ABrokenFileIsDropped() => await IsDropped(() =>
        {
            var file = Files().Single();
            File.WriteAllBytes(file, File.ReadAllBytes(file).Reverse().Skip(1).Reverse().ToArray());
        });

        [Test]
        public async Task AFileThatWasNotFinishedIsDropped() => await IsDropped(() => File.Move(Files().Single(), Files().Single() + ".new"));

        private async Task IsDropped(Action change, string version = "1.0", byte[]? secret = null)
        {
            await LoseTheAnswer(await LoggedIn(), new OpenDailyRequest { RequestId = Guid.NewGuid() });
            Assert.AreEqual(1, Files().Length);
            _server.Offline = false;
            change();

            var phone = await LoggedIn(version, secret);
            var arrived = _server.Arrived.Count;
            await phone.ResendWaitingAsync();

            Assert.AreEqual(arrived, _server.Arrived.Count, "it was sent");
            Assert.IsEmpty(Files());
        }

        [Test]
        public async Task AnOldRequestIsNotSentAgainWhileTheAppRuns()
        {
            var phone = await LoggedIn();
            var request = new OpenDailyRequest { RequestId = Guid.NewGuid() };
            await LoseTheAnswer(phone, request);
            _server.Offline = false;
            _now += 24 * Hour + 1;
            var arrived = _server.Arrived.Count;

            var fault = await Fault(async () => await phone.Service<IDailyService>().Open(request));

            Assert.AreEqual(ErrorCodes.RequestIdReused, ServerFaults.CodeOf(fault));
            Assert.AreEqual(arrived, _server.Arrived.Count);
        }

        /// <summary>Phones set their clock right all the time. By seconds or a few minutes back, a repeat is still a repeat. By more nobody knows.</summary>
        [TestCase(-1L, true)]
        [TestCase(-10 * 60_000L, true)]
        [TestCase(-10 * 60_000L - 1, false)]
        public async Task AClockThatSlipsBackLosesNothing(long by, bool sent)
        {
            var phone = await LoggedIn();
            var request = new OpenDailyRequest { RequestId = Guid.NewGuid() };
            await LoseTheAnswer(phone, request);
            _server.Offline = false;
            var changes = _server.Changes;
            _now += by;
            if (sent) await phone.Service<IDailyService>().Open(request);
            else Assert.AreEqual(ErrorCodes.RequestIdReused, ServerFaults.CodeOf(await Fault(async () => await phone.Service<IDailyService>().Open(request))));
            Assert.AreEqual(changes, _server.Changes, "it had happened already");
        }

        [Test]
        public async Task TheSameIdForSomethingElseIsAMistakeOfOurs()
        {
            var phone = await LoggedIn();
            var id = Guid.NewGuid();
            await LoseTheAnswer(phone, new OpenDailyRequest { RequestId = id });
            var caught = "";
            try { await phone.Service<IDailyService>().BuyEnergy(new BuyEnergyRequest { RequestId = id, Offer = "x" }); }
            catch (InvalidOperationException e) { caught = e.Message; }
            StringAssert.Contains("new request id", caught);
        }

        [Test]
        public async Task ARefusalIsAnAnswer()
        {
            var phone = await LoggedIn();
            _server.Accidents.Enqueue(FakeServer.Accident.BadRequest);

            var fault = await Fault(async () => await phone.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() }));

            Assert.AreEqual(ServerFault.Refused, ServerFaults.Of(fault));
            Assert.AreEqual(ErrorCodes.BadRequest, ServerFaults.CodeOf(fault));
            Assert.AreEqual(new[] { "Login", "Open" }, _server.Calls, "no repeat");
            Assert.IsEmpty(Files());
        }

        [Test]
        public async Task AWaitingRequestThatIsRefusedStopsNothing()
        {
            var phone = await LoggedIn();
            await LoseTheAnswer(phone, new OpenDailyRequest { RequestId = Guid.NewGuid() });
            _now++;
            await LoseTheAnswer(phone, new OpenDailyRequest { RequestId = Guid.NewGuid() });
            _server.Offline = false;
            _server.Accidents.Enqueue(FakeServer.Accident.BadRequest);

            await phone.ResendWaitingAsync();

            Assert.AreEqual(new[] { "Login", "Open", "Open", "Open", "Open" }, _server.Calls);
            Assert.IsEmpty(Files());
        }

        [Test]
        public async Task ASessionThatIsOverIsRenewedOnce()
        {
            var phone = await LoggedIn();
            _server.EndSession();

            await phone.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() });

            Assert.AreEqual(new[] { "Login", "Open", "Login", "Open" }, _server.Calls);
            Assert.AreEqual(_server.Arrived[1].Bytes, _server.Arrived[3].Bytes, "the call keeps its id");
            Assert.AreNotEqual(_server.Arrived[0].Bytes, _server.Arrived[2].Bytes, "the login has a new one");
            Assert.AreEqual(1, _server.Players);
        }

        [Test]
        public async Task ManyCallsRenewTheSessionTogether()
        {
            var phone = await LoggedIn();
            _server.EndSession();
            var both = new[] { phone.Service<IPlayerService>().GetState().ResponseAsync, phone.Service<IPlayerService>().GetState().ResponseAsync };
            await Task.WhenAll(both);
            Assert.AreEqual(2, _server.Calls.Count(c => c == "Login"), "a second login would end the session of the first");
        }

        [Test]
        public async Task ASessionThatEndsAtOnceIsNotRenewedForEver()
        {
            var phone = await LoggedIn();
            _server.Accidents.Enqueue(FakeServer.Accident.SessionOver);
            _server.Accidents.Enqueue(FakeServer.Accident.None);
            _server.Accidents.Enqueue(FakeServer.Accident.SessionOver);
            var fault = await Fault(async () => await phone.Service<IPlayerService>().GetState());
            Assert.AreEqual(ServerFault.NotLoggedIn, ServerFaults.Of(fault));
        }

        /// <summary>An earlier try may have happened, and "log in first" does not say.</summary>
        [Test]
        public async Task ARequestWithoutASessionIsKept()
        {
            var phone = await LoggedIn();
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            _server.Accidents.Enqueue(FakeServer.Accident.SessionOver);
            _server.Accidents.Enqueue(FakeServer.Accident.None);
            _server.Accidents.Enqueue(FakeServer.Accident.SessionOver);
            var fault = await Fault(async () => await phone.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() }));
            Assert.AreEqual(ServerFault.NotLoggedIn, ServerFaults.Of(fault));
            Assert.AreEqual(1, Files().Length);
            var sent = _server.Arrived[1].Bytes;

            await phone.LoginAsync(Secret);
            await phone.ResendWaitingAsync();
            Assert.AreEqual(sent, _server.Arrived.Last().Bytes);
            Assert.IsEmpty(Files());
        }

        [Test]
        public async Task ARequestThatNeedsANewerAppIsAnswered()
        {
            var phone = await LoggedIn();
            _server.Accidents.Enqueue(FakeServer.Accident.UpdateNeeded);
            await Fault(async () => await phone.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() }));
            Assert.IsEmpty(Files());
        }

        /// <summary>A network that never says anything: the app stops each try, and soon it stops trying.</summary>
        [Test]
        public async Task SilenceEndsInTime()
        {
            var clock = TimeSpan.Zero;
            _server.Silent = limit => clock += limit;
            for (var i = 0; i < 9; i++) _server.Accidents.Enqueue(FakeServer.Accident.Silence);
            var phone = _server.Connect(new WaitingRequests(_folder, "1.0", () => _now, _ => { }), () => _now, () => clock);

            var fault = await Fault(() => phone.LoginAsync(Secret));

            Assert.AreEqual(ServerFault.NoAnswer, ServerFaults.Of(fault));
            // The first try ends before the patience does, the second after it.
            Assert.AreEqual(2, _server.Limits.Count);
            foreach (var limit in _server.Limits) Assert.That(limit.TotalSeconds, Is.InRange(5, 10));
        }

        /// <summary>Every call of every service in Game.Contracts, so a new one is here by itself. Login has a way of its own, and the test above.</summary>
        private static IEnumerable<string> EveryCall() => Services().SelectMany(service => service.GetMethods().Select(call => service.Name + "/" + call.Name)).Where(call => "/" + call != GameConnection.LoginCall);

        private static IEnumerable<Type> Services() => typeof(IAccountService).Assembly.GetTypes().Where(type => type.IsInterface && type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IService<>)));

        [Test]
        public void AllCallsAreAsked()
        {
            CollectionAssert.IsSubsetOf(new[] { "IPrivacyService/GetDeletionWarning", "IPrivacyService/DeleteAccount", "IPrivacyService/GetExportPart", "IPurchasesService/DeliverPurchase", "IPrivacyService/GetPrivacy", "IPlayerService/GetState" }, EveryCall().ToArray());
            Assert.Greater(EveryCall().Count(), 100);
        }

        /// <summary>
        /// The same for whatever somebody asks who is signed in. In the tests of the server the warning before a deletion once got no answer for four minutes, over a line that
        /// was alive. A player must never wait for that: he is asked whether to try again.
        /// </summary>
        [TestCaseSource(nameof(EveryCall))]
        public async Task SilenceEndsInTimeForEveryCall(string name)
        {
            var clock = TimeSpan.Zero;
            _server.Silent = limit => clock += limit == TimeSpan.MaxValue ? TimeSpan.FromDays(1) : limit;
            var phone = _server.Connect(new WaitingRequests(_folder, "1.0", () => _now, _ => { }), () => _now, () => clock);
            await phone.LoginAsync(Secret);
            _server.Limits.Clear();
            for (var i = 0; i < 9; i++) _server.Accidents.Enqueue(FakeServer.Accident.Silence);
            var service = Services().Single(type => name.StartsWith(type.Name + "/", StringComparison.Ordinal));
            var call = service.GetMethods().Single(method => name == service.Name + "/" + method.Name);

            var fault = await Fault(() =>
            {
                var client = typeof(GameConnection).GetMethod(nameof(GameConnection.Service))!.MakeGenericMethod(service).Invoke(phone, null);
                var answer = call.Invoke(client, call.GetParameters().Select(parameter => Something(parameter.ParameterType)).ToArray())!;
                return (Task)answer.GetType().GetProperty("ResponseAsync")!.GetValue(answer)!;
            });

            Assert.AreEqual(ServerFault.NoAnswer, ServerFaults.Of(fault));
            Assert.AreEqual(2, _server.Limits.Count);
            foreach (var limit in _server.Limits) Assert.That(limit.TotalSeconds, Is.InRange(5, 10));
        }

        private static object? Something(Type type)
        {
            var request = type == typeof(string) ? "" : Activator.CreateInstance(type);
            if (request is IChangeRequest) type.GetProperty(nameof(IChangeRequest.RequestId))!.SetValue(request, Guid.NewGuid());
            return request;
        }

        /// <summary>
        /// A live connection that is never made, with a line that is alive: it ends after one try as well, and what was begun is given up. The questions over it: RoomScreenTests and
        /// StrangerTests (ASilentServerIsNoEndlessWait).
        /// </summary>
        [Test]
        public async Task ALiveConnectionThatNeverComesEndsInTime()
        {
            var (pause, asked) = (new TaskCompletionSource<bool>(), TimeSpan.Zero);
            var before = Hubs.Pause;
            Hubs.Pause = time =>
            {
                asked = time;
                return pause.Task;
            };
            try
            {
                var wire = new NeverConnects(_server);
                var phone = new GameConnection(wire, new WaitingRequests(_folder, "1.0", () => _now, _ => { }), () => _now);
                await phone.LoginAsync(Secret);
                var comes = phone.ConnectAsync<IRoomHub, IRoomHubReceiver>(new NobodyHears());
                while (asked == TimeSpan.Zero) await Task.Yield();
                Assert.IsFalse(comes.IsCompleted);
                pause.SetResult(true);
                var fault = await Fault(() => comes);
                Assert.AreEqual((ServerFault.NoAnswer, NetTimes.OneTry), (ServerFaults.Of(fault), asked));
                Assert.AreSame(wire.GivenUp, await Task.WhenAny(wire.GivenUp, Task.Delay(5000)), "the player has only one connection, this one would stay open");
            }
            finally { Hubs.Pause = before; }
        }

        /// <summary>An answer in time is that answer, a fault is that fault. One that comes too late is told to whoever has to put it away, and a fault that comes too late to nobody.</summary>
        [Test]
        public async Task TheFirstOfAnswerAndLimitCounts()
        {
            var (pause, before) = (new TaskCompletionSource<bool>(), Hubs.Pause);
            Hubs.Pause = _ => pause.Task;
            try
            {
                TaskCompletionSource<int> good = new TaskCompletionSource<int>(), bad = new TaskCompletionSource<int>(), late = new TaskCompletionSource<int>();
                var put = 0;
                var (first, second) = (Hubs.InTimeAsync(good.Task), Hubs.InTimeAsync(bad.Task));
                var third = Hubs.InTimeAsync(late.Task, answer =>
                {
                    put = answer;
                    return Task.CompletedTask;
                });
                good.SetResult(7);
                bad.SetException(new InvalidOperationException("ours"));
                pause.SetResult(true);
                Assert.AreEqual(7, await first);
                try
                {
                    await second;
                    Assert.Fail("a fault is no answer");
                }
                catch (InvalidOperationException e) { Assert.AreEqual("ours", e.Message); }
                Assert.AreEqual(ServerFault.NoAnswer, ServerFaults.Of(await Fault(() => third)));
                late.SetResult(9);
                Assert.AreEqual(9, put);
            }
            finally { Hubs.Pause = before; }
        }

        /// <summary>Ordinary calls go to the stand-in. A live connection is begun, and then nothing comes of it.</summary>
        private sealed class NeverConnects : CallInvoker
        {
            private readonly CallInvoker _rest;

            public NeverConnects(CallInvoker rest) => _rest = rest;

            private readonly TaskCompletionSource<bool> _givenUp = new TaskCompletionSource<bool>();

            public Task GivenUp => _givenUp.Task;

            public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options)
            {
                return new AsyncDuplexStreamingCall<TRequest, TResponse>(new Takes<TRequest>(), new Silent<TResponse>(), new TaskCompletionSource<Metadata>().Task, () => Status.DefaultSuccess, () => new Metadata(), () => _givenUp.TrySetResult(true));
            }

            public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => _rest.AsyncUnaryCall(method, host, options, request);
            public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
            public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
            public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();

            private sealed class Takes<T> : IClientStreamWriter<T>
            {
                public WriteOptions? WriteOptions { get; set; }
                public Task WriteAsync(T message) => Task.CompletedTask;
                public Task CompleteAsync() => Task.CompletedTask;
            }

            private sealed class Silent<T> : IAsyncStreamReader<T>
            {
                public T Current => throw new InvalidOperationException();
                public Task<bool> MoveNext(CancellationToken stop) => new TaskCompletionSource<bool>().Task;
            }
        }

        private sealed class NobodyHears : IRoomHubReceiver
        {
            public void OnRoom(RoomInfo room) { }
            public void OnFight(RoomFightInfo fight) { }
            public void OnSteps(RoomSteps steps) { }
            public void OnResult(RoomResult result) { }
            public void OnReward(RoomReward reward) { }
            public void OnPhrase(RoomPhrase phrase) { }
            public void OnClosed(RoomClosed closed) { }
        }

        /// <summary>A dead connection is found out within one try, with time left for a new one. Otherwise each Retry goes into it again.</summary>
        [Test]
        public void ADeadConnectionIsFoundWithinOneTry()
        {
            Assert.Less(NetTimes.Ping + NetTimes.PingAnswer, NetTimes.OneTry - TimeSpan.FromSeconds(2));
            Assert.Less(NetTimes.Connect, NetTimes.OneTry);
            Assert.Greater(NetTimes.Ping, TimeSpan.Zero);
            // A slow phone network needs seconds, and must not be taken for a dead one.
            Assert.GreaterOrEqual(NetTimes.PingAnswer, TimeSpan.FromSeconds(3));
        }

        [Test]
        public async Task ALoginRepeatsItsBytesAndIsNeverWritten()
        {
            _server.Offline = true;
            var phone = Phone();
            for (var i = 0; i < 2; i++) await Fault(() => phone.LoginAsync(Secret));
            Assert.IsEmpty(_server.Arrived);
            _server.Offline = false;
            // Four tries in all, then the next press of Retry.
            for (var i = 0; i < 4; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            await Fault(() => phone.LoginAsync(Secret));
            Assert.IsEmpty(Files(), "the secret would lie in an open file");
            await phone.LoginAsync(Secret);

            Assert.AreEqual(5, _server.Arrived.Count);
            Assert.AreEqual(1, _server.Arrived.Select(a => BitConverter.ToString(a.Bytes)).Distinct().Count());
            Assert.AreEqual(1, _server.Changes);
            Assert.IsNull(_server.Arrived[0].Token);
        }

        [Test]
        public async Task OnlyLoginAsyncLogsIn()
        {
            var phone = await LoggedIn();
            var caught = false;
            try { await phone.Service<IAccountService>().Login(new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = Secret }); }
            catch (InvalidOperationException) { caught = true; }
            Assert.IsTrue(caught);
            Assert.IsEmpty(Files());
        }

        [Test]
        public async Task GivingUpKeepsTheRequest()
        {
            var phone = await LoggedIn();
            var stop = new CancellationTokenSource();
            stop.Cancel();
            var caught = false;
            try { await phone.Service<IDailyService>().WithCancellationToken(stop.Token).Open(new OpenDailyRequest { RequestId = Guid.NewGuid() }); }
            catch (OperationCanceledException) { caught = true; }
            Assert.IsTrue(caught);
            Assert.AreEqual(1, Files().Length, "nobody knows whether it happened");
        }

        [Test]
        public async Task AFullPhoneStillPlays()
        {
            File.WriteAllText(_folder, "a file where the folder should be");
            try
            {
                var phone = await LoggedIn();
                _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
                await phone.Service<IDailyService>().Open(new OpenDailyRequest { RequestId = Guid.NewGuid() });
                Assert.AreEqual(new[] { "Login", "Open", "Open" }, _server.Calls);
            }
            finally { File.Delete(_folder); }
        }

        [TestCase(StatusCode.Unavailable, ErrorCodes.TryAgain, ServerFault.NoAnswer)]
        [TestCase(StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests, ServerFault.NoAnswer)]
        [TestCase(StatusCode.Internal, "Error starting gRPC call. IOException: broken", ServerFault.NoAnswer)]
        [TestCase(StatusCode.DeadlineExceeded, "", ServerFault.NoAnswer)]
        [TestCase(StatusCode.Unimplemented, "Bad gRPC response. HTTP status code: 404", ServerFault.NoAnswer)]
        [TestCase(StatusCode.Unimplemented, "", ServerFault.NoAnswer)]
        [TestCase(StatusCode.Unimplemented, "Service is unimplemented.", ServerFault.UpdateNeeded)]
        [TestCase(StatusCode.Unimplemented, "Method is unimplemented.", ServerFault.UpdateNeeded)]
        [TestCase(StatusCode.Unavailable, "Service is unimplemented.", ServerFault.NoAnswer)]
        [TestCase(StatusCode.FailedPrecondition, ServerFaults.UpdateNeededCode, ServerFault.UpdateNeeded)]
        [TestCase(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, ServerFault.NotLoggedIn)]
        [TestCase(StatusCode.Internal, ErrorCodes.Internal, ServerFault.Refused)]
        [TestCase(StatusCode.FailedPrecondition, "arena_no_tries_2", ServerFault.Refused)]
        public void WhatAFaultMeans(StatusCode status, string detail, ServerFault expected) =>
            Assert.AreEqual(expected, ServerFaults.Of(new RpcException(new Status(status, detail))));

        [TestCase("https://play.example.com", "https://play.example.com")]
        [TestCase("https://play.example.com:8443/", "https://play.example.com:8443")]
        [TestCase("http://localhost:5000", "http://localhost:5000")]
        [TestCase("http://127.0.0.1:5000", "http://127.0.0.1:5000")]
        [TestCase("http://10.0.2.2:5000", "http://10.0.2.2:5000")]
        [TestCase("http://192.168.1.20:5000", "http://192.168.1.20:5000")]
        [TestCase("http://172.31.0.1:5000", "http://172.31.0.1:5000")]
        [TestCase("http://172.32.0.1:5000", null)]
        [TestCase("http://play.example.com", null)]
        [TestCase("http://10.example.com", null)]
        [TestCase("http://8.8.8.8", null)]
        [TestCase("https://me@localhost:5000", null)] // no dot behind the @: a report with a mail address is not handed over
        [TestCase("https://play.example.com/api", null)]
        [TestCase("ftp://play.example.com", null)]
        [TestCase("play.example.com", null)]
        [TestCase("", null)]
        public void OnlyTlsLeavesTheHouse(string address, string? expected)
        {
            string? server = null;
            try { server = AppSettings.Read("{\"server\":\"" + address + "\",\"store\":\"\"}").Server; }
            catch (FormatException) { }
            Assert.AreEqual(expected, server);
        }

        [TestCase("https://play.example.com", false, true)]
        [TestCase("https://play.example.com", true, true)]
        [TestCase("http://localhost:5000", false, false)]
        [TestCase("http://192.168.1.20:5000", false, false)]
        [TestCase("http://localhost:5000", true, true)]
        [TestCase("http://play.example.com", true, false)]
        public void ABuildForPlayersNeedsTls(string address, bool development, bool allowed)
        {
            var went = true;
            try { AppSettings.ReadForBuild("{\"server\":\"" + address + "\",\"store\":\"\"}", development); }
            catch (FormatException) { went = false; }
            Assert.AreEqual(allowed, went);
        }

        [TestCase("{\"server\":\"https://a.example\"}")]
        [TestCase("{\"server\":1,\"store\":\"\"}")]
        [TestCase("{\"server\":\"https://a.example\",\"store\":\"http://b.example\"}")]
        [TestCase("nothing")]
        public void BrokenSettingsAreRefused(string json) => Assert.Throws<FormatException>(() => AppSettings.Read(json));

        [Test]
        public void TheClockGoesOnFromTheServersTime()
        {
            var passed = TimeSpan.Zero;
            var clock = new ServerClock(1_798_210_983_000, () => passed);
            passed = TimeSpan.FromSeconds(61);
            Assert.AreEqual(new DateTimeOffset(2026, 12, 25, 15, 4, 4, TimeSpan.Zero), clock.Now);
        }

        // ---- the device secret

        /// <summary>That the phone parts use the Keychain and the Keystore, and never PlayerPrefs: PhoneStorageTests in client/Dotnet/Tests.</summary>
        [Test]
        public void SecretStorage()
        {
            var store = new FakeSecretStore();
            var first = Account(store).Open();
            Assert.AreEqual(SecretState.Found, first.State);
            Assert.AreEqual(32, first.Secret!.Length);
            Assert.AreEqual(first.Secret, store.Secret);
            Assert.AreEqual(first.Secret, Account(store).Open().Secret, "the next start finds the same");
            Assert.AreEqual(new[] { false }, store.Saves);
            Assert.AreNotEqual(first.Secret, Account(new FakeSecretStore()).Open().Secret);
        }

        [Test]
        public void ALockedPhoneMakesNoNewAccount()
        {
            var store = new FakeSecretStore { Trouble = SecretState.Later };
            Assert.AreEqual(SecretState.Later, Account(store).Open().State);
            Assert.AreEqual(SecretState.Later, Account(store).StartAnew().State);
            Assert.IsEmpty(store.Saves);
        }

        [Test]
        public void ALostKeyMakesNoNewAccountUntilThePlayerSaysSo()
        {
            var store = new FakeSecretStore { Trouble = SecretState.Lost };
            Assert.AreEqual(SecretState.Lost, Account(store).Open().State);
            Assert.IsEmpty(store.Saves);
            Assert.AreEqual(SecretState.Found, Account(store).StartAnew().State);
            Assert.AreEqual(new[] { true }, store.Saves);
        }

        [Test]
        public void AClosedStorageIsReplacedOnlyWhenThePlayerGaveUp()
        {
            var store = new FakeSecretStore { Trouble = SecretState.Later };
            Assert.AreEqual(SecretState.Found, Account(store).StartAnew(gaveUp: true).State);
            Assert.AreEqual(new[] { true }, store.Saves);
            var back = new FakeSecretStore { Secret = Secret };
            Assert.AreEqual(Secret, Account(back).StartAnew(gaveUp: true).Secret, "it came back meanwhile");
            Assert.IsEmpty(back.Saves);
        }

        /// <summary>T-119: the phone could not read the key, the player chose "Start a new account", and at that very moment the key can be read again. It opens the old account, and nothing is put aside or written over.</summary>
        [Test]
        public void AKeyThatComesBackAtTheLastMomentIsKept([Values(SecretState.Lost, SecretState.Later)] SecretState trouble)
        {
            var store = new FakeSecretStore { Secret = Secret, Trouble = trouble };
            store.WasRead = () => store.Trouble = null; // right after the first look
            var read = Account(store).StartAnew(gaveUp: trouble == SecretState.Later);
            Assert.AreEqual((SecretState.Found, Secret), (read.State, read.Secret));
            Assert.IsEmpty(store.Saves);
            Assert.IsEmpty(store.Unreadable);
            Assert.AreEqual(Secret, store.Secret);
        }

        [Test]
        public void ANewPhoneWithTheOldFilesAsksFirst()
        {
            var player = Guid.NewGuid();
            Account(new FakeSecretStore()).Remember(player);
            var newPhone = new FakeSecretStore();
            Assert.AreEqual(SecretState.Lost, Account(newPhone).Open().State);
            Assert.AreEqual(player, Account(newPhone).KnownPlayer);
            Assert.IsEmpty(newPhone.Saves);
        }

        [Test]
        public void ANoteNobodyCanReadIsStillANote()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, "account.txt"), "?");
            Assert.AreEqual(SecretState.Lost, Account(new FakeSecretStore()).Open().State);
            Assert.IsNull(Account(new FakeSecretStore()).KnownPlayer);
        }

        [Test]
        public void AnOldSecretThatCameBackIsNotReplaced()
        {
            var store = new FakeSecretStore { Secret = Secret };
            Assert.AreEqual(Secret, Account(store).StartAnew().Secret);
            Assert.IsEmpty(store.Saves);
        }

        [Test]
        public void WithoutAPlaceForTheSecretThereIsNoAccount()
        {
            Assert.AreEqual(SecretState.Later, Account(new FakeSecretStore { SaveProblem = "full" }).Open().State);
            Assert.AreEqual(SecretState.Later, Account(new FakeSecretStore { Forgets = true }).Open().State);
        }

        [Test]
        public void ASecretOfAnotherLengthIsLost()
        {
            var store = new FakeSecretStore { Secret = new byte[31] };
            Assert.AreEqual(SecretState.Lost, Account(store).Open().State);
        }

        [TestCase(0, SecretState.Found)]
        [TestCase(-25300, SecretState.None, Description = "errSecItemNotFound")]
        [TestCase(-25308, SecretState.Later, Description = "errSecInteractionNotAllowed: locked")]
        [TestCase(-34018, SecretState.Later, Description = "errSecMissingEntitlement")]
        [TestCase(1, SecretState.Later)]
        public void WhatTheKeychainSays(int status, SecretState expected) =>
            Assert.AreEqual(expected, NativeAnswers.FromKeychain(status, Secret).State);

        [TestCase("found:AAEC", SecretState.Found)]
        [TestCase("found:not base64", SecretState.Later)]
        [TestCase("none", SecretState.None)]
        [TestCase("lost:no key", SecretState.Lost)]
        [TestCase("later:KeyStoreException", SecretState.Later)]
        [TestCase("", SecretState.Later)]
        [TestCase(null, SecretState.Later)]
        public void WhatTheKeystoreSays(string? answer, SecretState expected) =>
            Assert.AreEqual(expected, NativeAnswers.FromKeystore(answer).State);

        /// <summary>One byte less, one more, one that is another: then these are no keys, and the player is asked. Never half of them.</summary>
        [Test]
        public void ABrokenRingIsLost()
        {
            var store = new FakeSecretStore { Secret = Secret };
            var account = Account(store);
            var next = account.NextForSwitch(Guid.NewGuid(), Guid.NewGuid(), PlayerAgeBand.OldTeen, 7, "Luna")!;
            Assert.IsTrue(account.Arrive(Guid.NewGuid(), 5));
            var whole = store.Secret!;
            Assert.AreEqual(next.Secret, Account(store).Open().Secret);
            for (var length = 0; length < whole.Length; length++)
                if (length != 32) Assert.AreEqual(SecretState.Lost, Account(new FakeSecretStore { Secret = whole.Take(length).ToArray() }).Open().State, "length " + length);
            Assert.AreEqual(SecretState.Lost, Account(new FakeSecretStore { Secret = whole.Append((byte)0).ToArray() }).Open().State);
            Assert.AreEqual(SecretState.Lost, Account(new FakeSecretStore { Secret = whole.Select((b, i) => i == 0 ? (byte)(b + 1) : b).ToArray() }).Open().State);
        }

        /// <summary>The phone wrote the switch, but could not read it back at that moment. Whatever is written after that does not go over it with an older picture.</summary>
        [Test]
        public void AWriteThatLooksFailedLosesNoKey()
        {
            var store = new ShyStore { Secret = Secret };
            var account = Account(store);
            var next = account.NextForSwitch(Guid.NewGuid(), Guid.NewGuid(), null, 7, "Luna")!;
            store.Shy = 1;
            Assert.IsFalse(account.Arrive(Guid.NewGuid(), 5));
            account.DropNext();
            account.Remember(Guid.NewGuid());
            var after = Account(store);
            Assert.AreEqual(next.Secret, after.Open().Secret);
            Assert.AreEqual(7, after.Aside.Single().Tag);
        }

        /// <summary>What cannot be read may hold the keys of other accounts: it stays under its own name, and without that no new account begins (review of T-119).</summary>
        [Test]
        public void WhatCannotBeReadIsKept([Values(SecretState.Lost, SecretState.Later)] SecretState trouble, [Values(false, true)] bool toSignIn)
        {
            if (trouble == SecretState.Later && toSignIn) return; // it may come back, so no sign-in takes its place: FirstStartTests
            var store = new FakeSecretStore { Secret = Secret, Trouble = trouble, SetAsideProblem = "in the way" };
            bool Begins() => toSignIn ? Account(store).NextForSignIn() != null : Account(store).StartAnew(gaveUp: true).State == SecretState.Found;
            Assert.IsFalse(Begins());
            Assert.AreEqual((0, Secret), (store.Saves.Count, store.Secret));
            store.SetAsideProblem = null;
            Assert.IsTrue(Begins());
            Assert.AreEqual(Secret, store.Unreadable.Single());
        }

        /// <summary>The phone was open once in this run, and then says "later" again and again: the keys set aside are still known, and go into the new piece.</summary>
        [Test]
        public void ANewAccountTakesTheKeysAsideAlong()
        {
            var store = new FakeSecretStore { Secret = Secret };
            var account = Account(store);
            account.NextForSwitch(Guid.NewGuid(), Guid.NewGuid(), null, 7, "Luna");
            Assert.IsTrue(account.Arrive(Guid.NewGuid(), 5));
            store.Trouble = SecretState.Later;
            Assert.AreEqual(SecretState.Found, account.StartAnew(gaveUp: true).State);
            var after = Account(store);
            after.Open();
            Assert.AreEqual(7, after.Aside.Single().Tag);
        }

        /// <summary>The account is deleted right after a switch, before the first login with it was through. The one that was set aside stays.</summary>
        [Test]
        public void ForgettingLeavesTheKeysAside()
        {
            var store = new FakeSecretStore { Secret = Secret };
            var account = Account(store);
            var next = account.NextForSwitch(Guid.NewGuid(), Guid.NewGuid(), null, 7, "Luna")!;
            Assert.IsTrue(account.Arrive(Guid.NewGuid(), 5));
            Assert.IsNotNull(account.KnownPlayer);
            Assert.IsTrue(account.Forget());
            var after = Account(store);
            Assert.AreEqual(next.Secret, after.Open().Secret);
            Assert.AreEqual((7, true), (after.Aside.Single().Tag, after.KnownPlayer == null));
        }

        private sealed class ShyStore : ISecretStore
        {
            public byte[]? Secret { get; set; }

            /// <summary>So many reads after the next write say "later".</summary>
            public int Shy { get; set; }

            private bool _wrote;

            public SecretRead Read() => _wrote && Shy-- > 0 ? new SecretRead(SecretState.Later) : SecretRead.Found(Secret!);

            public string? Save(byte[] secret, bool replace)
            {
                (Secret, _wrote) = (secret, Shy > 0);
                return null;
            }

            public string? SetAsideUnreadable() => throw new AssertionException("it can be read");
        }

        /// <summary>
        /// Two requests of the first player wait. While the first is on its way another player is signed in: the second one does not go out for that one (T-082).
        /// </summary>
        [Test]
        public async Task WhatWaitsStopsWhenAnotherPlayerCame([Values(false, true)] bool byASwitch)
        {
            var phone = await LoggedIn();
            for (var i = 0; i < 2; i++) await LoseTheAnswer(phone, new OpenDailyRequest { RequestId = Guid.NewGuid() });
            _server.Offline = false;
            var gate = new System.Collections.Generic.Queue<TaskCompletionSource<bool>>();
            _server.Slow = () =>
            {
                gate.Enqueue(new TaskCompletionSource<bool>());
                return gate.Last().Task;
            };
            var before = _server.Calls.Count(c => c == "Open");
            var resend = phone.ResendWaitingAsync();
            Assert.AreEqual(1, gate.Count);
            _server.Slow = null;
            if (byASwitch) phone.Leave();
            var other = Secret.Select(b => (byte)(b + 1)).ToArray();
            await phone.LoginAsync(other);
            gate.Dequeue().SetResult(true);
            var fault = await Fault(() => resend);
            Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(fault), "the caller belongs to the first player too");
            Assert.AreEqual(before + 1, _server.Calls.Count(c => c == "Open"), "the second one never went out");
        }

        /// <summary>A login for the player who left is on its way. It signs in nobody, and nobody says that an account is gone.</summary>
        [Test]
        public async Task ALoginOfThePlayerWhoLeftCountsForNobody()
        {
            var phone = await LoggedIn();
            var replaced = 0;
            phone.Replaced += () => replaced++;
            _server.EndSession();
            var gate = new TaskCompletionSource<bool>();
            var hold = false;
            _server.Slow = () => hold && _server.Calls.Last() == "Login" ? gate.Task : Task.CompletedTask;
            hold = true;
            var late = phone.Service<IPlayerService>().GetState().ResponseAsync;
            phone.Leave();
            hold = false;
            gate.SetResult(true);
            Assert.AreEqual(GameConnection.SignedOutCode, ServerFaults.CodeOf(await Fault(() => late)));
            Assert.AreEqual((0, Guid.Empty), (replaced, phone.Player));
        }

        private DeviceAccount Account(ISecretStore store) => new DeviceAccount(store, Path.Combine(_folder, "account.txt"), _ => { });

        private GameConnection Phone(string version = "1.0") =>
            _server.Connect(new WaitingRequests(Path.Combine(_folder, "waiting"), version, () => _now, _ => { }), () => _now);

        /// <summary>The app logs in again in the background, so two calls may arrive at the very same moment. Tests count them.</summary>
        [Test]
        public async Task TheFakeServerLosesNoCall()
        {
            var phone = await LoggedIn();
            var before = _server.Calls.Length;
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
            {
                for (var i = 0; i < 250; i++) await phone.Service<IPlayerService>().GetState();
            })));
            Assert.AreEqual(2000, _server.Calls.Length - before);
        }

        private async Task<GameConnection> LoggedIn(string version = "1.0", byte[]? secret = null)
        {
            var phone = Phone(version);
            await phone.LoginAsync(secret ?? Secret);
            return phone;
        }

        /// <summary>The server does it, and then the network is gone for good.</summary>
        private async Task LoseTheAnswer(GameConnection phone, OpenDailyRequest request)
        {
            _server.Offline = false;
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            var fault = await Fault(async () => await phone.Service<IDailyService>().Open(request));
            Assert.AreEqual(ServerFault.NoAnswer, ServerFaults.Of(fault));
            _server.Offline = true;
        }

        private string[] Files() => Directory.Exists(Path.Combine(_folder, "waiting")) ? Directory.GetFiles(Path.Combine(_folder, "waiting")) : Array.Empty<string>();

        /// <summary>Not Assert.ThrowsAsync: that stops Unity's main thread, and the call waits for it.</summary>
        private static async Task<RpcException> Fault(Func<Task> call)
        {
            try { await call(); }
            catch (RpcException e) { return e; }
            throw new AssertionException("it went well");
        }
    }
}
