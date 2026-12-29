using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.News.Tests
{
    /// <summary>Done when 4: a page with pictures out of our own look, read marks, and nothing in it that can carry foreign code or links.</summary>
    public sealed class NewsPageTests
    {
        [Test]
        public void WhatIsReadLosesItsMark()
        {
            var folder = NewsStand.NewFolder();
            try
            {
                using (var stand = new NewsStand(folder: folder).Start())
                {
                    Assert.AreEqual("4", stand.Menu.Part("News").Mark);
                    stand.Tap("News");
                    CollectionAssert.AreEqual(new[] { "New", "New", "New", "New" }, new[] { "rope", "arena", "raid", "rooms" }.Select(id => stand.Menu.Part("News/" + id).Flag));
                    Assert.AreEqual(("Siege Ropes", "Ends in 14 d"), (stand.Menu.Part("News/rope").Text, stand.Menu.Part("News/rope").Text2));
                    stand.Tap("News/rope");
                    Assert.AreEqual("Event", stand.Menu.Part("Story").Tag);
                    Assert.AreEqual("Win any stage that costs energy and get Rope Strands.\nTrade them at The Ropemakers.", stand.Menu.Part("Words").Text);
                    stand.Tap("Back");
                    Assert.IsNull(stand.Menu.Part("News/rope").Flag);
                    Assert.AreEqual("New", stand.Menu.Part("News/arena").Flag);
                    stand.Tap("Back");
                    Assert.AreEqual("3", stand.Menu.Part("News").Mark);
                }
                using var next = new NewsStand(folder: folder).Start();
                Assert.AreEqual("3", next.Menu.Part("News").Mark, "it is remembered");
                next.Tap("News");
                Assert.IsTrue(next.Tap("ReadAll"));
                Assert.IsFalse(next.Menu.Has("ReadAll"), "nothing is left to mark");
                next.Tap("Back");
                Assert.IsNull(next.Menu.Part("News").Mark);
            }
            finally { Directory.Delete(folder, true); }
        }

        /// <summary>To the place, or the reason why not. News without a place, and with one that this app does not have, have no button.</summary>
        [Test]
        public void OneButtonLeadsThere()
        {
            using var stand = new NewsStand();
            stand.Server.News[2].Place = "https://example.com";
            stand.Open();
            stand.Start();
            stand.Tap("News");
            stand.Tap("News/rope");
            stand.Tap("Main");
            CollectionAssert.AreEqual(new[] { "Exploring" }, stand.Went);
            stand.Tap("Back");
            stand.Tap("News/arena");
            Assert.AreEqual("off", stand.Menu.Part("Main").Tint);
            stand.Tap("Main");
            Assert.AreEqual("It opens at rank 10.", ((MessagePopUp)stand.Menu.Desk.PopUp!).Says);
            stand.Tap("Close");
            stand.Tap("Back");
            foreach (var id in new[] { "raid", "rooms" })
            {
                stand.Tap("News/" + id);
                Assert.IsFalse(stand.Menu.Has("Main"), id);
                stand.Tap("Back");
            }
            Assert.AreEqual(1, stand.Went.Count);
        }

        /// <summary>The player reads it when it ends: from that moment on it says so, and leads nowhere any more.</summary>
        [Test]
        public void WhatEndsWhileOneReadsItIsOver()
        {
            using var stand = new NewsStand();
            var ends = stand.Menu.Server.TimeMs + 8000;
            stand.Server.News[0].EndsAtMs = ends;
            stand.Start();
            stand.Tap("News");
            stand.Tap("News/rope");
            Until(ends - 100);
            Assert.AreEqual("Ends in 1 min", stand.Menu.Part("Story").Text2);
            Assert.IsTrue(stand.Menu.Has("Main"));
            Until(ends + 200);
            Assert.AreEqual("Over", stand.Menu.Part("Story").Text2);
            Assert.IsFalse(stand.Menu.Has("Main"));
            CollectionAssert.IsEmpty(stand.Went);

            void Until(long at) => stand.Pass(at - stand.Menu.Desk.Now.ToUnixTimeMilliseconds());
        }

        /// <summary>By the clock, without a new answer, also when nothing else ends then: the list, and the number on Home.</summary>
        [Test]
        public void NewsThatAreOverLeaveTheList()
        {
            using var stand = new NewsStand();
            stand.Server.Events.Clear();
            stand.Server.Summon.Banners.Clear();
            stand.Server.News[1].EndsAtMs = stand.Menu.Server.TimeMs + 5000;
            stand.Server.News[2].EndsAtMs = stand.Menu.Server.TimeMs + 9000;
            stand.Start();
            stand.Menu.Server.Offline = true;
            Assert.AreEqual("4", stand.Menu.Part("News").Mark);
            stand.Pass(3500);
            Assert.AreEqual("3", stand.Menu.Part("News").Mark);
            stand.Menu.Server.Offline = false;
            stand.Tap("News"); // the server still sends what is over: its clock may be a little behind
            Assert.IsTrue(stand.Menu.Has("News/raid"));
            Assert.IsFalse(stand.Menu.Has("News/arena"));
            stand.Pass(5000);
            Assert.IsFalse(stand.Menu.Has("News/raid"));
            Assert.IsTrue(stand.Menu.Has("News/rooms"));
        }

        /// <summary>The day of the server, which the card says too: on every phone the same one, to the first and the last minute.</summary>
        [Test]
        public void TheDayIsThatOfTheServer()
        {
            var before = Environment.GetEnvironmentVariable("TZ");
            try
            {
                foreach (var zone in new[] { "UTC", "Pacific/Kiritimati", "Pacific/Pago_Pago" })
                {
                    Environment.SetEnvironmentVariable("TZ", zone);
                    TimeZoneInfo.ClearCachedData();
                    using var stand = new NewsStand();
                    stand.Server.News[0].StartsAtMs = new DateTimeOffset(2027, 1, 4, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
                    stand.Server.News[1].StartsAtMs = new DateTimeOffset(2027, 1, 4, 23, 59, 59, TimeSpan.Zero).ToUnixTimeMilliseconds();
                    stand.Start();
                    stand.Tap("News");
                    foreach (var id in new[] { "rope", "arena" }) Assert.AreEqual("4 January, UTC", stand.Menu.Part("News/" + id + "/Day").Text, zone + " " + id);
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("TZ", before);
                TimeZoneInfo.ClearCachedData();
            }
        }

        /// <summary>A server that somebody else has taken over sends whatever he likes. The phone draws letters and its own pictures, and leads only to its own places.</summary>
        [Test]
        public void NothingForeignGetsIn()
        {
            using var stand = new NewsStand();
            const string Bad = "<a href=\"https://example.com\">Tap</a> javascript:alert(1)";
            stand.Server.News.Clear();
            stand.Server.News.Add(stand.Server.One("bad", "https://example.com", "https://example.com/picture.png", "https://example.com", Bad, Bad));
            stand.Start();
            stand.Tap("News");
            Assert.AreEqual("banner_sky", stand.Menu.Part("News/bad").Art);
            OnlyOurs();
            stand.Tap("News/bad");
            OnlyOurs();
            Assert.AreEqual("Notice", stand.Menu.Part("Story").Tag);
            Assert.AreEqual(Bad, stand.Menu.Part("Words").Text, "letters, as they came");
            Assert.IsFalse(stand.Menu.Has("Main"));
            foreach (var piece in stand.Menu.Pieces.Where(p => p.Hit != null && p.Id != "Back")) Assert.IsTrue(Regex.IsMatch(piece.Id, "^(Story|Tabs/|Top/)"), piece.Id + " takes a tap");
            stand.Tap("Story");
            Assert.IsInstanceOf<StoryPage>(stand.Menu.Desk.Page, "the picture leads nowhere");

            // How the letters are drawn: UiKit/KitArt.cs draws them without rich text. And no code of the news opens an address or loads anything.
            StringAssert.Contains("text.richText = false", File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game/UiKit/KitArt.cs")));
            foreach (var file in Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Assets/Game/News"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("Tests")))
                Assert.IsFalse(Regex.IsMatch(File.ReadAllText(file), "OpenURL|UnityWebRequest|HttpClient|WebView|Process\\.|Assembly\\.Load|AssetBundle"), file);

            void OnlyOurs()
            {
                foreach (var piece in stand.Menu.Pieces.Where(p => p.Kind != PieceKind.Word)) Assert.IsFalse(piece.Picture.Contains("example"), piece.Id);
            }
        }

        /// <summary>The words of the config and of the app are the same ones, and each picture is in the look.</summary>
        [Test]
        public void TheListsAreThoseOfTheConfig()
        {
            var row = JObject.Parse(Repo("config/schemas/news.schema.json"))["properties"]!["news"]!["items"]!["properties"]!;
            string[] Words(string key) => row[key]!["enum"]!.Select(w => (string)w!).ToArray();
            CollectionAssert.AreEquivalent(Words("picture"), Looks.Pictures.Keys);
            CollectionAssert.AreEquivalent(Words("place"), Looks.Places.Keys);
            foreach (var kind in Words("kind")) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Kind + kind), kind);
            Assert.IsNull(Looks.Place("Menu"), "a place of the menus that is not in the list");
            Assert.IsNull(Looks.Say(PaperMenu.Words, "{name:item.not_there_yet}"));
            var pictures = Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Assets"), "*.png", SearchOption.AllDirectories).Where(f => f.Replace('\\', '/').Contains("Looks/Plain/Pictures/")).Select(Path.GetFileNameWithoutExtension).ToArray();
            foreach (var (ground, who) in Looks.Pictures.Values)
                foreach (var picture in who.Select(w => w.Art).Append(ground)) CollectionAssert.Contains(pictures, picture);
        }

        /// <summary>The news that are shipped: every name in them is known, and all of it fits on every glass.</summary>
        [Test]
        public void TheShippedNewsFit()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var stand = new NewsStand(glass);
                var shipped = Ship(stand);
                stand.Start();
                stand.Tap("News");
                Assert.AreEqual(shipped.Length, stand.Watch.Shown(stand.Menu.Desk).Count, "one names something that the strings do not have");
                Fits(stand, name);
                foreach (var one in shipped)
                {
                    stand.Menu.Desk.Go(new StoryPage(stand.Watch, stand.Watch.Shown(stand.Menu.Desk).Single(s => s.Info.Id == one.Id)));
                    stand.Pass(800);
                    Fits(stand, name + " " + one.Id);
                    stand.Tap("Back");
                }
            }
        }

        [Test]
        public void EveryWindowFits()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var stand = new NewsStand(glass);
                stand.Open();
                stand.Start();
                Fits(stand, name + " Home");
                stand.Open((Unlock[])Enum.GetValues(typeof(Unlock)));
                stand.Again();
                while (stand.Menu.Desk.PopUp != null)
                {
                    Fits(stand, name);
                    stand.Tap("Close");
                }
            }
        }

        /// <summary>News about something that this app does not have yet: it cannot name it, so it leaves them out.</summary>
        [Test]
        public void NewsForANewerAppAreLeftOut()
        {
            using var stand = new NewsStand();
            stand.Server.News[0].Text = "Get {name:item.not_there_yet}";
            stand.Start();
            Assert.AreEqual("3", stand.Menu.Part("News").Mark);
            stand.Tap("News");
            Assert.IsFalse(stand.Menu.Has("News/rope"));
        }

        [Test]
        public void EmptyWaitingAndWithoutAnAnswer()
        {
            using var stand = new NewsStand();
            var all = stand.Server.News.ToArray();
            stand.Server.News.Clear();
            stand.Start();
            stand.Menu.Hold = true;
            stand.Tap("News");
            Assert.AreEqual(State.Loading, stand.Menu.Part("Coming 0").State);
            Assert.IsFalse(stand.Menu.Has("ReadAll"));
            stand.Menu.Hold = false;
            stand.Pass(300);
            Assert.AreEqual("No news right now", stand.Menu.Part("None").Text);
            stand.Tap("Back");
            stand.Server.News.AddRange(all);
            stand.Tap("News");
            Assert.IsTrue(stand.Menu.Has("News/rope"));
            stand.Tap("Back");
            stand.Menu.Hold = true;
            stand.Tap("News");
            Assert.IsTrue(stand.Menu.Has("News/rope"), "what is known stands there at once");
            stand.Menu.Hold = false;
            stand.Tap("Back");
            stand.Menu.Server.Offline = true;
            stand.Tap("News");
            Assert.IsInstanceOf<MessagePopUp>(stand.Menu.Desk.PopUp, "whoever asks for the page hears that there is no connection");
            stand.Menu.Server.Offline = false;
            stand.Tap("Yes");
            Assert.IsNull(stand.Menu.Desk.PopUp);
        }

        /// <summary>
        /// The person's word of 28 December 2026: what is new, the event, the news, gifts, items and the starter missions show on the Home that a player has on an
        /// ordinary day, with what the config ships and nothing else. No event runs then, so the card says what comes. Pass and expedition are not built: no button.
        /// </summary>
        [Test]
        public void HomeOfAnOrdinaryDay()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var stand = new NewsStand(glass, now: new DateTimeOffset(2026, 12, 28, 21, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds());
                Ship(stand);
                stand.Server.Events.Clear();
                stand.Server.Summon.Banners.RemoveAll(b => b.Info.Id != "ba_gear"); // the only one that is not closed
                stand.Server.Summon.Banners[0].Info.EndsAtMs = 0;
                stand.Start();
                foreach (var id in new[] { "Banner", "Event", "News", "Gifts", "Items", "Starter", "Missions" }) Assert.IsTrue(stand.Menu.Has(id), id);
                foreach (var id in new[] { "Pass", "Expedition", "Event_missions" }) Assert.IsFalse(stand.Menu.Has(id), id);
                Assert.AreEqual(("Siege Ropes", "In 6 d", "card_siege"), (stand.Menu.Part("Event").Text, stand.Menu.Part("Event").Text2, stand.Menu.Part("Event").Art));
                CollectionAssert.AreEqual(new[] { "Summon: Breach Spear", "Test your team in the Arena", "Another raid boss each week", "Fight side by side" }, stand.Offers());
                foreach (var offer in stand.Offers())
                {
                    Assert.AreEqual(offer, stand.Menu.Part("Banner").Text);
                    Fits(stand, name + " " + offer);
                    if (offer.StartsWith("Another", StringComparison.Ordinal)) stand.Menu.WritePieces("Home-today", name);
                    stand.Menu.Swipe("Banner", 1);
                    stand.Pass(1000);
                }
                Assert.IsTrue(stand.Tap("Event"));
                Assert.IsInstanceOf<MessagePopUp>(stand.Menu.Desk.PopUp);
                Assert.IsTrue(stand.Menu.Pieces.Any(p => p.Text == "This event begins in 6 d."));
                Assert.IsTrue(stand.Tap("Close"));
                stand.Pass(1000);
                Assert.IsNull(stand.Menu.Desk.PopUp);
                Assert.IsInstanceOf<Game.Home.HomePage>(stand.Menu.Desk.Page);
                stand.Menu.Swipe("Banner", 1);
                stand.Pass(1000);
                Assert.IsTrue(stand.Tap("Banner"));
                stand.Pass(1000);
                Assert.IsInstanceOf<StoryPage>(stand.Menu.Desk.Page);
                Assert.IsTrue(stand.Menu.Pieces.Any(p => p.Text == "Test your team in the Arena"), "its own story");
                stand.Menu.Desk.Back();
                stand.Pass(1500);
                Assert.IsInstanceOf<NewsPage>(stand.Menu.Desk.Page, "it leads on only once");
            }
        }

        /// <summary>Each banner of the news opens the story whose title it shows.</summary>
        [Test]
        public void ANewsBannerOpensItsOwnStory()
        {
            using var stand = new NewsStand().Start();
            foreach (var story in stand.Server.News.Where(n => n.Kind != "event").ToArray())
            {
                for (var i = 0; stand.Menu.Part("Banner").Text != story.Title && i < 8; i++)
                {
                    stand.Menu.Swipe("Banner", 1);
                    stand.Pass(400);
                }
                Assert.AreEqual(story.Title, stand.Menu.Part("Banner").Text);
                stand.Tap("Banner");
                stand.Pass(1000);
                Assert.IsInstanceOf<StoryPage>(stand.Menu.Desk.Page, story.Id);
                Assert.AreEqual((story.Title, story.Text), (stand.Menu.Part("Story").Text, stand.Menu.Part("Words").Text));
                stand.Menu.Desk.Go("Home");
                stand.Pass(1500);
            }
        }

        /// <summary>For our own eyes: UiKit/Preview~/preview.mjs.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var stand = new NewsStand(glass);
                Ship(stand);
                var before = new[] { Unlock.Shop, Unlock.DailyMissions, Unlock.Arena, Unlock.Coop };
                stand.Open(before);
                stand.Start();
                stand.Watch.Read(stand.Menu.Desk, "raid_2027_01");
                stand.Pass(1000);
                stand.Menu.WritePieces("News-home", name);
                stand.Tap("News");
                stand.Pass(1000);
                stand.Menu.WritePieces("News", name);
                stand.Tap("News/rope_2027_01");
                stand.Pass(1000);
                stand.Menu.WritePieces("News-story", name);
                stand.Tap("Back");
                stand.Tap("Back");
                stand.Open(before.Append(Unlock.Guilds).Append(Unlock.WeeklyRaid).ToArray());
                stand.Again();
                stand.Pass(1000);
                stand.Menu.WritePieces("News-opened", name);
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/News")));
        }

        /// <summary>The server has the news of config/news.json, the newest first.</summary>
        private static Game.Config.NewsItem[] Ship(NewsStand stand)
        {
            var shipped = PaperMenu.Config.Tables.NewsItemTable.All.OrderByDescending(n => n.StartsAt).ThenBy(n => n.Id, StringComparer.Ordinal).ToArray();
            stand.Server.News.Clear();
            stand.Server.News.AddRange(shipped.Select(n => stand.Server.One(n.Id, n.Kind, n.Picture, n.Place, n.Title, n.Text)));
            for (var i = 0; i < shipped.Length; i++)
                (stand.Server.News[i].StartsAtMs, stand.Server.News[i].EndsAtMs) = (Game.Config.Moment.Read(shipped[i].StartsAt).ToUnixTimeMilliseconds(), Game.Config.Moment.Read(shipped[i].EndsAt).ToUnixTimeMilliseconds());
            return shipped;
        }

        private static string Repo(string file) => File.ReadAllText(Path.Combine(PaperMenu.Repo, file));

        private static void Fits(NewsStand stand, string where)
        {
            var out_ = stand.Menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "" && !Fit(p)).Select(p => p.Id + " \"" + p.Text + "\"");
            CollectionAssert.IsEmpty(out_, where);

            // Letters.Fit breaks at spaces only: of words with line breaks each line is asked by itself how many lines it needs.
            bool Fit(Piece p)
            {
                if (!p.Lines || !p.Text.Contains('\n')) return Letters.Fit(p, stand.Menu.Look);
                var one = stand.Menu.Look.Role(p.Role).Size * 1.2f;
                int Needs(string line) => Enumerable.Range(1, 20).First(n => Letters.Fit(new Piece(p.Id, p.Kind, new Box(0, 0, p.Box.Width, n * one + .1f)) { Text = line, Role = p.Role, Lines = true }, stand.Menu.Look));
                return p.Text.Split('\n').Sum(Needs) * one <= p.Box.Height;
            }
        }
    }
}
