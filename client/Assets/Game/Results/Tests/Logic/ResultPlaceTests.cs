using System;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Results.Tests
{
    /// <summary>Where things stand on the glass, against the measures of the recording: README.md.</summary>
    public sealed class ResultPlaceTests
    {
        /// <summary>Page, part, then left, right, top and bottom on a glass 1871 high without a rim, as in docs/REFERENCE_TOUR.md.</summary>
        private static readonly (string Page, string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Table =
        {
            ("one", "Head", 284, 796, 260, 344, false),
            ("one", "Gold/Strip", 150, 930, 1170, 1242, false),
            ("one", "Xp/Strip", 150, 930, 1270, 1342, false),
            ("one", "Rank", 216, 864, 1370, 1448, false),
            ("one", "Next", 700, 950, 1761, 1833, true),
            ("two", "Drop/0", 88, 256, 468, 636, false),
            ("two", "Drop/1", 272, 440, 468, 636, false),
            ("two", "Again", 44, 264, 1734, 1838, true),
            ("two", "Ok", 400, 686, 1734, 1838, true),
            ("two", "Details", 750, 1036, 1734, 1838, true),
            ("two", "Total/Band", 10, 1070, 1524, 1696, true),
            ("details", "Panel", 36, 1046, 250, 1566, false),
            ("details", "Tab/Dealt", 104, 304, 320, 428, false),
            ("details", "Tab/Break", 776, 976, 320, 428, false),
            ("details", "Unit 1/Face", 130, 298, 482, 650, false),
            ("details", "Unit 2/Face", 130, 298, 702, 870, false),
            ("details", "Unit 1/Bar", 322, 944, 606, 646, false),
            ("details", "Close", 376, 706, 1408, 1512, false),
        };

        /// <summary>Holds the places and writes the pieces for the preview, on a tall phone, a small one and a tablet.</summary>
        [Test]
        public void Places()
        {
            var open = QuestFight.Open;
            var (keeper, first) = (AfterTheFight.Keeper, MenuPlaces.First);
            try
            {
                foreach (var (name, glass) in PaperMenu.Glasses)
                {
                    Draw(name, glass, true);
                    Draw(name, glass, false);
                }
            }
            finally
            {
                MenuPlaces.First = first;
                QuestFight.Open = open;
                AfterTheFight.Keeper = keeper;
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/Results-one")));
        }

        private static void Draw(string name, Glass glass, bool wins)
        {
            using var menu = new PaperMenu(glass, Game.Quests.Tests.ScreenshotTests.Everything());
            var quests = new QuestCalls(menu.Player, PaperMenu.Config) { Health = wins ? 20_000 : 10 };
            var calls = new ResultCalls(menu.Player, quests, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            AfterTheFight.Keeper = new ResultKeeper(null, _ => { });
            MenuPlaces.First = AfterTheFight.First;
            FightOrder? order = null;
            QuestFight.Open = o =>
            {
                order = o;
                return true;
            };
            void Look(string page)
            {
                menu.WritePieces("Results-" + page, name);
                var side = (glass.Width - 1080) / 2;
                foreach (var (_, id, left, right, top, bottom, foot) in Table.Where(t => t.Page == page))
                {
                    var box = menu.Place(id);
                    var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                    Assert.IsTrue(Math.Abs(left + side - box.X) < 8 && Math.Abs(right + side - box.Right) < 8 && Math.Abs(top + down - box.Y) < 8 && Math.Abs(bottom + down - box.Bottom) < 8,
                        page + " " + id + " on " + name + ": " + (box.X - side) + " " + (box.Right - side) + " " + (box.Y - down) + " " + (box.Bottom - down));
                }
            }
            void Tap(string id, float wait = 1000)
            {
                Assert.IsTrue(menu.Tap(id), id + " on " + name);
                menu.Pass(wait);
            }
            menu.Start();
            Assert.IsTrue(menu.Desk.Go("Quests"));
            menu.Pass(1000);
            Tap("Stage/" + QuestCalls.Next);
            Tap(MenuFrame.Main);
            menu.Desk.End();
            if (wins)
            {
                calls.Own = Enumerable.Range(0, 7).Select(i => calls.Own[i % calls.Own.Length]).ToArray();
                calls.Also = reply =>
                {
                    reply.Sold = new Contracts.AutoSold { Items = new[] { new Contracts.AutoSoldLine { Count = 2 } }, Gold = 1500 };
                    reply.FreeAgain = true;
                };
            }
            if (!wins) calls.No = Contracts.ErrorCodes.Internal;
            ResultCalls.Play(PaperMenu.Config, order!, AfterTheFight.Ended);
            menu.ComeBack();
            menu.Pass(3000);
            if (!wins)
            {
                menu.Faults.Clear();
                Tap("Close");
                Look("waiting");
                calls.No = null;
                Tap("Send", 3000);
                Look("lost");
                return;
            }
            Look("one");
            Tap(EndPage.Anywhere, 350 + DropsPage.FirstMs + 240);
            Look("chests");
            menu.Pass(4000);
            Look("two");
            Tap("Details", 2000);
            Look("details");
        }
    }
}
