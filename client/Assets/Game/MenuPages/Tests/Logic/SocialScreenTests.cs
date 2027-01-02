using System;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.MenuPages.Tests
{
    public sealed class SocialScreenTests
    {
        private static PaperMenu Open(string place, out SocialCalls social, Action<MenuCalls, SocialCalls>? before = null)
        {
            var menu = new PaperMenu(MenuPagesPlaces.All().ToArray());
            var calls = menu.Player.WithMenuPages();
            social = menu.Player.WithSocial();
            before?.Invoke(calls, social);
            menu.Start();
            menu.Desk.Go(place);
            menu.Pass(1000);
            return menu;
        }

        /// <summary>The first row whose name is this one.</summary>
        private static void TapRow(PaperMenu menu, string text)
        {
            var row = menu.Ids.FirstOrDefault(i => (i.StartsWith("Person/", StringComparison.Ordinal) || i.StartsWith("Guild/", StringComparison.Ordinal)) && menu.Part(i).Text == text) ?? throw new AssertionException("no row says " + text);
            Assert.IsTrue(menu.Tap(row), text);
            menu.Pass(300);
        }

        private static void Tap(PaperMenu menu, params string[] ids)
        {
            foreach (var id in ids)
            {
                Assert.IsTrue(menu.Tap(id), id);
                menu.Pass(1000);
            }
        }

        private static bool Shows(PaperMenu menu, string text) => menu.Ids.Any(i => menu.Part(i).Text == text);

        [Test]
        public void Friends()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open("Friends", out var social);
            Assert.AreEqual("2/50", menu.Part("Title").Text2);
            Assert.AreEqual("Your code ABC DEF GHJ", menu.Part("Mine").Text);
            Assert.IsTrue(Shows(menu, "Player 004242"), "always six digits");
            Assert.AreEqual("Rank 42, here now", menu.Part("Person/0").Text2);
            Assert.AreEqual("1", menu.Part("Lists/waiting").Mark);

            // Find: a wrong code is put right in the same place, and what is sent promises nothing.
            Tap(menu, "Main", "Code");
            keys.Type("abc");
            menu.Pass(50);
            Tap(menu, "Send");
            Assert.AreEqual(PaperMenu.Words.Text("refused.social_code_wrong"), menu.Part("Box").Text2);
            Tap(menu, "Close");
            Assert.AreEqual("abc", menu.Part("Code").Text);
            Tap(menu, "Code");
            keys.Type("kkk mmm nnn");
            menu.Pass(50);
            Tap(menu, "Send");
            Assert.AreEqual("If somebody has this code, they can see your request.", menu.Part("Box").Text2);
            Tap(menu, "Close", "Lists/sent");
            TapRow(menu, "KKK MMM NNN");
            Tap(menu, "TakeBack");
            Assert.IsEmpty(social.Friends.Sent);
            Assert.IsTrue(menu.Has("None"));

            // Accept.
            Tap(menu, "Lists/waiting");
            TapRow(menu, "Player 222222");
            Tap(menu, "Accept");
            Assert.IsNull(menu.Part("Lists/waiting").Mark);
            Assert.AreEqual("3/50", menu.Part("Title").Text2);
            Tap(menu, "Lists/friends");
            Assert.IsTrue(Shows(menu, "Player 222222"));

            // Remove, only after the question.
            TapRow(menu, "Player 004242");
            Tap(menu, "Unfriend");
            StringAssert.Contains("Player 004242", menu.Part("Box").Text2);
            Assert.AreEqual(3, social.Friends.Friends.Length);
            Tap(menu, "Sure");
            Assert.AreEqual(2, social.Friends.Friends.Length);
            Assert.IsFalse(Shows(menu, "Player 004242"));

            // Block: gone from every list, and back only by unblocking.
            TapRow(menu, "Player 111111");
            Tap(menu, "Block", "Sure");
            Assert.IsFalse(Shows(menu, "Player 111111"));
            Tap(menu, "Lists/met");
            Assert.IsFalse(Shows(menu, "Player 111111"));
            Tap(menu, "Lists/blocked");
            TapRow(menu, "Player 111111");
            Tap(menu, "Unblock");
            Assert.IsEmpty(social.Friends.Blocked);

            // Somebody from a battle, and a new code.
            Tap(menu, "Lists/met");
            TapRow(menu, "Player 333333");
            Tap(menu, "Ask", "Close");
            Assert.AreEqual(333333, social.Friends.Sent.Single().Tag);
            Tap(menu, "NewCode", "Sure");
            Assert.AreEqual("Your code ZZZ YYY XXX", menu.Part("Mine").Text);
        }

        /// <summary>Another phone was faster: said, and the list is as it is now.</summary>
        [Test]
        public void SomebodyWhoIsGone()
        {
            using var menu = Open("Friends", out var social);
            Tap(menu, "Lists/waiting");
            TapRow(menu, "Player 222222");
            social.Friends.Waiting = Array.Empty<WaitingInfo>();
            Tap(menu, "Accept");
            Assert.AreEqual(PaperMenu.Words.Text("refused.not_found"), menu.Part("Box").Text2);
            Tap(menu, "Close");
            Assert.IsTrue(menu.Has("None"));
        }

        /// <summary>T-101: he has gone on before the answer to his step is there. It counts, and no window comes over the next page.</summary>
        [Test]
        public void NoWindowOverTheNextPage([Values("Friends", "Guild")] string place, [Values(false, true)] bool goes)
        {
            using var menu = Open(place, out var social);
            if (place == "Friends") Tap(menu, "Lists/met");
            TapRow(menu, place == "Friends" ? "Player 333333" : "Night Lanterns");
            if (place == "Guild") Tap(menu, "Report");
            menu.Hold = true;
            Assert.IsTrue(menu.Tap(place == "Friends" ? "Ask" : "Report/Name"));
            menu.Pass(100);
            Assert.IsNull(menu.Desk.PopUp);
            if (goes) Assert.IsTrue(menu.Desk.Go("Support"));
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(1, place == "Friends" ? social.Friends.Sent.Count(s => s.Tag == 333333) : social.Reports.Count);
            Assert.AreEqual(!goes, menu.Desk.PopUp is MessagePopUp);
        }

        /// <summary>T-101: the keyboard of the search lay over the next page.</summary>
        [Test]
        public void TheKeyboardGoesWithThePage([Values("back", "forward", "scene")] string way)
        {
            using var keys = new PaperKeyboard();
            using var menu = Open("Guild", out _);
            Tap(menu, "Search");
            Assert.IsTrue(keys.Open);
            if (way == "back") menu.Desk.Back();
            else if (way == "forward") menu.Desk.Go("Friends");
            else menu.Desk.End();
            Assert.IsFalse(keys.Open);
        }

        /// <summary>A thousand friends are a few rows that walk.</summary>
        [Test]
        public void ManyFriends()
        {
            using var menu = Open("Friends", out _, (_, s) => s.Friends.Friends = Enumerable.Range(1, 300).Select(i => new FriendInfo { Id = Guid.NewGuid(), Tag = i, Rank = i }).ToArray());
            Assert.That(menu.Ids.Count(i => i.StartsWith("Person/", StringComparison.Ordinal)), Is.LessThan(20));
            menu.Built();
            menu.Scroll(166 * 200);
            menu.Pass(50);
            Assert.IsTrue(Shows(menu, "Player 000203"));
            Assert.AreEqual(0, menu.Built(), "rows walk, nothing is built");
            TapRow(menu, "Player 000203");
            Assert.AreEqual("Player 000203", menu.Part("Box").Text);
        }

        /// <summary>The server says it is not for this account: said on the page, no lists, no message again and again.</summary>
        [Test]
        public void WhatIsNotForThisAccountIsSaidOnce()
        {
            foreach (var (place, doors, refused, text) in new[]
            {
                ("Friends", DoorReason.Age, null, "This is not available for this account."),
                ("Guild", DoorReason.Age, null, "This is not available for this account."),
                ("Friends", DoorReason.None, SocialErrorCodes.StageNotWon, PaperMenu.Words.Text("refused.social_stage_not_won")),
                ("Guild", DoorReason.None, (string?)SocialErrorCodes.RankTooLow, PaperMenu.Words.Text("refused.social_rank_too_low")),
            })
            {
                using var menu = Open(place, out _, (c, s) =>
                {
                    c.Friends = c.Guild = doors;
                    s.Refused = refused;
                });
                Assert.AreEqual(text, menu.Part("Closed").Text2, place);
                Assert.IsFalse(menu.Has("Main"));
                Assert.IsFalse(menu.Has("Box"));
                menu.Server.Arrived.Clear();
                menu.Pass(60_000);
                Assert.IsEmpty(menu.Server.Calls);
            }
        }

        /// <summary>The open question of the month of birth is asked here, and then the page is there.</summary>
        [Test]
        public void TheOpenQuestionFirst()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open("Friends", out _, (c, _) => c.AgeAnswered = false);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "GetFriends");
            Tap(menu, "Age", "Month/3", "Year");
            keys.Type("1990");
            menu.Pass(50);
            Tap(menu, "Next", "Send");
            Assert.IsTrue(menu.Has("Person/0"));
        }

        [Test]
        public void Guild()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open("Guild", out var social);
            Assert.IsTrue(Shows(menu, "Night Lanterns"));

            // Search by the beginning of a name.
            Tap(menu, "Search");
            keys.Type("qui");
            menu.Pass(300);
            Assert.IsFalse(Shows(menu, "Night Lanterns"));
            TapRow(menu, "Quiet Harbor");
            Assert.AreEqual("Ask to join", menu.Part("Join").Text);
            Tap(menu, "Join");
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.GuildAsked), menu.Part("Box").Text2);
            Tap(menu, "Close", "Lists/asked");
            TapRow(menu, "Quiet Harbor");
            Tap(menu, "TakeBack");
            Assert.IsEmpty(social.Asked);

            // Found one: a name that is taken is put right in the same place.
            Tap(menu, "Main", "GuildName");
            keys.Type("Night Lanterns");
            menu.Pass(50);
            Tap(menu, "Send");
            Assert.AreEqual(PaperMenu.Words.Text("refused.social_name_taken"), menu.Part("Box").Text2);
            Tap(menu, "Close", "GuildName");
            keys.Type("Paper Boats");
            menu.Pass(50);
            Tap(menu, "GuildAbout");
            keys.Type("Slow and kind.");
            menu.Pass(50);
            Tap(menu, "Open", "Send");
            Assert.AreEqual("Paper Boats", menu.Part("Name").Text);
            Assert.AreEqual("Slow and kind.", menu.Part("About").Text);
            Assert.IsFalse(social.Mine!.Info.Open);
            Assert.AreEqual("1/30", menu.Part("Title").Text2);

            // Who wants to come in.
            social.Mine.Asking = new[] { new GuildAskingInfo { Id = Guid.NewGuid(), Tag = 777777, Rank = 20 } };
            menu.Desk.Refresh();
            menu.Pass(500);
            Assert.AreEqual("1", menu.Part("Lists/asking").Mark);
            Tap(menu, "Lists/asking");
            TapRow(menu, "Player 777777");
            Tap(menu, "Accept", "Lists/members");
            TapRow(menu, "Player 777777");
            Tap(menu, "Officer");
            Assert.AreEqual(GuildPlace.Officer, social.Mine.Members.Single(m => m.Tag == 777777).Role);

            // Invite by code, and what the week brought.
            Tap(menu, "Main", "Code");
            keys.Type("KKKMMMNNN");
            menu.Pass(50);
            Tap(menu, "Send");
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.InviteSent), menu.Part("Box").Text2);
            Tap(menu, "Close", "Lists/goal");
            Assert.AreEqual("Guild Mark x100", menu.Part("Person/0").Text);
            StringAssert.Contains("61 wins", menu.Part("Goal/State").Text);

            // Leave: a leader is told that somebody else will lead, and only after the question.
            Tap(menu, "Leave");
            StringAssert.Contains("somebody else will lead", menu.Part("Box").Text2);
            Tap(menu, "Close");
            Assert.IsNotNull(social.Mine);
            Tap(menu, "Leave", "Sure");
            Assert.IsNull(social.Mine);
            Assert.IsTrue(menu.Has("Search"));
            Assert.AreEqual("off", menu.Part("Main").Tint, "not at once into the next one");
            Tap(menu, "Main");
            StringAssert.Contains("in 23 h", menu.Part("Box").Text2);
        }

        /// <summary>T-280: a guild without a free place is seen before one taps it: its row is dull and says so. It still opens, for its words and to report it.</summary>
        [Test]
        public void AFullGuildIsSeen()
        {
            using var menu = Open("Guild", out _);
            Element Row(string name) => menu.Ids.Select(i => menu.Part(i)).Single(e => e.Part == "list-row" && e.Text == name);
            Assert.AreEqual(((string?)null, "12/30"), (Row("Night Lanterns").Tint, Row("Night Lanterns").Text3));
            Assert.AreEqual(("off", "Full"), (Row("Quiet Harbor").Tint, Row("Quiet Harbor").Text3));
            TapRow(menu, "Quiet Harbor");
            Assert.IsNotNull(menu.Desk.PopUp);
        }

        /// <summary>T-234: before anybody has typed there is no "like that". What was typed counts only once the server was asked about it.</summary>
        [Test]
        public void NoGuildYet()
        {
            using var keys = new PaperKeyboard();
            using var menu = Open("Guild", out var social, (_, s) => s.Found.Clear());
            string? Said() => menu.Part("None").Text2; // on its panel, under "Nobody yet"
            var (yet, like) = (PaperMenu.Words.Text(TextIds.NoGuildYet), PaperMenu.Words.Text(TextIds.None + "find"));
            Assert.AreNotEqual(yet, like);
            Assert.AreEqual(yet, Said());
            StringAssert.Contains(menu.Part("Main").Text!, yet, "it names the button that founds one");
            Assert.IsNull(menu.Part("Main").Tint);

            Tap(menu, "Search");
            menu.Pass(300);
            // While he types, the list is still that of before, and so is what it says.
            keys.Press("qu");
            menu.Pass(300);
            Assert.AreEqual("qu", menu.Part("Search").Text);
            Assert.AreEqual(yet, Said());
            keys.Type("qui");
            menu.Pass(300);
            Assert.AreEqual(like, Said());
            Assert.AreEqual("qui", menu.Part("Search").Text);
            Tap(menu, "Search");
            keys.Press("");
            menu.Pass(300);
            Assert.AreEqual(like, Said());
            keys.Type("");
            menu.Pass(1000);
            Assert.AreEqual(yet, Said());
        }

        [Test]
        public void ADoubleTapNeverLeavesAGuild()
        {
            using var menu = Open("Guild", out var social, (_, s) => s.In(SocialCalls.Guild("Night Lanterns", true, 2), GuildPlace.Member, SocialCalls.Member(555555, GuildPlace.Leader)));
            menu.Tap("Leave");
            for (var i = 0; i < 40; i++)
            {
                menu.Pass(PaperMenu.Picture);
                if (menu.Has("Sure")) menu.Hurry("Sure");
            }
            Assert.IsNotNull(social.Mine);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "LeaveGuild");
        }

        /// <summary>Alone in it: the player is told that the guild closes for good, and the server hears that he was.</summary>
        [Test]
        public void TheLastOneClosesTheGuild()
        {
            using var menu = Open("Guild", out var social, (_, s) => s.In(SocialCalls.Guild("Night Lanterns", true, 1), GuildPlace.Leader));
            Tap(menu, "Leave");
            StringAssert.Contains("closes for good", menu.Part("Box").Text2);
            Tap(menu, "Sure");
            Assert.IsNull(social.Mine);
        }

        /// <summary>200 signs, the most that the server takes, have room for capitals too and end above the buttons.</summary>
        [Test]
        public void TheLongestWordsOfAGuildFit()
        {
            static void Fits(PaperMenu menu, string words, float line, float sign, string below)
            {
                var (box, under) = (menu.Place(words), menu.Place(below));
                Assert.That(box.Height, Is.GreaterThanOrEqualTo(line * (float)Math.Ceiling(200 / Math.Floor(box.Width / sign))), words);
                Assert.That(box.Y + box.Height, Is.LessThanOrEqualTo(under.Y), words);
            }
            using var menu = Open("Guild", out var social);
            var text = string.Concat(Enumerable.Repeat("We play in the evening together ", 7)).Substring(0, 200);
            social.Found[0].About = text;
            menu.Desk.Refresh();
            menu.Pass(500);
            Tap(menu, "Guild/0");
            Assert.AreEqual(text, menu.Part("Words").Text);
            Fits(menu, "Words", 48, 24, "Join");
            Tap(menu, "Close");
            var mine = SocialCalls.Guild("Night Lanterns", false, 3);
            mine.About = text;
            social.In(mine, GuildPlace.Leader);
            menu.Desk.Refresh();
            menu.Pass(500);
            Fits(menu, "About", 41, 20, "Leave");
            Box ground = menu.Place("Ground"), said = menu.Place("About");
            Assert.IsTrue(said.X >= ground.X + 9 && said.Y >= ground.Y + 9 && said.Right <= ground.Right - 9 && said.Bottom <= ground.Bottom - 9, "the words lie inside the frame of their panel");
            Assert.LessOrEqual(ground.Bottom, menu.Place("Leave").Y);
            Assert.That(menu.Place("Leave").Y + menu.Place("Leave").Height, Is.LessThan(menu.Place("Person/0").Y));
            Tap(menu, "Edit");
            Fits(menu, "GuildAbout/Words", 41, 20, "GuildAbout/Name");
        }

        [Test]
        public void InvitedMemberAndReport()
        {
            using var menu = Open("Guild", out var social, (_, s) => s.Invites.Add(new GuildInviteInfo { Id = Guid.NewGuid(), Guild = SocialCalls.Guild("Blue Kites", false, 4), EndsAtMs = 1_798_210_983_000 + 86_400_000 }));
            Assert.AreEqual("1", menu.Part("Lists/invites").Mark);
            Tap(menu, "Lists/invites");
            TapRow(menu, "Blue Kites");
            Tap(menu, "Report", "Report/Name", "Close");
            CollectionAssert.AreEqual(new[] { GuildReportReason.Name }, social.Reports);
            TapRow(menu, "Blue Kites");
            Tap(menu, "Join");
            Assert.AreEqual("Blue Kites", menu.Part("Name").Text);
            Assert.IsFalse(menu.Has("Lists/asking"), "a plain member decides about nobody");
            Assert.IsFalse(menu.Has("Edit"));
            Assert.IsFalse(menu.Has("Main"));
            TapRow(menu, "Player 666666");
            Assert.IsFalse(menu.Has("Remove"));
            Assert.IsFalse(menu.Has("Officer"));
        }
    }
}
