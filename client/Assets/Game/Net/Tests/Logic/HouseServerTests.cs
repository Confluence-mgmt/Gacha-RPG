using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Game.Net.Tests
{
    /// <summary>The way of a test build to the server that a tester runs at home. The other side: tools/playtest. What the store build does: TestBuildTests.</summary>
    public sealed class HouseServerTests
    {
        private string _folder = "";

        private string Note => Path.Combine(_folder, "house-server.txt");

        [SetUp]
        public void NewPhone() => _folder = Path.Combine(Path.GetTempPath(), "house-server-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void Clean()
        {
            HearsTheCommit.Forget();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [TestCase("192.168.1.20", "http://192.168.1.20:28211")]
        [TestCase(" 192.168.1.20 ", "http://192.168.1.20:28211")]
        [TestCase("10.0.2.2:28212", "http://10.0.2.2:28212")]
        [TestCase("http://172.16.0.9:28211/", "http://172.16.0.9:28211")]
        [TestCase("127.0.0.1", "http://127.0.0.1:28211")]
        [TestCase("8.8.8.8", null)]
        [TestCase("172.32.0.1", null)]
        [TestCase("192.168.1", null)]
        [TestCase("192.168.1.256", null)]
        [TestCase("192.168.1.20:", null)]
        [TestCase("192.168.1.20:0", null)]
        [TestCase("192.168.1.20:70000", null)]
        [TestCase("192.168.1.20:1:2", null)]
        [TestCase("192.168.1.20/admin", null)]
        [TestCase("me@192.168.1.20", null)]
        [TestCase("play.example.com", null)]
        [TestCase("https://192.168.1.20", null)]
        [TestCase("", null)]
        public void OnlyAComputerInTheHouse(string typed, string? address)
        {
            Assert.AreEqual(address, HouseServer.Read(typed));
            if (address == null) return;
            Assert.AreEqual(address, HouseServer.Read(HouseServer.Shown(address)), "what is shown can be typed");
            Assert.AreEqual(address, AppSettings.Read("{\"server\":\"" + address + "\",\"store\":\"\"}").Server);
        }

        [Test]
        public void ItIsKept()
        {
            Assert.IsNull(HouseServer.Kept(Note, Assert.Fail));
            HouseServer.Keep(Note, "http://192.168.1.20:28212", Assert.Fail);
            Assert.AreEqual("http://192.168.1.20:28212", HouseServer.Kept(Note, Assert.Fail));
            Assert.AreEqual("192.168.1.20:28212", HouseServer.Shown("http://192.168.1.20:28212"));
            Assert.AreEqual("10.0.2.2", HouseServer.Shown(HouseServer.Usual));

            // Whatever is in the file, the app talks to nobody outside the house.
            File.WriteAllText(Note, "http://play.example.com");
            Assert.IsNull(HouseServer.Kept(Note, Assert.Fail));
            var reported = 0;
            HouseServer.Keep(Path.Combine(Note, "x"), HouseServer.Usual, _ => reported++);
            Assert.AreEqual(1, reported, "a phone that cannot keep it says so and goes on");
        }

        /// <summary>What a tester typed counts at once and at the next start of the app, and nothing of the old server stays.</summary>
        [Test]
        public async Task AChoiceIsKeptAndTheOldServerIsDropped()
        {
            using var app = new HttpClient(new HearsTheCommit(new PaperServer { Commit = "0123456789abcdef0123456789abcdef01234567" }));
            await app.GetAsync("http://10.0.2.2/");
            var dropped = new System.Collections.Generic.List<string>();
            ServerChoice choice = null!;
            choice = new ServerChoice(Note, HouseServer.Usual, () => dropped.Add(choice.Address), Assert.Fail);
            Assert.AreEqual(HouseServer.Usual, choice.Address);
            choice.Choose("http://192.168.1.20:28212");
            Assert.AreEqual("http://192.168.1.20:28212", choice.Address);
            CollectionAssert.AreEqual(new[] { "http://192.168.1.20:28212" }, dropped, "once, and the new one counts by then");
            Assert.IsNull(HearsTheCommit.Heard, "that was the old server");
            Assert.AreEqual("http://192.168.1.20:28212", new ServerChoice(Note, HouseServer.Usual, Assert.Fail, Assert.Fail).Address, "the app is started again");
        }

        [Test]
        public async Task TheServerSaysItsCommit()
        {
            var server = new PaperServer();
            using var app = new HttpClient(new HearsTheCommit(server));
            await app.GetAsync("http://10.0.2.2/");
            Assert.IsNull(HearsTheCommit.Heard, "a real server says nothing");
            server.Commit = "0123456789abcdef0123456789abcdef01234567";
            await app.GetAsync("http://10.0.2.2/");
            Assert.AreEqual(server.Commit, HearsTheCommit.Heard);
            server.Commit = null;
            await app.GetAsync("http://10.0.2.2/");
            Assert.IsNotNull(HearsTheCommit.Heard);
        }

        private sealed class PaperServer : HttpMessageHandler
        {
            public string? Commit { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var answer = new HttpResponseMessage(HttpStatusCode.OK);
                if (Commit != null) answer.Headers.Add(HearsTheCommit.Header, Commit);
                return Task.FromResult(answer);
            }
        }
    }
}
