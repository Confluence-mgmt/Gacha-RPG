using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.RoomScreens.Tests
{
    /// <summary>Where things stand on the glass, against the measures of the picture of a room: README.md.</summary>
    public sealed class RoomPlaceTests
    {
        /// <summary>Page, part, then left, right, top and bottom on a glass 1871 high without a rim, as in docs/REFERENCE_TOUR.md.</summary>
        private static readonly (string Page, string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Table =
        {
            ("lobby", "Stage", 20, 627, 26, 208, false),
            ("lobby", "Code", 667, 1062, 129, 192, false),
            ("lobby", "Unit/0", 5, 262, 246, 585, false),
            ("lobby", "Unit/2", 547, 804, 246, 585, false),
            ("lobby", "Player/0", 5, 262, 589, 638, false),
            ("lobby", "Player/2", 547, 804, 589, 638, false),
            // Not as in the picture, where they are 108 wide and have no words: a word under each needs the room (Unity run 52041039246).
            ("lobby", "Say/log", 14, 158, 1115, 1259, true),
            ("lobby", "Say/stickers", 170, 314, 1115, 1259, true),
            ("lobby", MenuFrame.Main, 300, 780, 1523, 1655, true),
            ("stickers", "Drawer", 20, 1059, 1275, 1831, true),
            ("stickers", "Phrase/0", 56, 220, 1305, 1466, true),
            ("stickers", "Phrase/11", 256, 420, 1661, 1822, true),
        };

        /// <summary>The steps of the picture room-host (RoomSceneTests), which only Unity makes: he is the host, and nothing lies over the crosses.</summary>
        [Test]
        public void TheWayToThePictureOfTheHost()
        {
            using var menu = new PaperMenu(RoomPlaces.All().Concat(Quests.Tests.ScreenshotTests.Everything().Where(p => p.Id != RoomPlaces.Room && p.Id != RoomPlaces.Join)).ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            using var rooms = new FakeRooms(menu.Player, PaperMenu.Config);
            menu.Start();
            Assert.IsTrue(menu.Desk.Go(Samples.HostWay[0]), "this home has other buttons");
            menu.Pass(1200);
            foreach (var step in Samples.HostWay.Skip(1).Take(Samples.HostWay.Length - 3))
            {
                Assert.IsTrue(menu.Tap(step), step + ": " + string.Join(", ", menu.Ids));
                menu.Pass(1200);
            }
            Assert.IsTrue(menu.Has(Samples.HostWay[Samples.HostWay.Length - 2]));
            Samples.Guests(rooms.Mine!);
            menu.Pass(500);
            Assert.AreEqual(rooms.Mine!.You!.Number, rooms.Mine.Host);
            for (var seat = 1; seat < 4; seat++) Assert.IsTrue(menu.Has("Remove/" + seat));
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>T-224: "Nobody heals" lies over nothing, in the lobby and while it counts down, on each glass.</summary>
        [Test]
        public void NobodyHealsHasAPlace()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, RoomPlaces.All().Concat(Quests.Tests.ScreenshotTests.Everything().Where(p => p.Id != RoomPlaces.Room && p.Id != RoomPlaces.Join)).ToArray());
                _ = new QuestCalls(menu.Player, PaperMenu.Config);
                menu.Player.Energy.Points = 100;
                menu.Player.Units.RemoveAll(u => u.Unit == "u05");
                using var rooms = new FakeRooms(menu.Player, PaperMenu.Config);
                menu.Start();
                menu.Desk.Go(RoomPlaces.Room, QuestCalls.Giant);
                menu.Pass(1000);
                Assert.IsTrue(menu.Tap("Kind/friends"));
                menu.Pass(1000);
                var guest = rooms.Mine!.Sit(222_222);
                guest.Units = new[] { "u08", "u04" }.Select(u => new RoomUnit { Unit = u, Tier = 4, Level = 80 }).ToArray();
                rooms.Mine.Moved();
                menu.Pass(1000);
                Look("lobby");
                rooms.Mine.Ready(guest, true);
                menu.Pass(700);
                Assert.IsTrue(menu.Tap(MenuFrame.Main));
                menu.Pass(500);
                Assert.IsTrue(menu.Has("Count"));
                Look("countdown");
                rooms.Mine.IsSlow = true;
                rooms.Pass(3000);
                menu.Pass(400);
                Assert.AreEqual(PaperMenu.Words.Text(TextIds.Starting), menu.Part("Count/Words").Text);
                Assert.IsNotEmpty(menu.Part("News").Text ?? "", "and something to read stands there too");
                // They lay on each other on a phone of 1080 x 2400 (T-279).
                Box starts = menu.Place("Count/Words"), news = menu.Place("News");
                Assert.IsTrue(starts.Bottom <= news.Y || news.Bottom <= starts.Y, "the news lies on \"" + menu.Part("Count/Words").Text + "\" on " + name + ": " + news + " on " + starts);
                menu.WritePieces("Rooms-starting", name);

                void Look(string page)
                {
                    Assert.IsTrue(menu.Has("NobodyHeals"), page + " on " + name);
                    menu.WritePieces("Rooms-nobody-heals-" + page, name);
                    var note = menu.Place("NobodyHeals");
                    foreach (var id in menu.Ids.Where(id => new[] { "Say/", "More/", "Unit/", "Player/", "Free/", "Count/Strip", "News", "Units", MenuFrame.Main, MenuFrame.Back }.Any(start => id.StartsWith(start, StringComparison.Ordinal))).ToArray())
                    {
                        var other = menu.Place(id);
                        Assert.IsFalse(note.X < other.Right && other.X < note.Right && note.Y < other.Bottom && other.Y < note.Bottom, "it lies over " + id + ", " + page + " on " + name);
                    }
                    Apart(menu, page + " on " + name);
                }
            }
        }

        /// <summary>Holds the places and writes the pieces for the preview, on a tall phone, a small one and a tablet.</summary>
        [Test]
        public void Places()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, RoomPlaces.All().Concat(Quests.Tests.ScreenshotTests.Everything().Where(p => p.Id != RoomPlaces.Room && p.Id != RoomPlaces.Join)).ToArray());
                _ = new QuestCalls(menu.Player, PaperMenu.Config);
                menu.Player.Energy.Points = 100;
                using var rooms = new FakeRooms(menu.Player, PaperMenu.Config) { InGuild = true };
                menu.Start();
                void Pass(float milliseconds)
                {
                    for (; milliseconds > 0; milliseconds -= 100)
                    {
                        rooms.Pass(Math.Min(100, milliseconds));
                        menu.Pass(Math.Min(100, milliseconds));
                    }
                }
                void Look(string page, string? step = null, float wait = 1000)
                {
                    if (step != null) Assert.IsTrue(menu.Tap(step), step + " on " + name);
                    Pass(wait);
                    menu.WritePieces("Rooms-" + page, name);
                    var side = (glass.Width - 1080) / 2;
                    foreach (var (_, id, left, right, top, bottom, foot) in Table.Where(t => t.Page == page))
                    {
                        var box = menu.Place(id);
                        var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                        Assert.IsTrue(Math.Abs(left + side - box.X) < 8 && Math.Abs(right + side - box.Right) < 8 && Math.Abs(top + down - box.Y) < 8 && Math.Abs(bottom + down - box.Bottom) < 8,
                            page + " " + id + " on " + name + ": " + (box.X - side) + " " + (box.Right - side) + " " + (box.Y - down) + " " + (box.Bottom - down));
                    }
                    Apart(menu, page + " on " + name);
                }

                menu.Desk.Go(RoomPlaces.Room, QuestCalls.Giant);
                Look("open");
                Look("alone", "Kind/friends");
                Look("invite", "Invite");
                menu.Tap("Close");
                Pass(500);
                Look("units", "Units");
                menu.Tap("Close");
                Pass(500);
                var room = rooms.Mine!;
                var two = room.Sit(222_222);
                var three = room.Sit(333_333);
                room.Ready(three, true);
                room.Say(two, 12);
                room.Say(three, 0);
                Look("lobby", null, 500);
                Look("stickers", "Say/stickers", 300);
                room.Sit(444_444);
                Look("words", "Say/words", 600);
                room.Say(two, 15);
                Look("log", "Say/log");
                menu.Tap("Say/log");
                Pass(500);
                Look("remove", "Remove/1");
                menu.Tap("Close");
                Pass(500);
                foreach (var seat in room.Seats.Where(s => !s.IsPlayer).ToArray()) room.Ready(seat, true);
                Look("countdown", MenuFrame.Main, 700);
                Pass(3000);
                room.Steps(30 * 47);
                Look("fight");
                rooms.Offline = true;
                rooms.Cut();
                Look("line");
                rooms.Offline = false;
                Pass(9000);
                // With an old weapon and a polished one: each as itself (T-283).
                var win = Samples.Win(menu.Player);
                win.Loot!.Own = win.Loot.Own.Concat(new[] { "eq_worn_storm_glass", "eq_polished_warding_bell" }.Select(id => new DropThing { Kind = DropKind.Equipment, Id = id, Count = 1 })).ToArray();
                room.End(RoomOutcome.Won, win);
                Look("result");
                CollectionAssert.IsSubsetOf(new[] { "item_worn_storm_glass", "item_polished_warding_bell" }, menu.Pieces.Where(p => p.Id.StartsWith("Drop/", StringComparison.Ordinal)).Select(p => p.Picture));
                menu.Tap("Close");
                Pass(500);
                // Once more, and the clock ends it: with praise, people and the energy back that is as much as a defeat can say.
                room.Again();
                foreach (var seat in room.Seats.Where(s => !s.IsPlayer).ToArray()) room.Ready(seat, true);
                Pass(2000); // the button rests when its word has just become another one
                Assert.IsTrue(menu.Tap(MenuFrame.Main));
                Pass(3700);
                room.Steps(PaperMenu.Config.Combat.Battle.TimeLimitMs / 1000 * Sim.SimInfo.TicksPerSecond);
                rooms.Last = new LastRoomFight { Fight = room.Fight, Raid = QuestCalls.Giant, Outcome = RoomOutcome.Lost, EnergyBack = 15 };
                room.End(RoomOutcome.Lost, new RoomReward { Outcome = RoomOutcome.Lost, Praises = Samples.Praises(), First = new FirstBattleInfo { People = Samples.Win(menu.Player).First.People } });
                Look("time", null, ResultPopUp.AsksAfterMs + 500);
                Assert.AreEqual("Time is up", menu.Part("Box").Text);
                menu.Tap("Close");
                Pass(500);
                rooms.Close(RoomsErrorCodes.Barred);
                Look("kicked");
                menu.Tap(MenuFrame.Main);
                Pass(900);
                menu.Desk.Go(MenuFrame.Home);
                Pass(900);
                menu.Desk.Go(RoomPlaces.Join);
                Look("join-none");
                rooms.Open(QuestCalls.Giant, RoomKind.Guild, 555_555, 666_666);
                rooms.Friend(222_222);
                rooms.Friend(333_333);
                rooms.Friend(444_444, hosts: rooms.Open(QuestCalls.Giant, RoomKind.Friends, 444_444));
                Look("join", null, JoinPage.EveryMs + 100);
                Strangers();

                void Strangers()
                {
                    var line = rooms.Strangers;
                    menu.Desk.Go(MenuFrame.Home);
                    Pass(900);
                    menu.Desk.Go(RoomPlaces.Room, QuestCalls.Giant);
                    Pass(900);
                    Look("search", "Kind/anyone", 7600);
                    Look("offer", null, 13_000);
                    line.Cut();
                    rooms.Offline = true;
                    Look("search-line", null, 1500);
                    rooms.Offline = false;
                    Assert.IsTrue(menu.Tap(MenuFrame.Main));
                    Pass(21_000);
                    Assert.IsTrue(menu.Tap(MenuFrame.Main));
                    Look("group", null, 1700);
                    RoomPlaces.ShowFight = (_, __) => false; // he has left the view of the fight, and it leads back in
                    Pass(3000);
                    var group = rooms.Mine!;
                    group.Steps(30 * 83);
                    Look("borrowed");
                    RoomPlaces.ShowFight = null;
                    foreach (var (tag, unit) in new[] { (222_222, "u05"), (333_333, "u04"), (444_444, "u02") }) group.Sit(tag).Units[0].Unit = unit;
                    var win = Samples.Win(menu.Player);
                    win.Praises = Samples.Praises();
                    win.First.People = win.First.People.Append(new MetInfo { Id = Guid.NewGuid(), Tag = 444_444 }).ToArray();
                    group.End(RoomOutcome.Won, win);
                    Look("praise");
                    menu.Tap("Close");
                    Pass(500);
                    rooms.Close(RoomsErrorCodes.NoRoom);
                    Pass(900);
                    menu.Tap(MenuFrame.Main);
                    Look("once-more", null, 1200);
                    menu.Tap(MenuFrame.Main);
                    Pass(500);
                    rooms.Offline = true;
                    line.Find(222_222);
                    Pass(FakeStrangers.GatherMs + 500);
                    rooms.Offline = false;
                    Look("too-late", null, 9000);
                }
            }
        }

        /// <summary>
        /// No button lies on another one, so no tap goes to the wrong one: with the room that a finger gets around a small one. No word lies
        /// on its icon, and none is wider than its button. In Unity words are up to 6 of 100 wider than in the font (measured there, "Sticker").
        /// </summary>
        private static void Apart(PaperMenu menu, string where)
        {
            var layout = menu.Opened.Last();
            // Only the window for choosing units may call a card as the page behind it calls a seat (the arena uses that window too): one here and one there.
            bool IsPair(IGrouping<string, Piece> same) => menu.Desk.PopUp is UnitsPopUp && same.Count() == 2 && same.Key.StartsWith("Unit/", StringComparison.Ordinal)
                && layout.Elements.Count(e => e.Id == string.Join("/", same.Key.Split('/').Take(2))) == 1;
            CollectionAssert.IsEmpty(menu.Pieces.GroupBy(p => p.Id).Where(p => p.Count() > 1 && !IsPair(p)).Select(p => p.Key), "each part has a name of its own in " + where);
            var tap = menu.Look.Size(Parts.Tap);
            var buttons = layout.Elements.Where(e => e.Part.EndsWith("-button", StringComparison.Ordinal) || e.Part == "sticker" && e.Id.StartsWith("Phrase/", StringComparison.Ordinal)).Where(e => menu.Has(e.Id) && !e.Id.StartsWith("Remove/", StringComparison.Ordinal)).ToArray();
            for (var i = 0; i < buttons.Length; i++)
                for (var j = i + 1; j < buttons.Length; j++)
                {
                    var (a, b) = (menu.Place(buttons[i].Id).AtLeast(tap, tap), menu.Place(buttons[j].Id).AtLeast(tap, tap));
                    Assert.IsFalse(a.X < b.Right - 1 && b.X < a.Right - 1 && a.Y < b.Bottom - 1 && b.Y < a.Bottom - 1, buttons[i].Id + " and " + buttons[j].Id + " in " + where);
                }
            // The cross lies on the card of his seat, which takes a tap only below it. It lies on nothing else, and its room ends on the glass.
            foreach (var e in layout.Elements.Where(e => e.Id.StartsWith("Remove/", StringComparison.Ordinal)))
            {
                var at = e.HitNumbers!;
                Assert.GreaterOrEqual(layout.Elements.Single(o => o.Id == "Unit/" + e.Id.Substring(7)).HitNumbers![1], at[1] + at[3], e.Id + " and its card in " + where);
                Assert.IsTrue(at[2] >= tap && at[3] >= tap && at[0] >= 0 && at[0] + at[2] <= 1080, e.Id + " in " + where);
                foreach (var other in layout.Elements.Where(o => (o.Part.EndsWith("-button", StringComparison.Ordinal) || o.Part == "unit-card") && o.Id != "Unit/" + e.Id.Substring(7) && o.Id != e.Id && menu.Has(o.Id)))
                {
                    var (a, side) = (menu.Place(other.Id).AtLeast(tap, tap), menu.Place("Stage").X - 20);
                    var (cross, y) = (menu.Place(e.Id), menu.Place("Stage").Y - 166 + at[1]);
                    Assert.IsTrue(cross.Bottom > 0);
                    Assert.IsFalse(a.X < side + at[0] + at[2] - 1 && side + at[0] < a.Right - 1 && a.Y < y + at[3] - 1 && y < a.Bottom - 1, e.Id + " and " + other.Id + " in " + where);
                }
            }
            var pieces = menu.Pieces.ToLookup(p => p.Id);
            foreach (var e in layout.Elements.Where(e => e.Part == "icon-button" && e.Text != null))
            {
                if (!(pieces[e.Id + "/Label"].FirstOrDefault() is { } word) || !(pieces[e.Id + "/Icon"].FirstOrDefault() is { } icon)) continue;
                var role = menu.Look.Role(word.Role);
                Assert.LessOrEqual(Letters.Width(word.Text, role) * 1.06f, word.Box.Width, e.Id + " is wider than its button in " + where);
                Assert.LessOrEqual(icon.Box.Bottom, word.Box.MiddleY - .38f * role.Size, "the word of " + e.Id + " lies on its icon in " + where);
            }
            foreach (var sign in pieces.Where(p => p.Key.StartsWith("Sign/", StringComparison.Ordinal) && !p.Key.EndsWith("/Name", StringComparison.Ordinal)))
                if (pieces["Unit/" + sign.Key.Substring(5) + "/Band"].FirstOrDefault() is { } band)
                    Assert.LessOrEqual(sign.First().Box.Bottom, band.Box.Y, sign.Key + " in " + where);
        }
    }
}
