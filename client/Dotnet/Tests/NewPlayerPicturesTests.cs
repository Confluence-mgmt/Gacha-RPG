using System;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
using NUnit.Framework;
using Unlock = Game.Contracts.Unlock;

namespace Game.Client.Tests
{
    /// <summary>T-267: the pages that it changed, as a new player sees them, for the preview (UiKit/Preview~/preview.mjs): docs/pictures/T-267. And on every one of them: no word is cut. The plate of the title is the kit's (T-250): a long name of a stage runs a little into its slanted end.</summary>
    [NonParallelizable]
    public sealed class NewPlayerPicturesTests
    {
        /// <summary>900 x 1600 is the same glass as 1080 x 1920: the canvas has the width of 1080 on both (SceneFrame).</summary>
        internal static readonly (string Name, Glass Glass)[] Glasses =
        {
            ("1080x1920", new Glass(1080, 1920, 0, 0)), ("1080x2400", new Glass(1080, 2400, 90, 60)), ("tablet", new Glass(1440, 1920, 48, 24)),
        };

        private static void Write(PaperMenu menu, string page, string glass)
        {
            menu.WritePieces("T267-" + page, glass);
            CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Id != "Title/Title" && !UiKit.Tests.Letters.Fit(p, menu.Look)).Select(p => p.Id + " \"" + p.Text + "\""), page + " on " + glass);
        }

        [Test]
        public void Shop()
        {
            foreach (var (name, glass) in Glasses)
            {
                using var menu = NewPlayerShopTests.Menu(glass);
                Write(menu, "shop", name);
                menu.Tap("Offer/sh_tokens/tokens_break_stone");
                menu.Pass(1000);
                Write(menu, "shop-buy", name);
            }
        }

        [Test]
        public void Starter()
        {
            foreach (var (name, glass) in Glasses)
            {
                using var menu = StarterStepsTests.Menu(true, glass);
                Write(menu, "starter", name);
            }
        }

        private static (PaperMenu, QuestCalls) Early(Glass glass, string next)
        {
            var menu = new PaperMenu(glass, QuestPlaces.All().ToArray());
            var calls = new QuestCalls(menu.Player, PaperMenu.Config);
            calls.Events.Clear();
            var giants = menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.GiantBosses);
            (giants.Open, giants.Chapter) = (false, 1);
            foreach (var stage in menu.Player.Progress.Stages) stage.Won = string.CompareOrdinal(stage.Id, next) < 0;
            menu.Player.Energy.Points = 100;
            menu.Start();
            return (menu, calls);
        }

        [Test]
        public void Exploring()
        {
            foreach (var (name, glass) in Glasses)
            {
                var (menu, _) = Early(glass, "s1_4");
                using (menu)
                {
                    menu.Desk.Go("Exploring");
                    menu.Pass(1000);
                    Write(menu, "exploring", name);
                }
            }
        }

        /// <summary>1-4 ends with the knight, 1-5 with the captain, and the daily stage with three, of whom the first stands there.</summary>
        [Test]
        public void BeforeTheFight()
        {
            foreach (var (name, glass) in Glasses)
                foreach (var stage in new[] { "s1_4", "s1_5", "d_gear_1" })
                {
                    var (menu, _) = Early(glass, stage);
                    using (menu)
                    {
                        menu.Desk.Go(new PreparePage(stage));
                        menu.Pass(1000);
                        Write(menu, "prepare-" + stage, name);
                        menu.Tap("Look");
                        menu.Pass(1000);
                        Write(menu, "details-" + stage, name);
                    }
                }
        }

        [Test]
        public void RankUp()
        {
            foreach (var (name, glass) in Glasses)
            {
                using var menu = new PaperMenu(glass, HomePlaces.All());
                menu.Start();
                menu.Tap("Close");
                menu.Pass(1000);
                menu.Desk.Open(new Game.Results.RankUpPopUp(new RankEarned { Before = new RankProgress { Rank = 1 }, After = new RankProgress { Rank = 2 }, Energy = new EnergyInfo { Points = 23, Cap = 23 } }));
                menu.Pass(2000);
                Write(menu, "rank", name);
            }
        }
    }
}
