using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using NUnit.Framework;

namespace Game.Home.Tests
{
    /// <summary>The missions as config/missions.json has them, and not those of the stand-in.</summary>
    public sealed class MissionsPageTests
    {
        private sealed class Elsewhere : MenuPage
        {
            public override IEnumerable<UiKit.Element> Parts() => Array.Empty<UiKit.Element>();
        }

        /// <summary>Where each of them is done. Null: it is done by playing, and there is no place for it.</summary>
        private static string? PlaceOf(MissionCount counts) => counts switch
        {
            MissionCount.Login => "LoginRewards",
            MissionCount.StageWon => "Quests",
            MissionCount.BossWon => "Quests",
            MissionCount.Summoned => "Summon",
            MissionCount.UnitGrown => "Units",
            MissionCount.ArenaPlayed => "Arena",
            MissionCount.CoopWon => "Join",
            MissionCount.ItemWorn => "Columns",
            MissionCount.ItemGrown => "Equip_enhance",
            _ => throw new ArgumentOutOfRangeException(nameof(counts), counts, "a new kind: say here where it is done"),
        };

        private static MenuPlace Place(string id, params string[] missions) => new MenuPlace(id, () => new Elsewhere()) { Missions = missions };

        /// <summary>The names that the features themselves give (QuestPlaces, SummonPlaces, UnitPlaces, MenuPagesPlaces). EveryMissionLeadsSomewhere walks with the real ones.</summary>
        private static PaperMenu Menu() => new PaperMenu(HomePlaces.All().Concat(new[] { Place("Quests", "stage_won", "story", "boss_won"), Place("Summon", "summoned"), Place("Units", "unit_grown"), Place("LoginRewards", "login"), Place("Columns", "item_worn"), Place("Equip_enhance", "item_grown") }).ToArray());

        [Test]
        public void TheShippedMissions()
        {
            var shipped = PaperMenu.Config.Daily!.Missions.Where(m => !m.Retired && m.Counts != null).ToArray();
            Assert.Greater(shipped.Length, 5);
            using var menu = Menu();
            menu.Player.Missions.Clear();
            foreach (var m in shipped) menu.Player.Missions.Add(FakePlayer.Mission(m.Id, (MissionRepeat)Enum.Parse(typeof(MissionRepeat), m.Period!.Value.ToString()), 0, m.Goal!.Value, ("gold", 500)));
            menu.Start();
            var said = new HashSet<string>();
            foreach (var m in shipped.OrderBy(PageOf))
            {
                if (said.Count == 0 || menu.Part("Title").Text != PaperMenu.Words.Text(PageOf(m) == "Starter" ? TextIds.Starter : TextIds.Missions))
                {
                    menu.Tap("Back");
                    menu.Pass(600);
                    menu.Tap(PageOf(m));
                    menu.Pass(600);
                }
                var text = menu.Part("Mission/" + m.Id).Text!;
                Assert.AreNotEqual(PaperMenu.Words.Text(TextIds.Mission), text, m.Id);
                StringAssert.Contains(Written.Number(m.Goal!.Value), text, m.Id);
                Assert.IsTrue(said.Add(text), m.Id + " says what another one says: " + text);
                Assert.AreEqual(PlaceOf(m.Counts!.Value) != null, menu.Has("Go/" + m.Id), m.Id);
            }
            foreach (var m in shipped)
            {
                if (!(PlaceOf(m.Counts!.Value) is { } place)) continue;
                using var one = Menu();
                one.Player.Missions.Clear();
                one.Player.Missions.Add(FakePlayer.Mission(m.Id, MissionRepeat.Daily, 0, m.Goal!.Value, ("gold", 500)));
                one.Start();
                one.Tap("Missions");
                one.Pass(600);
                Assert.IsTrue(one.Tap("Go/" + m.Id), m.Id);
                one.Pass(600);
                Assert.IsInstanceOf<Elsewhere>(one.Desk.Page, m.Id);
                Assert.AreEqual(place, MenuPlaces.ForMission(MissionsPage.Does(PaperMenu.Config, m.Id))!.Id, m.Id);
            }
        }

        private static string PageOf(Config.PlayerMission m) => m.Period!.Value.ToString() == "Once" && !MissionsPage.DaysOfPlay.Contains(m.Id) ? "Starter" : "Missions";

        /// <summary>
        /// Both pages showed the same five lines with the same rewards, and only one had "Claim all" (T-276). Each line stands on one page alone, both have the button, and it takes what its own page shows and nothing else.
        /// </summary>
        [Test]
        public void EachPageShowsItsOwn()
        {
            var shipped = PaperMenu.Config.Daily!.Missions.Where(m => !m.Retired && m.Counts != null).ToArray();
            using var menu = Menu();
            menu.Player.Missions.Clear();
            foreach (var m in shipped)
            {
                var one = FakePlayer.Mission(m.Id, (MissionRepeat)Enum.Parse(typeof(MissionRepeat), m.Period!.Value.ToString()), m.Goal!.Value, m.Goal!.Value, ("gold", 500));
                one.State = MissionProgress.Ready;
                menu.Player.Missions.Add(one);
            }
            menu.Start();
            string[] Rows() => menu.Ids.Where(i => i.StartsWith("Mission/", StringComparison.Ordinal)).Select(i => i.Substring("Mission/".Length)).OrderBy(i => i, StringComparer.Ordinal).ToArray();
            MissionProgress[] On(string page) => shipped.Where(m => PageOf(m) == page).Select(m => menu.Player.Missions.Single(one => one.Id == m.Id).State).Distinct().ToArray();
            foreach (var (page, other) in new[] { ("Missions", "Starter"), ("Starter", "Missions") })
            {
                Assert.AreEqual("!", menu.Part(page).Mark, "something waits here");
                menu.Tap(page);
                menu.Pass(600);
                CollectionAssert.AreEqual(shipped.Where(m => PageOf(m) == page).Select(m => m.Id).OrderBy(i => i, StringComparer.Ordinal), Rows());
                Assert.AreEqual(PaperMenu.Words.Text(TextIds.ClaimAll), menu.Part("Main").Text, page);
                var there = On(other);
                Assert.IsTrue(menu.Tap("Main"));
                menu.Pass(3000);
                CollectionAssert.AreEqual(new[] { MissionProgress.Claimed }, On(page));
                CollectionAssert.AreEqual(there, On(other), "the other page keeps its own");
                while (menu.Desk.PopUp != null)
                {
                    menu.Desk.Close(menu.Desk.PopUp);
                    menu.Pass(300);
                }
                menu.Tap("Back");
                menu.Pass(1000);
                if (page == "Missions") Assert.IsNull(menu.Part("Missions").Mark, "the steps do not count here");
            }
            // The steps are done and their page is gone: what was claimed there is kept with the others.
            Assert.IsFalse(menu.Has("Starter"));
            menu.Tap("Missions");
            menu.Pass(600);
            Assert.IsEmpty(Rows());
            menu.Tap("Turn");
            menu.Pass(300);
            Assert.AreEqual(shipped.Length, Rows().Length);
        }

        /// <summary>Each kind that the config can count has words, also those that no mission counts yet.</summary>
        [Test]
        public void EachKindHasWords()
        {
            foreach (MissionCount kind in Enum.GetValues(typeof(MissionCount))) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Mission + "." + MissionsPage.WordOf(kind)), kind.ToString());
        }
    }
}
