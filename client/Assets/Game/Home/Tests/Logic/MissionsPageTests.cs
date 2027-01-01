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
            menu.Tap("Missions");
            menu.Pass(600);
            var said = new HashSet<string>();
            foreach (var m in shipped)
            {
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

        /// <summary>Each kind that the config can count has words, also those that no mission counts yet.</summary>
        [Test]
        public void EachKindHasWords()
        {
            foreach (MissionCount kind in Enum.GetValues(typeof(MissionCount))) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Mission + "." + MissionsPage.WordOf(kind)), kind.ToString());
        }
    }
}
