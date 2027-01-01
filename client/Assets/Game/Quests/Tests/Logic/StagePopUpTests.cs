using System.Linq;
using Game.Config;
using Game.Menu.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Quests.Tests
{
    /// <summary>T-246: a stage tells who waits there. Everything is held against the config, so a changed stage needs no change here.</summary>
    public sealed class StagePopUpTests
    {
        private PaperMenu _menu = null!;

        [SetUp]
        public void Open()
        {
            _menu = new PaperMenu(QuestPlaces.All().ToArray());
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Start();
            _menu.Desk.Go("Quests");
            _menu.Pass(900);
        }

        [TearDown]
        public void Close() => _menu.Dispose();

        private void Look(string stage)
        {
            Assert.IsTrue(_menu.Desk.Open(new StagePopUp(stage)));
            _menu.Pass(900);
        }

        [Test]
        public void WhoWaits()
        {
            Look("s2_4");
            CollectionAssert.AreEqual(new[] { "Drowned Hound", "Reef Shield", "Veiled Ghost" }, Enumerable.Range(0, 3).Select(i => _menu.Part("Wave/0/" + i + "/Name").Text));
            Assert.IsFalse(_menu.Has("Wave/0/0/Count"), "one is one: only several are counted");
            Assert.AreEqual("banner_c2_2", _menu.Part("Wave/2/Place").Art, "the last one stands where the stage is");
            Assert.AreEqual("foe_hound_water", _menu.Part("Wave/0/0/Face").Art, "as he stands in the fight (T-267), and no sign of his element");
            Assert.AreEqual("Drowned Crusader", _menu.Part("Wave/2/Chief").Text);
            Assert.IsFalse(_menu.Has("Wave/2/Boss"), "strong, and no boss");
            Assert.AreEqual(("Weak to", "Earth", "earth"), (_menu.Part("Weak/Word").Text, _menu.Part("Weak/0/Name").Text, _menu.Part("Weak/0").Icon));
            _menu.Tap("Close");
            _menu.Pass(900);

            // Three of a kind are one line.
            Look("d_evolve_dark_1");
            Assert.AreEqual(("Black Hound", "x3"), (_menu.Part("Wave/1/0/Name").Text, _menu.Part("Wave/1/0/Count").Text));
            Assert.IsFalse(_menu.Has("Wave/1/1/Name"));
            Assert.AreEqual("light", _menu.Part("Weak/0").Icon);
            _menu.Tap("Close");
            _menu.Pass(900);

            Look("s1_10");
            Assert.AreEqual("Gorvane the Gatebreaker", _menu.Part("Wave/2/Chief").Text);
            Assert.IsTrue(_menu.Has("Wave/2/Boss"));
            Assert.AreEqual("boss", _menu.Part("Wave/2/Face").Art, "as he stands in the fight");
            Assert.AreEqual("water", _menu.Part("Weak/0").Icon);
            _menu.Tap("Close");
            _menu.Pass(900);

            Look(QuestCalls.Giant);
            Assert.AreEqual("banner_giant_fire", _menu.Part("Wave/2/Place").Art);
            Assert.IsFalse(_menu.Has("Wave/2/Face"), "he is on that picture, and not there twice");
        }

        /// <summary>Nobody reads an id, everybody is counted, and the weakness is the one that the fight pays for.</summary>
        [Test]
        public void EveryStageOfTheConfig()
        {
            var desk = _menu.Desk;
            foreach (var stage in PaperMenu.Config.Tables.StageTable.All)
            {
                for (var wave = 0; wave < stage.Waves.Count; wave++)
                {
                    var foes = Foes.Of(desk, stage, wave);
                    Assert.AreEqual(stage.Waves[wave].Enemies.Count, foes.Sum(f => f.Count), stage.Id);
                    Assert.IsTrue(foes.All(f => PaperMenu.Words.HasName(f.NameId)), stage.Id + ": " + string.Join(" ", foes.Select(f => f.NameId)));
                }
                var hasBoss = stage.Waves.Last().Enemies.Any(e => e.Boss != null);
                Assert.AreEqual(hasBoss, Foes.ChiefOf(desk, stage)?.IsBoss == true, stage.Id);
                foreach (var weak in Foes.WeakTo(desk, stage))
                    Assert.IsTrue(PaperMenu.Config.Combat.Elements.Beats.Any(b => b.Attacker == weak && Foes.Of(desk, stage, stage.Waves.Count - 1).All(f => f.Element == b.Target)), stage.Id);
            }
        }

        /// <summary>Of every stage, on every glass: no name is cut.</summary>
        [Test]
        public void TheNamesHaveRoom()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, QuestPlaces.All().ToArray());
                _ = new QuestCalls(menu.Player, PaperMenu.Config);
                menu.Start();
                foreach (var stage in new[] { "s1_10", "s2_4", "s2_10", "s3_10", "h3_1", "d_evolve_light_1", QuestCalls.Giant })
                {
                    Assert.IsTrue(menu.Desk.Open(new StagePopUp(stage)));
                    menu.Pass(1200);
                    var words = menu.Pieces.Where(p => p.Kind == PieceKind.Word && (p.Id.StartsWith("Wave/", System.StringComparison.Ordinal) || p.Id.StartsWith("Weak/", System.StringComparison.Ordinal))).ToArray();
                    Assert.IsNotEmpty(words);
                    CollectionAssert.IsEmpty(words.Where(p => !Letters.Fit(p, menu.Look)).Select(p => name + " " + stage + " " + p.Id + " " + p.Text));
                    menu.Tap("Close");
                    menu.Pass(900);
                }
            }
        }
    }
}
