using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Config;
using Game.Contracts;
using Game.FirstSession;
using Game.FirstSession.Tests;
using Game.Impact;
using Game.Menu.Tests;
using Game.Quests;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using AutoMode = Game.Sim.AutoMode;
using Glass = Game.UiKit.Glass;
using Tier = Game.Config.Tier;

namespace Game.Client.Tests
{
    /// <summary>T-266, 7: in 1-1 to 1-3 Auto was on by itself and the lower third was bare, so there was nothing to do for half a minute each.</summary>
    public sealed class FirstFightsTests
    {
        private static readonly string[] Stages = { "s1_1", "s1_2", "s1_3" };

        /// <summary>As the free summon gives them, and about as strong as in the session. Nothing is worn, and nothing happens by itself.</summary>
        private static FightOrder Order(string stage, string team, AutoMode auto = AutoMode.Off) => new FightOrder(stage, team.Split(' ').Select((id, i) =>
        {
            var unit = PaperMenu.Config.Tables.UnitTable.FindById(id);
            long Of(long most) => (long)(most * .16);
            return new PlayerUnit
            {
                UnitId = id,
                Tier = Tier.Star5,
                UnitSlot = i,
                MaxHealth = Of(unit.Stats90.Hp),
                Attack = Of(unit.Stats90.Atk),
                Defense = Of(unit.Stats90.Def),
                Equipment = unit.Slots.Select(_ => (string?)null).ToArray(),
                Auto = new AutoSetup { Modes = Enumerable.Repeat(auto, AutoState.Slots).ToArray() },
            };
        }).ToArray(), 1);

        private static Overlay Over(Fight fight, Glass glass)
        {
            var words = new FightWords(PaperMenu.Words, PaperMenu.Config);
            var layout = ScreenLayout.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(PaperMenu.Repo, "client/Assets/Game/BattleOverlay/Resources/BattleOverlay/fight.layout.json")), words.Say);
            var overlay = new Overlay(fight, words, layout, KitFiles.Plain(), (t, r) => t.Length * 20, "Stage");
            overlay.Fit(glass, new FieldLayout(glass.Width, glass.Height, glass.Below, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            return overlay;
        }

        /// <summary>The whole way of the session: each of the three begins by hand, also Again on a result, and after them Auto is explained once and is on.</summary>
        [Test]
        public void AutoStartsOffAndIsExplainedAfterThem()
        {
            using var walk = new NewPlayerWalk(PaperMenu.Glasses[1].Glass, SessionStep.FirstStages);
            walk.All.Menu.Start();
            var explained = 0;
            var choice = new List<bool>();
            Assert.IsNull(walk.Stuck((_, id) =>
            {
                if (walk.All.Menu.Has("Head") && walk.All.Menu.Part("Head").Text == PaperMenu.Words.Text(FirstSession.TextIds.AutoTitle)) explained++;
                if (id == "the end of a fight") choice.Add(QuestPlaces.ChoiceOf(walk.All.Menu.Desk).Auto);
                return null;
            }));
            Assert.GreaterOrEqual(walk.All.Opened.Count, 3);
            foreach (var order in walk.All.Opened)
            {
                CollectionAssert.Contains(Stages, order.Stage);
                Assert.IsTrue(order.Party.All(p => p.Auto.Modes.Length == AutoState.Slots && p.Auto.Modes.All(m => m == AutoMode.Off)) /* none said would mean: as he set them up, and that is on */, order.Stage + " began by itself");
            }
            CollectionAssert.DoesNotContain(choice, true, "Again is by hand too");
            Assert.AreEqual(1, explained, "once");
            Assert.IsTrue(QuestPlaces.ChoiceOf(walk.All.Menu.Desk).Auto, "and from then on it is on");
            Assert.IsTrue(SessionPlaces.Memory.Mine().KnowsAuto);
        }

        /// <summary>Who plays wins all three. Who does nothing sees which card to tap, and is helped before he loses.</summary>
        [Test]
        public void ByHandNobodyIsLost([Values("plays", "does what the light says", "taps once in 14 s", "taps once in 8 s", "nothing")] string kind, [ValueSource(nameof(Stages))] string stage, [Values("u08 u05 u14 u07", "u07 u04 u10 u15", "u10 u14 u15 u05")] string team)
        {
            var fight = Order(stage, team).Start(PaperMenu.Config);
            var overlay = Over(fight, PaperMenu.Glasses[1].Glass);
            var hints = new FirstFightHints(overlay, PaperMenu.Words);
            // With the cut-ins, joined as the Battle scene joins them: each swipe holds the time at once, and its order waits for the end of that.
            var show = new ImpactShow(fight, PaperMenu.Config.Impact!, PaperMenu.Config.Combat.CutIn, new SeenCutIns(null, _ => { }), 0);
            var size = PaperMenu.Glasses[1].Glass;
            show.Fit(new FieldLayout(size.Width, size.Height, size.Below, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            overlay.Hands.Called += (column, level, isSoon) => show.Swipe(overlay.Hands.UnitOf(column), level, isSoon);
            overlay.Hands.Dropped += column => show.Drop(overlay.Hands.UnitOf(column));
            var (stood, at, swipes, every) = (0f, -1, 0, kind == "taps once in 14 s" ? 14 : kind == "taps once in 8 s" ? 8 : 0);
            Assert.IsFalse(overlay.IsAuto, "his own hands");
            var (seconds, first, lit) = (0f, float.NaN, 0);
            for (var i = 0; !fight.IsOver; i++)
            {
                Assert.Less(seconds, 120);
                fight.Pass(1f / 30);
                show.Draw(1f / 30);
                overlay.Draw(1f / 30);
                hints.Pass(1f / 30);
                seconds += 1f / 30;
                (stood, at) = (fight.State.Tick == at ? stood + 1f / 30 : 0, fight.State.Tick);
                Assert.Less(stood, 8, "the fight stands still, held by " + fight.Clock.Holds);
                if ((fight.Clock.Holds & Hold.CutIn) != 0)
                {
                    swipes++;
                    Assert.IsNull(hints.Layout(), "no light over a cut-in");
                }
                if (every > 0 && !overlay.IsAuto && i % (30 * every) == 30 * every - 1)
                {
                    var can = Enumerable.Range(0, 4).FirstOrDefault(c => overlay.Hands.RefusalOf(c, ActionSlot.Skill) == ActionRefusal.None);
                    overlay.Hands.Tapped(new TouchPlace(PlaceKind.Card, can));
                }
                if (hints.Layout() != null)
                {
                    if (float.IsNaN(first)) first = seconds;
                    lit++;
                    var layout = hints.Layout()!;
                    Assert.IsTrue(layout.Elements.All(e => e.HitNumbers == null), "the finger goes to the card");
                    Assert.AreEqual(!hints.IsArts, layout.Elements.Any(e => e.Id == "Tap"));
                    // The light and the plate lie on that very card, and not on the one beside it.
                    var (placing, card) = (new Placing(size, layout), overlay.Sheet.Groups.Single(g => g.Id == "Card " + (hints.Column + 1)).Box);
                    foreach (var e in layout.Elements.Where(e => e.Id is "Frame" or "Tap"))
                        Assert.AreEqual(card.MiddleX, placing.Rect(e).MiddleX, 6, $"{e.Id} lies beside card {hints.Column + 1}");
                    Assert.AreEqual(ActionRefusal.None, overlay.Hands.RefusalOf(hints.Column, hints.IsArts ? ActionSlot.Arts : ActionSlot.Skill), "it can be done");
                }
                // Not while a cut-in holds the time: each swipe then calls one more, and as long as he goes on the time stands. That is the swipe's own (T-258), and not what is asked here.
                if (kind == "plays" && i % 15 == 0 && (fight.Clock.Holds & Hold.CutIn) == 0)
                {
                    var column = i / 15 % 4;
                    if (Readiness.ArtsLevel(overlay.Mine[column].Unit) > 0) overlay.Hands.Flicked(column);
                    else overlay.Hands.Tapped(new TouchPlace(PlaceKind.Card, column));
                }
                if (kind == "does what the light says" && hints.Column >= 0 && i % 15 == 0)
                {
                    if (hints.IsArts) overlay.Hands.Flicked(hints.Column);
                    else overlay.Hands.Tapped(new TouchPlace(PlaceKind.Card, hints.Column));
                }
            }
            Assert.AreEqual(BattleOutcome.Victory, fight.State.Outcome);
            if (kind == "plays") Assert.AreEqual(0, lit, "whoever plays is not told how");
            else Assert.Less(first, 12, "the light comes soon");
            Assert.AreEqual(kind != "plays" && kind != "does what the light says", overlay.IsAuto, "whoever lets most of it go by is helped, and nobody else");
            if (kind == "plays") Assert.Greater(swipes, 0, "his Arts had their cut-ins");
        }

        /// <summary>The page that explains Auto shows his team, whole and on the glass, whoever is in it.</summary>
        [Test]
        public void TheTeamOnTheAutoPageIsWhole([Values(0, 1, 2)] int size, [Values("u04 u05 u07 u14", "u14 u08 u05 u07", "u15 u10 u04 u08", "u07 u07 u07 u07")] string four)
        {
            var glass = PaperMenu.Glasses[size].Glass;
            using var walk = new NewPlayerWalk(glass, SessionStep.FirstStages);
            var (all, units, isThere) = (walk.All, four.Split(' '), false);
            bool IsIt() => all.Menu.Has("Head") && all.Menu.Part("Head").Text == PaperMenu.Words.Text(FirstSession.TextIds.AutoTitle);
            all.Menu.Start();
            walk.Stuck((_, __) =>
            {
                if (isThere || !IsIt()) return null;
                isThere = true;
                var player = all.Menu.Player;
                player.Units.Clear();
                for (var i = 0; i < 4; i++) player.Units.Add(new UnitInfo { Id = 100 + i, Unit = units[i], Level = 1 });
                player.Teams.Clear();
                player.Teams.Add(new TeamInfo { Number = 1, Units = new long[] { 100, 101, 102, 103 } });
                all.Menu.ComeBack();
                all.Menu.Pass(1500);
                Assert.IsTrue(IsIt());
                TheyStand();
                return null;
            });
            Assert.IsTrue(isThere, "the page never came");

            void TheyStand()
            {
                for (var i = 0; i < 4; i++)
                {
                    var (box, one) = (all.Menu.Place("Member/" + (i + 1)), Stand.Of(units[i]));
                    var scale = box.Width / Stand.Wide;
                    Assert.IsTrue(box.X + (one.Left * scale) >= 0 && box.X + (one.Right * scale) <= glass.Width, units[i] + " is cut off");
                    Assert.Less(box.Y + (Stand.Sole * scale), all.Menu.Place("Panel").Y, units[i] + " stands behind the words");
                    Assert.Greater(box.Y + (one.Top * scale), all.Menu.Place("Head").Bottom, units[i] + " stands before the title");
                }
            }
        }

        /// <summary>A player who has been through the session, and a fight with others, get none of it.</summary>
        [Test]
        public void OnlyInHisFirstBattles()
        {
            var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hints-" + Guid.NewGuid().ToString("N"));
            try
            {
                var mine = new SessionMemory(folder, () => Guid.Empty, m => Assert.Fail(m)).Mine();
                var order = Order("s1_1", "u08 u05 u14 u07");
                Assert.IsTrue(FirstFightHints.IsFor(order, mine, Stages));
                Assert.IsFalse(FirstFightHints.IsFor(Order("s1_4", "u08 u05 u14 u07"), mine, Stages));
                mine.HasReadAuto();
                Assert.IsFalse(FirstFightHints.IsFor(order, mine, Stages));
                Assert.IsTrue(new SessionMemory(folder, () => Guid.Empty, m => Assert.Fail(m)).Mine().KnowsAuto, "also after the app was closed");
            }
            finally { if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true); }
        }

        /// <summary>Twelve places, and each of them either has an item or says what belongs there.</summary>
        [Test]
        public void NoPlaceIsBare([Values(0, 1, 2)] int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            var overlay = Over(Order("s1_1", "u08 u05 u14 u07").Start(PaperMenu.Config), glass);
            for (var i = 0; i < 12; i++)
            {
                Assert.IsNull(overlay.Items[i]);
                var (group, unit) = (overlay.Sheet.Groups.Single(g => g.Id == "Empty " + (i + 1)), overlay.Mine[i % 4].Id);
                var type = PaperMenu.Config.Tables.UnitTable.FindById(unit).Slots[i / 4].Type.ToString().ToLowerInvariant();
                Assert.AreEqual(PaperMenu.Words.Text("battle.place." + type), group["/Name"].Text);
                Assert.Less(group.Alpha, 1, "quiet");
                Assert.IsTrue(group.On && group.Box.X >= 0 && group.Box.Right <= glass.Width && group.Box.Bottom <= glass.Height, $"{i} on {name}");
                Assert.AreEqual(PlaceKind.None, overlay.Under(group.Box.MiddleX, group.Box.MiddleY).Kind, "no finger does anything with it");
            }
            // With an item there, no plate lies under it.
            var worn = Order("s1_1", "u08 u05 u14 u07");
            var slots = PaperMenu.Config.Tables.UnitTable.FindById("u08").Slots;
            var at = Enumerable.Range(0, 3).First(i => slots[i].Type is SlotType.Physical or SlotType.Magic);
            worn.Party[0].Equipment[at] = slots[at].Type == SlotType.Physical ? "eq_worn_clapper_spear" : "eq_worn_storm_glass";
            overlay = Over(worn.Start(PaperMenu.Config), glass);
            Assert.IsNotNull(overlay.Items[at * 4]);
            Assert.AreEqual(11, overlay.Sheet.Groups.Count(g => g.Id.StartsWith("Empty ")));
        }
    }
}
