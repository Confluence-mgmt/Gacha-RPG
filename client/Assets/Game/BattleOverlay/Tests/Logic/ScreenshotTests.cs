using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>
    /// Where everything stands on the three kinds of glass, against docs/REFERENCE_TOUR.md, and the pieces for the pictures that are made
    /// without Unity: client/Build/pieces, drawn by UiKit/Preview~/preview.mjs.
    /// </summary>
    public sealed class ScreenshotTests
    {
        /// <summary>"The fight" in docs/REFERENCE_TOUR.md: from, to, across, down. The recording is 1080 x 1871.</summary>
        private const float TourHeight = 1871, Eye = 8;

        [Test]
        public void Battle()
        {
            for (var glass = 0; glass < 3; glass++)
            {
                var (name, size) = Desk.Glasses[glass];
                var desk = new Desk(Fights.Start(1), glass);
                desk.Until(() => desk.Overlay.Bosses[0].AreRulesShown);
                desk.Rest(1.5f); // the line of the way is gone, which stands where the ring belongs
                desk.Until(() => desk.Group("Next blow").On); // and the large word, which hangs there too (T-274)
                desk.Rest(.1f);
                var side = (size.Width - 1080) / 2;
                // What hangs at the top keeps its distance from the top, what stands at the bottom from the bottom.
                void Stands(string what, Box box, float x1, float x2, float y1, float y2, bool atTop = false)
                {
                    var down = atTop ? size.Above : size.Height - size.Below - TourHeight;
                    Assert.AreEqual(x1 + side, box.X, Eye, "{0} {1}: left", name, what);
                    Assert.AreEqual(x2 + side, box.Right, Eye, "{0} {1}: right", name, what);
                    Assert.AreEqual(y1 + down, box.Y, Eye, "{0} {1}: top", name, what);
                    Assert.AreEqual(y2 + down, box.Bottom, Eye, "{0} {1}: bottom", name, what);
                }
                Box All(params string[] ids) => ids.Select(desk.BoxOf).Aggregate(Around);
                Stands("Menu", desk.BoxOf("Menu"), 883, 1077, 16, 116, true);
                Stands("ring", desk.BoxOf("Next blow"), 485, 595, 170, 280, true);
                Stands("cards", All("Card 1", "Card 4"), 3, 1077, 1104, 1372);
                Stands("items", All("Item 1", "Item 12"), 10, 1070, 1382, 1821);
                Stands("Auto", desk.BoxOf("Auto"), 902, 1068, 917, 989);
                var boss = desk.Group("Boss");
                Stands("life", boss["/Life"].Box, 135, 1035, 994, 1024);
                Stands("element", boss["/Element"].Box, 28, 128, 962, 1062);
                Assert.AreEqual(271, desk.BoxOf("Card 2").X - desk.BoxOf("Card 1").X, 1, "one card to the next");
                Assert.AreEqual(238, desk.BoxOf("Item 5").Width);
                Assert.AreEqual(132, desk.BoxOf("Item 5").Height);

                // Nothing overlaps, nothing is cut off, also while the cards are lifted and every sign is lit.
                foreach (var state in new[] { "boss", "full", "dead" })
                {
                    if (state == "full") foreach (var unit in desk.Fight.State.Units.Take(4)) unit.Gauge.Milli = unit.Gauge.MaxMilli;
                    if (state == "dead") foreach (var unit in desk.Fight.State.Units.Take(4)) (unit.Health, unit.Alive) = (0, false);
                    for (var i = 0; i < 60; i++) desk.Overlay.Draw(Fights.Picture);
                    var pieces = desk.Overlay.Sheet.Pieces().ToArray();
                    foreach (var p in pieces.Where(p => p.Counts != "art" && !p.Id.StartsWith("Hits/") && !p.Id.StartsWith("Used ")))
                        Assert.IsTrue(size.Safe.Grown(1).Holds(p.Box.X, p.Box.Y) && size.Safe.Grown(1).Holds(p.Box.Right, p.Box.Bottom), "{0} {1}: {2} is cut off at {3}", name, state, p.Id, p.Box);
                    var solid = desk.Overlay.Sheet.Groups.Where(g => g.On && (g.Id.StartsWith("Card") || g.Id.StartsWith("Item") || g.Id == "Boss" || g.Id == "Auto" || g.Id == "Menu" || g.Id == "Speed" || g.Id == "Rules" || g.Id == "Next blow"))
                        .Select(g => (g.Id, Pieces: pieces.Where(p => (p.Id.StartsWith(g.Id + "/") || p.Id == g.Id) && !IsLight(p)).ToArray())).ToArray(); // piece by piece: Auto stands in the corner over the end of the health bar
                    Assert.AreEqual(4 + 12 + 6, solid.Length, name + " " + state);
                    for (var i = 0; i < solid.Length; i++)
                        for (var k = i + 1; k < solid.Length; k++)
                            foreach (var a in solid[i].Pieces)
                                foreach (var b in solid[k].Pieces)
                                    Assert.IsNull(a.Box.Within(b.Box.Grown(-.5f)), "{0} {1}: {2} lies on {3}", name, state, a.Id, b.Id);
                }
                foreach (var word in desk.Overlay.Sheet.Pieces().Where(p => p.Kind == PieceKind.Word && !p.Lines))
                    Assert.LessOrEqual(Desk.Width(word.Text, word.Role), word.Box.Width + 1, "{0}: '{1}' of {2} is too long for its place", name, word.Text, word.Id);

                // A finger finds everything, and between the cards there is no gap.
                desk = new Desk(Fights.Start(1), glass);
                for (var column = 0; column < 4; column++)
                {
                    var card = desk.BoxOf("Card " + (column + 1));
                    Assert.AreEqual(new TouchPlace(PlaceKind.Card, column), desk.Overlay.Under(card.X + 4, card.Bottom - 4));
                    Assert.AreEqual(new TouchPlace(PlaceKind.Card, column), desk.Overlay.Under(card.Right - 4, card.Y + 4));
                    for (var row = 0; row < 3; row++)
                    {
                        var item = desk.BoxOf("Item " + (row * 4 + column + 1));
                        Assert.AreEqual(new TouchPlace(PlaceKind.Item, column, row), desk.Overlay.Under(item.X + 3, item.Y + 3));
                        Assert.AreEqual(new TouchPlace(PlaceKind.Item, column, row), desk.Overlay.Under(item.Right - 3, item.Bottom - 3));
                    }
                }
                foreach (var (id, button) in new[] { ("Auto", FightButton.Auto), ("Speed", FightButton.Speed), ("Menu", FightButton.Menu) })
                    Assert.AreEqual(new TouchPlace(PlaceKind.Button, 0, (int)button), desk.Overlay.Under(desk.BoxOf(id).MiddleX, desk.BoxOf(id).MiddleY), id);
                Assert.AreEqual(PlaceKind.None, desk.Overlay.Under(size.Width / 2, size.Height * .3f).Kind);
            }
        }

        [Test]
        public void EveryItemHasRoomForItsName()
        {
            var words = new FightWords(Fights.Texts(), Fights.Config);
            foreach (var item in Fights.Config.Tables.EquipmentTable.All)
            {
                var full = words.Table.Name("item." + item.Id);
                var name = ItemPanel.Short(full, t => Desk.Width(t, "small"), 222);
                Assert.LessOrEqual(Desk.Width(name, "small"), 222, item.Id);
                StringAssert.EndsWith(name, full);
                if (Desk.Width(full, "small") <= 222) Assert.AreEqual(full, name);
            }
            foreach (var enemy in Fights.Config.Tables.EnemyTable.All) Assert.LessOrEqual(Desk.Width(words.NameOf(enemy.Id), "label"), 355, enemy.Id); // up to its signs, which begin at 497
            // Over a head and in the strip: every enemy that has a name, also one that no fight has yet.
            var enemies = WordFiles.In(Fights.InRepo("")).SelectMany(file => JObject.Parse(File.ReadAllText(Fights.InRepo(file))).Properties()).Select(p => p.Name).Where(id => id.StartsWith("enemy.", StringComparison.Ordinal)).Select(id => id.Substring(6)).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "en_bell_warden", "en_ember_hound", "en_tide_cantor" }, enemies);
            foreach (var enemy in enemies)
            {
                Assert.LessOrEqual(Desk.Width(words.NameOf(enemy), "label"), 355, enemy);
                StringAssert.StartsWith(words.ShortNameOf(enemy), words.NameOf(enemy));
            }
            Assert.AreEqual(("Gorvane", "Harrec", "Saint Maelis", "War Hound"), (words.ShortNameOf("en_bell_warden_l15"), words.ShortNameOf("en_root_regent_l60"), words.ShortNameOf("en_tide_cantor_l35"), words.ShortNameOf("en_ember_hound")));
            foreach (var stage in Fights.Config.Tables.StageTable.All) Assert.LessOrEqual(Desk.Width(words.NameOfStage(stage.Id), "label"), 903, stage.Id);
            foreach (var stage in Fights.Config.Tables.StageTable.All) Assert.LessOrEqual(Desk.Width(words.NameOfStage(stage.Id), "title"), 920, stage.Id);
        }

        /// <summary>What really stands over a head in a fight with a boss, for every enemy that has a name: the short name, in the place that the plate has for it.</summary>
        [Test]
        public void EveryNameOverAHeadIsShortAndHasRoom()
        {
            var names = JObject.Parse(File.ReadAllText(Fights.InRepo("strings/names.en.json"))).Properties().Where(p => p.Name.StartsWith("enemy.en_", StringComparison.Ordinal)).ToDictionary(p => p.Name.Substring(6), p => (string)p.Value!);
            Assert.AreEqual(("Gorvane the Gatebreaker", "Harrec, the Rooted King"), (names["en_bell_warden"], names["en_root_regent"]));
            var order = Fights.Start(1);
            var left = new Queue<string>(names.Keys.OrderBy(id => id, StringComparer.Ordinal));
            while (left.Count > 0)
            {
                var ids = order.Figures.Select(f => f.IsEnemy && left.Count > 0 ? left.Dequeue() : f.Id).ToArray();
                var desk = new Desk(new Fight(order.Rules, order.Setup, 1, ids, Fights.Config.Combat.Auto.SoloSpeeds));
                Assert.AreEqual(1, desk.Overlay.Bosses.Count);
                foreach (var tag in desk.Overlay.Tags.Where(t => names.ContainsKey(t.Figure.Id)))
                {
                    var (id, name) = (tag.Figure.Id, tag.Group["/Name"]);
                    Assert.AreEqual(id == "en_bell_warden" ? "Gorvane" : id == "en_root_regent" ? "Harrec" : names[id], name.Text, id);
                    Assert.LessOrEqual(Desk.Width(name.Text, name.Role), name.Box.Width, id);
                    Assert.LessOrEqual(name.Box.Right, tag.Group.Box.Right, id);
                    names.Remove(id);
                }
            }
            var words = new FightWords(Fights.Texts(), Fights.Config);
            Assert.IsTrue(names.Keys.All(words.IsGiant), "only a giant has no plate: " + string.Join(" ", names.Keys));
        }

        /// <summary>What Unity draws for people shows what its name says, also after the glass got its size when the scene stood already.</summary>
        [Test]
        public void ThePicturesShowSomething()
        {
            Desk Start(bool loses = false) => new Desk(OverlayPictures.Order(Fights.Config, loses).Start(Fights.Config));
            var desk = Start();
            OverlayPictures.Play(desk.Overlay, OverlayPictures.Ready);
            var time = desk.Fight.Clock.Time;
            desk.Rest(1);
            Assert.AreEqual(time, desk.Fight.Clock.Time, "it stands still for the picture");
            foreach (var pose in new Action<Overlay>[] { OverlayPictures.Read, OverlayPictures.Drag })
            {
                desk = Start();
                OverlayPictures.Play(desk.Overlay, OverlayPictures.Begun);
                pose(desk.Overlay);
                desk.Overlay.Fit(desk.Glass, desk.Field);
                pose(desk.Overlay);
                Assert.AreEqual(pose == OverlayPictures.Read, desk.Overlay.Sheet.Groups.Any(g => g.Id == "Reading"));
                Assert.AreEqual(pose == OverlayPictures.Drag, desk.Group("Hand").On && Enumerable.Range(1, 4).Any(i => desk.Group("Column " + i).On));
            }
            desk = Start();
            OverlayPictures.Play(desk.Overlay, OverlayPictures.Ended);
            Assert.AreEqual(BattleOutcome.Victory, desk.Overlay.End.Outcome);
            desk = Start(true);
            desk.Overlay.End.MayContinue = true;
            OverlayPictures.Play(desk.Overlay, OverlayPictures.Ended);
            Assert.AreEqual(EndPhase.Offer, desk.Overlay.End.Phase);
        }

        /// <summary>The moments that tell the most, each on every glass, written down for the preview.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            for (var glass = 0; glass < 3; glass++)
            {
                var i = glass;
                Write("fight-boss", i, d => { d.Until(() => d.Overlay.Bosses[0].AreRulesShown); d.Rest(4); }, lasts: true);
                Write("fight-first", i, d => d.Rest(1.4f));
                Write("fight-opening", i, d => d.Rest(.7f), false);
                Write("fight-way", i, d => { d.Until(() => d.Fight.Moment.Kind == MomentKind.Between); d.Rest(1.55f); });
                foreach (var (name, seconds) in new[] { ("fight-loot-lies", .9f), ("fight-loot", 1.75f) })
                    Write(name, i, d =>
                    {
                        d.Until(() => d.Overlay.End.Phase == EndPhase.Standing);
                        d.Rest(.4f);
                        d.Overlay.Give(new LootGiven(3, 50, 12_800));
                        d.Rest(seconds);
                    });
                Write("fight-last", i, d => { d.Until(() => d.Group("Last/1").On); d.Rest(1); });
                Write("fight-ready", i, d =>
                {
                    d.Until(() => d.Overlay.Bosses[0].IsShown);
                    d.Rest(8);
                    var units = d.Fight.State.Units;
                    for (var u = 0; u < 4; u++) units[u].Gauge.Milli = Math.Min(units[u].Gauge.MaxMilli, 130_000 + 85_000 * u);
                    units[2].Health = units[2].MaxHealth / 6;
                    d.Rest(.5f);
                }, lasts: true);
                Write("fight-signs", i, Signs, fight: Fights.WithAState());
                for (var links = 1; links <= 3; links += 2) Write("fight-chain-" + (links + 1), i, d => Chain(d, links), fight: ChainTests.Together(players: 2, health: 6000), player: 1);
                Write("fight-chain-crowd", i, d => Chain(d, 2), fight: ChainTests.Together(isWhole: true, hitsAt: new[] { 5, 5, 5, 5 }), player: 1);
                Write("fight-drag", i, d =>
                {
                    d.Rest(1);
                    var item = d.BoxOf("Item 1");
                    d.Overlay.Gestures.Down(1, item.MiddleX, item.MiddleY);
                    d.Overlay.Gestures.Move(1, d.BoxOf("Card 3").MiddleX, d.BoxOf("Card 3").MiddleY);
                    d.Rest(.3f);
                });
                Write("fight-read", i, d =>
                {
                    d.Rest(1);
                    d.Overlay.Gestures.Down(1, d.BoxOf("Item 5").MiddleX, d.BoxOf("Item 5").MiddleY);
                    d.Rest(1);
                });
                Write("fight-read-long", i, d => Read(d, "Item 5"), fight: WithLongTexts());
                Write("fight-read-unit", i, d => { LoadUp(d); Read(d, "Card 1"); }, fight: Fights.WithAState());
                Write("fight-won", i, d => { d.Until(() => d.Overlay.End.Phase == EndPhase.Word); d.Rest(1.1f); });
                Write("fight-results", i, d => d.Until(() => d.Overlay.End.Phase == EndPhase.Results), true, d => new Pages(d.Overlay, "The Fire Giant", 5) { IsStill = true }.Results(d.Page("results")));
                Write("fight-paused", i, d => d.Rest(20), true, d => new Pages(d.Overlay, "The Fire Giant", 5) { IsStill = true }.Paused(d.Page("paused")));
                Write("fight-offer", i, d => { d.Overlay.End.MayContinue = true; d.Until(() => d.Overlay.End.Phase == EndPhase.Offer); }, true, d => new Pages(d.Overlay, "The Fire Giant", 5).Offer(d.Page("offer")), true);
            }
        }

        /// <summary>Two players, each with two heroes, call one Arts after the other.</summary>
        private static void Chain(Desk d, int links)
        {
            var it = new ChainTests.Chained(d);
            d.Rest(1);
            for (var i = 0; i <= links; i++)
            {
                it.Taps(i % 4);
                d.Until(() => it.Hits.Count > i);
                d.Rest(.6f);
            }
        }

        /// <summary>The longest things that an item can say, four of them, and a blow.</summary>
        private static Fight WithLongTexts()
        {
            EffectCondition If(ConditionKind kind) => new EffectCondition { Kind = kind, StatusKind = StatusKind.Paralysis, Level = 1, ShareBp = 5001 };
            var most = new EffectConfig
            {
                Kind = EffectKind.StatBuff,
                StatKind = StatKind.HealByDamage,
                Target = EffectTarget.LowestHealthAlly,
                RateBp = 1250,
                MostAtHealthBp = 3000,
                ChanceBp = 7500,
                DurationTicks = 450,
                CanStack = true,
                MaxStacks = 3,
                OnlyElement = Sim.Element.Earth,
                OnlyRace = Race.Spirit,
                OnlyIf = If(ConditionKind.EnemyHasStatus),
            };
            return Fights.Start(1, s => Fights.WithUnit(s, 0, u => u with
            {
                Actions = u.Actions.Select(a => a.Slot != ActionSlot.Equip2 ? a : a with
                {
                    Hits = new[] { new HitConfig { RateBp = 900_000, BreakDamage = 1500 } },
                    Bonuses = new[] { new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.CriticalRate, Target = EffectTarget.Self, RateBp = 10_000, OnlyIf = If(ConditionKind.EnemyHealthUnder) } },
                    Effects = new[]
                    {
                        most,
                        new EffectConfig { Kind = EffectKind.Heal, Basis = AmountBasis.TargetMaxHealth, RateBp = 150, DurationTicks = 240, Target = EffectTarget.AllAllies, OnlyIf = If(ConditionKind.OwnHealthUnder) },
                        new EffectConfig { Kind = EffectKind.GaugePerSecond, Amount = 1500, GaugeCategory = GaugeCategory.Hp50, DurationTicks = 600, Target = EffectTarget.OtherAllies },
                    },
                }).ToArray(),
            }), r => r with { Status = r.Status with { HealByDamageMaxBp = 500 } });
        }

        private static void Read(Desk d, string id)
        {
            d.Rest(1);
            d.Overlay.Gestures.Down(1, d.BoxOf(id).MiddleX, d.BoxOf(id).MiddleY);
            d.Rest(1);
        }

        /// <summary>More on one hero than a page can hold, and on the boss too.</summary>
        private static void LoadUp(Desk d)
        {
            d.Until(() => d.Overlay.Bosses[0].IsShown);
            d.TakeAllAway();
            foreach (var unit in new[] { d.Fight.State.Units[0], d.Fight.Figures.Single(f => f.IsGiant).Unit })
            {
                foreach (var status in new[] { StatusKind.Freeze, StatusKind.Seal, StatusKind.Burn, StatusKind.Bleed }) d.Give(unit, unit, new EffectConfig { Kind = EffectKind.Ailment, StatusKind = status, Level = 1, DurationTicks = 600 });
                for (var i = 0; i < 44; i++) d.Give(unit, unit, new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.CriticalResist, RateBp = 1500, DurationTicks = 600, CanStack = true });
                for (var i = 0; i < 12; i++) d.Give(unit, unit, new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.DefenseDown, RateBp = 1500, DurationTicks = 600, CanStack = true });
            }
        }

        /// <summary>The page of an item speaks of this fight: where heals are worth less, as in the Arena, it says so. And a hero on whom nothing works has a page that says that.</summary>
        [Test]
        public void ThePageKnowsItsFight()
        {
            var heal = new EffectConfig { Kind = EffectKind.Heal, Basis = AmountBasis.TargetMaxHealth, RateBp = 2500, Target = EffectTarget.AllAllies };
            foreach (var (left, says) in new[] { (SimInfo.FullBp, "25%"), (8000, "20%") })
            {
                var desk = new Desk(Fights.Start(1, s => Fights.WithUnit(s, 0, u => u with { Actions = u.Actions.Select(a => a.Slot != ActionSlot.Equip2 ? a : a with { Hits = Array.Empty<HitConfig>(), Effects = new[] { heal } }).ToArray() }),
                    r => r with { Status = r.Status with { HealingBp = left } }));
                Read(desk, "Item 5");
                StringAssert.StartsWith("Healing of " + says + " of their full health for all allies\n", desk.Group("Reading")["/Words"].Text);
            }
            var empty = new Desk(Fights.WithAState());
            empty.TakeAllAway();
            Read(empty, "Card 1");
            Assert.AreEqual("Nothing works on this unit now.", empty.Group("Reading")["/Words"].Text);
        }

        /// <summary>T-180: whatever an item or a card has to say stands wholly on its page, on each glass, and the page wholly on the glass and over the cards. What has no room is counted.</summary>
        [Test]
        public void EveryTextOfAnItemHasRoom()
        {
            for (var glass = 0; glass < 3; glass++)
            {
                void Fits(Desk desk, string id, string start, string end)
                {
                    Read(desk, id);
                    var (page, size) = (desk.Group("Reading"), desk.Glass);
                    var words = page["/Words"];
                    var lines = Wrap.Lines(words.Text, words.Box.Width, t => Desk.Width(t, words.Role));
                    StringAssert.StartsWith(start, words.Text);
                    StringAssert.EndsWith(end, words.Text);
                    Assert.LessOrEqual(lines.Count * Desk.Look.Role(words.Role).Size * Wrap.Lead, words.Box.Height + .5f, "{0}: {1} lines", Desk.Glasses[glass].Name, lines.Count);
                    foreach (var line in lines) Assert.LessOrEqual(Desk.Width(line, words.Role), words.Box.Width, line);
                    Assert.IsTrue(page.Box.Y >= size.Above && page.Box.Bottom <= desk.Field.FieldHeight + 1, "{0}: {1}", Desk.Glasses[glass].Name, page.Box);
                    Assert.IsTrue(page.Box.Holds(words.Box.X, words.Box.Y) && page.Box.Holds(words.Box.Right, words.Box.Bottom));
                }
                Fits(new Desk(WithLongTexts(), glass), "Item 5", "9,000% physical damage", " s");
                var loaded = new Desk(Fights.WithAState(), glass);
                LoadUp(loaded);
                Fits(loaded, "Card 1", "Freeze, ", " more");
                var text = loaded.Group("Reading")["/Words"].Text.Split('\n');
                Assert.AreEqual(4 + 44 + 12, text.Length - 1 + int.Parse(text[^1].Split(' ')[1]), "all of them");
            }
        }

        /// <summary>Every sign once, and a boss with three wounds. The first hero takes the hits, the second is in his state.</summary>
        private static void Signs(Desk d)
        {
            d.Until(() => d.Overlay.Bosses[0].IsShown);
            d.Rest(1);
            d.TakeAllAway();
            var units = d.Fight.State.Units;
            var boss = d.Fight.Figures.Single(f => f.IsGiant).Unit;
            void Stat(UnitState to, StatKind stat) => d.Give(to, to, new EffectConfig { Kind = EffectKind.StatBuff, StatKind = stat, RateBp = 1500, DurationTicks = 300, CanStack = true, MaxStacks = 2 });
            void Ails(UnitState to, StatusKind status) => d.Give(units[0], to, new EffectConfig { Kind = EffectKind.Ailment, StatusKind = status, Level = 1, DurationTicks = status == StatusKind.Bleed ? 0 : 150 });
            d.Give(units[0], units[0], new EffectConfig { Kind = EffectKind.Barrier, Amount = 3000, DurationTicks = 300 });
            units[0].Status.Running[0].Left = 1800;
            foreach (var ally in new[] { units[1], units[2] }) d.Give(units[0], ally, new EffectConfig { Kind = EffectKind.Cover, DurationTicks = 300 });
            Stat(units[0], StatKind.DefenseUp);
            (units[1].Stance.Stage, units[1].Stance.Until) = (2, d.Fight.State.Tick + 380);
            foreach (var stat in new[] { StatKind.ItemSpeedUp, StatKind.AttackUp, StatKind.DamageUp, StatKind.CriticalRate }) Stat(units[1], stat);
            d.Give(units[2], units[2], new EffectConfig { Kind = EffectKind.Heal, Amount = 1, DurationTicks = 300 });
            foreach (var status in new[] { StatusKind.Bleed, StatusKind.Burn, StatusKind.Freeze, StatusKind.Seal }) Ails(units[3], status);
            foreach (var stat in new[] { StatKind.AttackDown, StatKind.MagicResistDown, StatKind.AttackUp }) Stat(units[3], stat);
            for (var i = 0; i < 3; i++) Ails(boss, StatusKind.Bleed);
            Ails(boss, StatusKind.Burn);
            foreach (var stat in new[] { StatKind.FireResistDown, StatKind.FireResistDown, StatKind.DefenseDown }) Stat(boss, stat);
        }

        /// <summary>Unity is not there: the field and the figures are the kit's own sample pictures, at the places that BattleView says.</summary>
        private static void Write(string screen, int glass, Action<Desk> play, bool skipsOpening = true, Func<Desk, ScreenLayout>? page = null, bool loses = false, bool isAlone = false, bool lasts = false, Fight? fight = null, int player = 0)
        {
            fight ??= Fights.Start(1, s => !loses ? Fights.WithADraughtForOne(lasts ? Fights.WithALastingBoss(s) : s) : s with { Players = s.Players.Select(p => p with { Unit = p.Unit with { MaxHealth = 60, Attack = 1 } }).ToArray() });
            if (!skipsOpening) fight = FightOrder.Test(Fights.Config, 1).Start(Fights.Config);
            var desk = new Desk(fight, glass, player);
            play(desk);
            var size = desk.Glass;
            var pieces = Painted(desk);
            var drawn = desk.Overlay.Sheet.Pieces().ToList();
            if (page != null)
            {
                // Once over the fight, for the eye, and once without its words, for tools/ui.
                if (!isAlone) Write(screen + "-alone", glass, play, skipsOpening, page, loses, true);
                else while (pieces.Count > 1) pieces.RemoveAt(1);
                var layout = page(desk);
                var more = Composer.Pieces(layout, new Placing(size, layout), Desk.Look).ToArray();
                foreach (var p in more) pieces.Add(Json(p, 1, 0));
                drawn = more.ToList(); // the checks look at the page that lies on top
            }
            var file = Path.Combine(Fights.InRepo("client"), "Build/pieces", Look.Plain, screen, Desk.Glasses[glass].Name + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, new JObject { ["pieces"] = pieces, ["layout"] = JObject.Parse(CaptureFile.Write(drawn, Desk.Look, size, _ => new Box[0], null, null)) }.ToString(Formatting.None));
        }

        /// <summary>The field with its figures, and all that lies over it now.</summary>
        private static JArray Painted(Desk desk)
        {
            var (fight, size) = (desk.Fight, desk.Glass);
            var pieces = new JArray { Json(new Piece("Place", PieceKind.Picture, new Box(0, 0, size.Width, desk.Field.FieldHeight + 20)) { Picture = "place_field", Cover = true }, 1, 0) };
            var kinds = 0;
            foreach (var figure in fight.Figures.OrderBy(f => fight.Place(desk.Field, f).FeetY))
            {
                var seen = figure.OpacityAt(fight.Clock.Time);
                if (seen <= 0) continue;
                var place = fight.Place(desk.Field, figure);
                var picture = figure.IsGiant ? "boss" : "fighter" + (figure.IsEnemy ? "" : new[] { "", "2", "3", "4" }[figure.Unit.Index % 4]);
                var wide = figure.IsGiant ? place.Height : place.Height * 200 / 240;
                pieces.Add(Json(new Piece("Figure " + ++kinds, PieceKind.Picture, new Box(place.X - wide / 2, place.HeadY, wide, place.Height)) { Picture = picture, Tint = figure.IsEnemy && !figure.IsGiant ? "faded" : "" }, seen, 0));
            }
            var k = 0;
            // What is turned is turned round the middle of its group, and the painter turns each piece round its own.
            var turned = desk.Overlay.Sheet.Groups.Where(g => g.On && g.Turn != 0).SelectMany(g => g.Marks.Select(m => (m.Id, Group: g))).ToDictionary(m => m.Id, m => m.Group);
            foreach (var (piece, alpha, dark, scale) in desk.Overlay.Sheet.Painted())
            {
                var json = Json(piece, alpha, dark, scale);
                if (turned.TryGetValue(piece.Id, out var group))
                {
                    float x = group.Box.MiddleX + group.X, y = group.Box.MiddleY + group.Y, dx = piece.Box.MiddleX - x, dy = piece.Box.MiddleY - y;
                    var (sin, cos) = (Math.Sin(-group.Turn * Math.PI / 180), Math.Cos(-group.Turn * Math.PI / 180));
                    json["box"] = new JArray(x + (dx * cos) - (dy * sin) - (piece.Box.Width / 2), y + (dx * sin) + (dy * cos) - (piece.Box.Height / 2), piece.Box.Width, piece.Box.Height);
                    json["turn"] = -group.Turn;
                }
                pieces.Add(json);
                k++;
            }
            Assert.AreEqual(desk.Overlay.Sheet.Pieces().Count(), k);
            return pieces;
        }

        /// <summary>
        /// The film of two players, for whoever wants to look: CHAIN_FILM=1 writes 30 pictures a second into client/Build/film/chain (not in git), one folder for each glass, as
        /// the one sees it who calls the second Arts and the fourth. It is played always, and written only then.
        /// </summary>
        [Test]
        public void ChainFilm([Values(0, 1, 2)] int glass)
        {
            var isWritten = Environment.GetEnvironmentVariable("CHAIN_FILM") == "1";
            var it = new ChainTests.Chained(ChainTests.Together(players: 2, health: 6000, isFilm: true), glass, 1);
            var folder = Path.Combine(Fights.InRepo("client"), "Build/film/chain", Desk.Glasses[glass].Name);
            if (isWritten) Directory.CreateDirectory(folder);
            var size = it.Desk.Glass;
            for (var i = 0; i < 30 * 13; i++)
            {
                if (i >= 20 && i % 32 == 20 && i < 20 + 32 * 8) it.Taps(new[] { 0, 1, 2, 3, 0, 1, 2, 3 }[i / 32]);
                it.Desk.Picture();
                it.Desk.Picture();
                if (isWritten) File.WriteAllText(Path.Combine(folder, i.ToString("000") + ".json"), new JObject { ["pieces"] = Painted(it.Desk), ["layout"] = new JObject { ["canvas"] = new JArray(size.Width, size.Height) } }.ToString(Formatting.None));
            }
            Assert.IsTrue(it.Begun.Count == 7 && !it.IsOn, "eight Arts, each in time, and it is gone at the end");
        }

        /// <summary>
        /// What T-221 is about, for whoever wants to look: FEED_FILM=1 writes 30 pictures a second into client/Build/film/feed (not in git), a folder for each part: a fight against the boss, items for
        /// everybody, the victory, and the way to the last battle. Played always, written only then.
        /// </summary>
        [Test]
        public void FeedFilm([Values("fight", "items", "victory", "wave")] string part, [Values(0, 1, 2)] int glass)
        {
            var isWritten = Environment.GetEnvironmentVariable("FEED_FILM") == "1";
            var desk = new Desk(Fights.Start(1, part is "victory" or "wave" ? null : Fights.WithALastingBoss), glass);
            if (part == "fight") desk.Until(() => desk.Overlay.Bosses[0].AreRulesShown && desk.Overlay.Balls.Flying.Count() > 4);
            else if (part == "items") desk.Until(() => desk.Overlay.Bosses[0].IsShown && desk.Group("Glow").On);
            else if (part == "wave") desk.Until(() => desk.Fight.Moment.LeadsToTheLast);
            else desk.Until(() => desk.Overlay.End.Phase == EndPhase.Word);
            var folder = Path.Combine(Fights.InRepo("client"), "Build/film/feed", part, Desk.Glasses[glass].Name);
            if (isWritten) Directory.CreateDirectory(folder);
            var size = desk.Glass;
            for (var i = 0; i < 30 * (part == "wave" ? 5 : part == "victory" ? 3 : 2.5f); i++)
            {
                if (isWritten) File.WriteAllText(Path.Combine(folder, i.ToString("000") + ".json"), new JObject { ["pieces"] = Painted(desk), ["layout"] = new JObject { ["canvas"] = new JArray(size.Width, size.Height) } }.ToString(Formatting.None));
                desk.Picture();
                desk.Picture();
            }
            Assert.IsTrue(part != "fight" || desk.Overlay.Balls.Flying.Any() || desk.Overlay.Numbers.Shown.Any());
        }

        /// <summary>The light of a full gauge falls on the edge of the next card too. The frame itself does not.</summary>
        private static bool IsLight(Piece p) => p.Id.Contains("/Gauge/Glow") || p.Id.Contains("/Gauge/Light") || p.Id.Contains("/Gauge/Tip");

        private static JObject Json(Piece p, float alpha, float dark, float scale = 1)
        {
            var look = Desk.Look;
            JObject Role(Role r) => new JObject
            {
                ["file"] = r.FontFile,
                ["size"] = r.Size * scale,
                ["outline"] = r.Outline == "" ? "" : look.Color(r.Outline).Hex,
                ["width"] = r.OutlineWidth,
                ["shadow"] = r.ShadowDown,
                ["slant"] = r.Slant,
            };
            return new JObject
            {
                ["id"] = p.Id,
                ["kind"] = p.Kind.ToString(),
                ["box"] = new JArray(p.Box.X, p.Box.Y, p.Box.Width, p.Box.Height),
                ["picture"] = p.Picture,
                ["tint"] = p.Tint == "" ? "" : look.Color(p.Tint).Hex,
                ["alpha"] = (p.Tint == "" ? 1 : look.Color(p.Tint).A) * alpha,
                ["dark"] = dark,
                ["share"] = p.Share,
                ["cover"] = p.Cover,
                ["align"] = p.Align,
                ["text"] = p.Text,
                ["color"] = p.Kind == PieceKind.Word ? look.Color(p.WordColor == "" ? look.Role(p.Role).Color : p.WordColor).Hex : "",
                ["wrap"] = p.Lines,
                ["window"] = null,
                ["slice"] = new JArray(look.SliceDown(p.Picture), look.Slice(p.Picture)),
                ["role"] = p.Kind == PieceKind.Word ? Role(look.Role(p.Role)) : null,
            };
        }

        private static Box Around(Box a, Box b)
        {
            float x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y);
            return new Box(x, y, Math.Max(a.Right, b.Right) - x, Math.Max(a.Bottom, b.Bottom) - y);
        }
    }
}
