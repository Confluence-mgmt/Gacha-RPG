using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Net;
using Game.Net.Tests;
using Game.Strings;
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
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            _missing.Clear();
            _steps.Clear();
            _texts = StringTable.Load(Words("names.en.json"), Words("text.en.json"), _missing.Add);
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
            Assert.AreEqual(new[] { "Login", "Open", "GetState" }, _server.Calls, "Open comes after each login");
            Assert.AreEqual("Rank 12", HomeWords.Rank(_texts, flow.State!.PlayerRank));
            StringAssert.StartsWith("Server time: 2026-12-25 15:03:0", HomeWords.Time(_texts, flow.Clock!.Now));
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
            _server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            for (var i = 0; i < 3; i++) _server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            var flow = App();
            await flow.RunAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step);

            await flow.RunAsync();

            Assert.AreEqual(StartStep.Ready, flow.Step);
            Assert.AreEqual(new[] { "Login", "Open", "Login", "Open", "Open", "GetState" }, _server.Calls);
            Assert.AreEqual(_server.Arrived[1].Bytes, _server.Arrived[3].Bytes);
            Assert.AreNotEqual(_server.Arrived[1].Bytes, _server.Arrived[4].Bytes, "a new login needs an Open of its own");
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
            Assert.IsNull(page.Retry);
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
            StringAssert.StartsWith("Server time: 2026-12-25 16:03:0", HomeWords.Time(_texts, flow.Clock!.Now));

            _server.Offline = true;
            await flow.RefreshAsync();
            Assert.AreEqual(StartStep.Offline, flow.Step);
        }

        [Test]
        public async Task ASecondPressDoesNothing()
        {
            var flow = App();
            await Task.WhenAll(flow.RunAsync(), flow.RunAsync());
            Assert.AreEqual(new[] { "Login", "Open", "GetState" }, _server.Calls);
        }

        /// <summary>Every id that these screens ask for is in /strings, and every placeholder gets its value.</summary>
        [Test]
        public void EveryTextExists()
        {
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()!).ToArray();
            Assert.IsNotEmpty(ids);
            Assert.That(ids, Is.SubsetOf(_texts.TextIds.ToArray()));

            foreach (StartStep step in Enum.GetValues(typeof(StartStep)))
                foreach (var store in new[] { true, false }) StartPage.For(step, _texts, Guid.NewGuid(), store);
            _texts.Text(TextIds.Title);
            HomeWords.Rank(_texts, 1);
            HomeWords.Time(_texts, DateTimeOffset.UnixEpoch);
            Assert.IsEmpty(_missing);
        }

        /// <summary>No step leaves the player in front of a screen without words or without a way on.</summary>
        [Test]
        public void EveryStepHasWordsAndAWayOn()
        {
            foreach (StartStep step in Enum.GetValues(typeof(StartStep)))
            {
                var page = StartPage.For(step, _texts, null, false);
                Assert.AreEqual(step <= StartStep.Ready, page.Status != null, step.ToString());
                if (page.Status != null) continue;
                Assert.IsNotEmpty(page.Title, step.ToString());
                Assert.IsNotEmpty(page.Body, step.ToString());
                Assert.IsNotNull(page.Retry ?? page.Update, step.ToString());
                Assert.AreEqual(step == StartStep.SecretLost, page.StartNew != null, step.ToString());
            }
        }

        private StartPage Page(StartFlow flow, bool hasStorePage = false) => StartPage.For(flow.Step, _texts, flow.OldPlayer, hasStorePage);

        /// <summary>The app is started: same phone, same server.</summary>
        private StartFlow App()
        {
            var waiting = new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => _server.TimeMs, _ => { });
            var flow = new StartFlow(new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }), _server.Connect(waiting), _ => { });
            flow.Changed += () => _steps.Add(flow.Step);
            return flow;
        }

        private static string Words(string file)
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "strings", file))) folder = folder.Parent;
            return File.ReadAllText(Path.Combine(folder!.FullName, "strings", file));
        }
    }
}
