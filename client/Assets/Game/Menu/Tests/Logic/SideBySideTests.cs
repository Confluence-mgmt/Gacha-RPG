using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Net.Tests;
using Game.UiKit;
using Grpc.Core;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    /// <summary>Two features at the same time, and neither changes a file of the other or of the frame.</summary>
    public sealed class SideBySideTests
    {
        private string _repo = "";

        [SetUp]
        public void MakeRepo() => _repo = Path.Combine(Path.GetTempPath(), "words-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void ThrowAway()
        {
            SignIn.Leave();
            if (Directory.Exists(_repo)) Directory.Delete(_repo, true);
        }

        [Test]
        public async Task EachFeatureHasItsOwnFileOfWords()
        {
            Put("strings/names.en.json", @"{ ""gem"": ""Shiny"" }");
            Put("strings/text.en.json", @"{ ""all"": ""Everybody"" }");
            Put("strings/names/quests.en.json", @"{ ""stage.x"": ""Under the Hill"" }");
            Put("strings/text/quests.en.json", @"{ ""quests.won"": ""{name:stage.x} brings {name:gem}"" }");
            Put("strings/text/arena.en.json", @"{ ""arena.won"": ""Won"" }");
            Put("strings/text/notes.md", "not for the game");
            var files = WordFiles.In(_repo);
            CollectionAssert.AreEqual(new[] { "strings/names.en.json", "strings/names/quests.en.json", "strings/text.en.json", "strings/text/arena.en.json", "strings/text/quests.en.json" }, files);
            var problems = new List<string>();
            var words = await WordFiles.LoadAsync(files, Read, problems.Add);
            Assert.AreEqual("Under the Hill brings Shiny", words.Text("quests.won"));
            Assert.AreEqual("Won", words.Text("arena.won"));
            Assert.AreEqual("Everybody", words.Text("all"));
            Assert.IsEmpty(problems);

            Put("strings/text/raid.en.json", @"{ ""arena.won"": ""Won too"" }");
            var twice = Assert.ThrowsAsync<FormatException>(() => WordFiles.LoadAsync(WordFiles.In(_repo), Read));
            StringAssert.Contains("strings/text/arena.en.json", twice!.Message);
            StringAssert.Contains("strings/text/raid.en.json", twice.Message);
        }

        [Test]
        public async Task EachFeatureAddsItsCallsToTheOneServer()
        {
            using var menu = new PaperMenu();
            var changed = 0;
            menu.Server
                .Read("IFriendService/GetFriends", () => new GetFriendsReply())
                .Change<ClaimLoginRequest, DailyReply>("IDailyService/ClaimLogin", _ =>
                {
                    changed++;
                    return new DailyReply { Received = menu.Player.Got() };
                });
            menu.Start();
            await menu.Desk.Server.Service<IFriendService>().GetFriends();
            var request = new ClaimLoginRequest { RequestId = Guid.NewGuid() };
            menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            await menu.Desk.Server.Service<IDailyService>().ClaimLogin(request);
            await menu.Desk.Server.Service<IDailyService>().ClaimLogin(request);
            Assert.AreEqual(1, changed, "the same request three times is one change");

            // What the real server does not have, or has otherwise, is found out at once.
            Assert.Throws<ArgumentException>(() => menu.Server.Read("IFriendService/GetFriends", () => new GetFriendsReply()), "twice");
            Assert.Throws<ArgumentException>(() => menu.Server.Read("IFriendService/GetFoes", () => new GetFriendsReply()));
            Assert.Throws<ArgumentException>(() => menu.Server.Read("IRanksService/GetRank", () => new GetFriendsReply()));
            Assert.Throws<ArgumentException>(() => menu.Server.Read("IArenaService/GetArena", (GetMailRequest _) => new GetFriendsReply()));
        }

        [Test]
        public async Task ARefusalOfTheStandInIsTheRealOne()
        {
            using var menu = new PaperMenu();
            menu.Server.Change<ClaimLoginRequest, DailyReply>("IDailyService/ClaimLogin", _ =>
                throw FakeServer.Refused(SwitchesErrorCodes.Off, SwitchedOff.Trailer, new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Daily", Text = "The well is dry." }));
            menu.Start();
            var no = Assert.ThrowsAsync<RpcException>(async () => await menu.Desk.Server.Service<IDailyService>().ClaimLogin(new ClaimLoginRequest { RequestId = Guid.NewGuid() }))!;
            Assert.AreEqual(SwitchesErrorCodes.Off, no.Status.Detail);
            Assert.AreEqual("The well is dry.", SwitchedOff.Of(no)!.Text);
        }

        /// <summary>A place of its own, with a page, texts and calls of its own, and not one line in the frame.</summary>
        [Test]
        public void TwoFeaturesBringTheirPlaces()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new Room("Units here")), new MenuPlace("Shop", () => new Room("Shop here")));
            menu.Start();
            Assert.IsTrue(menu.Has("Tabs/Units") && menu.Has("Tabs/Shop"));
            Assert.IsFalse(menu.Has("Tabs/Summon"), "nobody brought it: no button, and its place stays free");
            Assert.AreEqual(542, menu.Part("Tabs/Shop").Rect.X);
            menu.Tap("Tabs/Shop");
            menu.Pass(1000);
            Assert.AreEqual("Shop here", menu.Part("Title").Text);

            MenuPlaces.Add(new MenuPlace("Units", () => new Room("again"))); // the editor starts the game twice
            Assert.Throws<ArgumentException>(() => Another.Feature(), "two features with one place");
            MenuPlaces.StandIn(new MenuPlace("Quests", () => new Room("until it is there")));
            Assert.IsNotNull(MenuPlaces.Find("Quests"));
            MenuPlaces.Add(new MenuPlace("Quests", () => new Room("the real one")));
            Assert.AreEqual("the real one", MenuPlaces.Find("Quests")!.Page!().Title);
        }

        [Test]
        public void SignedInIsAskedInOnePlace()
        {
            var told = 0;
            void Count() => told++;
            SignIn.Leave();
            SignIn.Changed += Count;
            try
            {
                Assert.IsFalse(SignIn.IsIn);
                Assert.Throws<InvalidOperationException>(() => _ = SignIn.Now);
                var player = Guid.NewGuid();
                var now = new DateTimeOffset(2026, 12, 25, 15, 0, 0, TimeSpan.Zero);
                SignIn.Enter(player, () => now);
                Assert.IsTrue(SignIn.IsIn);
                Assert.AreEqual(player, SignIn.Player);
                now = now.AddHours(1);
                Assert.AreEqual(16, SignIn.Now.Hour, "it asks the clock each time");
                SignIn.Leave();
                SignIn.Leave();
                Assert.AreEqual(2, told);
            }
            finally { SignIn.Changed -= Count; }
        }

        /// <summary>Boot is the start of the app and nothing else. A screen that asked there would need it, and with it all that Boot needs.</summary>
        [Test]
        public void NoScreenNeedsBoot()
        {
            var game = Path.Combine(PaperMenu.Repo, "client/Assets/Game");
            if (!Directory.Exists(game)) Assert.Fail("no " + game);
            foreach (var feature in new[] { "App", "Menu", "Home" })
                foreach (var file in Directory.GetFiles(Path.Combine(game, feature), "*.asmdef", SearchOption.AllDirectories))
                    StringAssert.DoesNotContain("\"Game.Boot\"", File.ReadAllText(file), file);
        }

        /// <summary>Every text that the frame says is there, and nothing in its file is forgotten.</summary>
        [Test]
        public void TheFrameHasItsWords()
        {
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!).ToArray();
            CollectionAssert.IsSubsetOf(ids.Where(i => !i.EndsWith(".", StringComparison.Ordinal)), PaperMenu.Words.TextIds);
            foreach (var tab in MenuFrame.Tabs) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Tab + tab.ToLowerInvariant()), tab);
            foreach (var place in MenuFrame.QuestPlaces) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Place + place.ToLowerInvariant()), place);
            foreach (var place in MenuFrame.Leads.Keys)
                foreach (var line in new[] { "", ".about" }) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Lead + place.ToLowerInvariant() + line), place + line);
        }

        private Task<string> Read(string file) => Task.FromResult(File.ReadAllText(Path.Combine(_repo, file)));

        private void Put(string file, string content)
        {
            var path = Path.Combine(_repo, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        private sealed class Room : MenuPage
        {
            public Room(string title) => Title = title;
            public override string? Title { get; }
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        // Another class on the outside, as another feature has.
    }

    internal static class Another
    {
        public static void Feature() => MenuPlaces.Add(new MenuPlace("Units", () => throw new InvalidOperationException()));
    }
}
