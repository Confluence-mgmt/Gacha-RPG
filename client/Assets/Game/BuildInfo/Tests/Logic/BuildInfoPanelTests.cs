using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Game.Boot;
using Game.Net;
using Game.Net.Tests;
using Grpc.Core;
using NUnit.Framework;

namespace Game.BuildInfo.Tests
{
    /// <summary>What the line says, with the real start of the app and the real net code. In dotnet and in Unity. In the Home scene: BuildInfoSceneTests.</summary>
    public sealed class BuildInfoPanelTests
    {
        private const string Commit = "1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d";

        private readonly List<string?> _shown = new List<string?>();
        private readonly List<Exception> _reported = new List<Exception>();
        private ServerWithConfig _server = null!;
        private FakeSecretStore _store = null!;
        private StartFlow _flow = null!;
        private GameConnection _connection = null!;
        private string _folder = "";

        [SetUp]
        public void NewPhone()
        {
            LoginWindows.Use(null); // no window for a sign-in on this phone, so a new one makes a guest at once. The editor has its stand-ins: FirstStartTests
            _shown.Clear();
            _reported.Clear();
            _server = new ServerWithConfig { Version = 12 };
            _store = new FakeSecretStore();
            _folder = Path.Combine(Path.GetTempPath(), "game-build-info-" + Guid.NewGuid().ToString("N"));
            _connection = _server.Connect(new WaitingRequests(Path.Combine(_folder, "waiting"), "1.0", () => _server.Rest.TimeMs, _ => { }));
            _flow = new StartFlow(new DeviceAccount(_store, Path.Combine(_folder, "account.txt"), _ => { }), _connection, _reported.Add);
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public async Task ShowsVersions()
        {
            _server.Gate = new TaskCompletionSource<bool>();
            await _flow.RunAsync();
            using var line = Line();
            Assert.AreEqual("v0.1.0 · 1a2b3c4d · #?", line.Text, "the build at once, without waiting for the server");
            _server.Gate.SetResult(true);
            await Until(() => line.Text!.EndsWith("#12", StringComparison.Ordinal));
            Assert.AreEqual("v0.1.0 · 1a2b3c4d · #12", line.Text);
            Assert.AreEqual(line.Text, _shown[_shown.Count - 1], "the screen was told");
            Assert.AreEqual(1, _server.Asked);
            Assert.IsEmpty(_reported);
        }

        /// <summary>A developer presses Play in the Home scene: nobody has signed in yet.</summary>
        [Test]
        public async Task WaitsForTheSignIn()
        {
            using var line = Line();
            Assert.IsNull(line.Text);
            Assert.AreEqual(0, _server.Asked);
            await _flow.RunAsync();
            await Until(() => line.Text == "v0.1.0 · 1a2b3c4d · #12");
        }

        /// <summary>A server that has just got a new config: seen when the player comes back to the app.</summary>
        [Test]
        public async Task ComingBackAsksAgain()
        {
            await _flow.RunAsync();
            using var line = Line();
            await Until(() => line.Text!.EndsWith("#12", StringComparison.Ordinal));
            _server.Version = 13;
            await _flow.RefreshAsync();
            await Until(() => line.Text!.EndsWith("#13", StringComparison.Ordinal));
            Assert.AreEqual(2, _server.Asked);
            Assert.IsFalse(_shown.Exists(t => t!.EndsWith("#?", StringComparison.Ordinal)), "it does not flicker");
        }

        [Test]
        public async Task HiddenBehindTheOfflineScreen()
        {
            await _flow.RunAsync();
            using var line = Line();
            _server.Rest.Offline = true;
            await _flow.RefreshAsync();
            Assert.AreEqual(StartStep.Offline, _flow.Step);
            Assert.IsNull(line.Text);
            Assert.IsNull(_shown[_shown.Count - 1]);
        }

        /// <summary>It is a help, nothing more: without an answer the game goes on and nobody hears of it.</summary>
        [TestCase(StatusCode.Unavailable, "", 4)]
        [TestCase(StatusCode.Unimplemented, "Method is unimplemented.", 1)]
        public async Task NoAnswerIsNoTrouble(StatusCode code, string words, int asked)
        {
            _server.Refusal = new RpcException(new Status(code, words));
            await _flow.RunAsync();
            using var line = Line();
            await line.Asking;
            Assert.AreEqual(asked, _server.Asked);
            Assert.AreEqual("v0.1.0 · 1a2b3c4d · #?", line.Text);
            Assert.AreEqual(StartStep.Ready, _flow.Step);
            Assert.IsEmpty(_reported);

            _server.Refusal = null;
            await _flow.RefreshAsync();
            await line.Asking;
            Assert.AreEqual("v0.1.0 · 1a2b3c4d · #12", line.Text);
        }

        /// <summary>0 is an answer too: the server runs, and no config was published.</summary>
        [Test]
        public async Task AServerWithoutConfigSaysZero()
        {
            _server.Version = 0;
            await _flow.RunAsync();
            using var line = Line();
            await line.Asking;
            Assert.AreEqual("v0.1.0 · 1a2b3c4d · #0", line.Text);
        }

        [Test]
        public async Task AsksOnceAtATime()
        {
            _server.Gate = new TaskCompletionSource<bool>();
            await _flow.RunAsync();
            using var line = Line();
            await _flow.RefreshAsync();
            await _flow.RefreshAsync();
            Assert.AreEqual(1, _server.Asked);
            _server.Gate.SetResult(true);
            await line.Asking;
            Assert.AreEqual("v0.1.0 · 1a2b3c4d · #12", line.Text);
        }

        /// <summary>The player leaves Home while the question is on its way: its label is gone.</summary>
        [Test]
        public async Task SilentAfterHomeIsGone()
        {
            _server.Gate = new TaskCompletionSource<bool>();
            await _flow.RunAsync();
            var line = Line();
            line.Dispose();
            _server.Gate.SetResult(true);
            await line.Asking;
            await _flow.RefreshAsync();
            Assert.IsEmpty(_shown);
            Assert.AreEqual(1, _server.Asked);
            Assert.IsEmpty(_reported);
        }

        [TestCase("1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d\n", "1a2b3c4d")]
        [TestCase(null, "?")]
        [TestCase("", "?")]
        [TestCase("fatal: not a git repository", "?")]
        [TestCase("1a2b", "?")]
        public void ACommitIsShortOrUnknown(string? text, string shown) => Assert.AreEqual(shown, GitCommit.Short(text));

        /// <summary>What the editor shows, and what a build takes along.</summary>
        [Test]
        public void GitSaysTheCommit()
        {
            Assert.That(GitCommit.Read(Directory.GetCurrentDirectory(), Assert.Fail), Does.Match("^[0-9a-f]{40}$"));

            var problems = new List<string>();
            Directory.CreateDirectory(_folder);
            Assert.AreEqual("", GitCommit.Read(_folder, problems.Add), "no repository there");
            Assert.AreEqual("", GitCommit.Read(Path.Combine(_folder, "nowhere"), problems.Add));
            Assert.AreEqual(2, problems.Count);
        }

        private BuildInfoLine Line()
        {
            var line = new BuildInfoLine("0.1.0", Commit, _flow, _connection, _reported.Add);
            line.Changed += () => _shown.Add(line.Text);
            return line;
        }

        private static async Task Until(Func<bool> done)
        {
            for (var i = 0; i < 1000 && !done(); i++) await Task.Delay(10);
            Assert.IsTrue(done(), "after 10 seconds");
        }
    }
}
