using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.BattleView;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.UiKit;
using NUnit.Framework;
using AutoCondition = Game.Sim.AutoCondition;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay.Tests
{
    /// <summary>What the overlay shows of a real fight, and that it changes nothing in it.</summary>
    public sealed class OverlayTests
    {
        [Test]
        public void HoldPausesSoloOnly()
        {
            var desk = new Desk(Fights.Start(3));
            var item = desk.BoxOf("Item 2");
            var g = desk.Overlay.Gestures;
            desk.Rest(1);
            g.Down(1, item.MiddleX, item.MiddleY);
            desk.Rest(Gestures.HoldSeconds + .1f);
            var tick = desk.Fight.State.Tick;
            Assert.AreEqual(Hold.Reading, desk.Fight.Clock.Holds);
            StringAssert.Contains("damage", Reading(desk));
            desk.Rest(3);
            Assert.AreEqual(tick, desk.Fight.State.Tick, "it reads in peace");
            g.Up(1, item.MiddleX, item.MiddleY);
            desk.Rest(.2f);
            Assert.Greater(desk.Fight.State.Tick, tick);
            Assert.IsFalse(desk.Overlay.Sheet.Groups.Any(x => x.Id == "Reading"));

            // A quick drag does not stop it.
            tick = desk.Fight.State.Tick;
            g.Down(1, item.MiddleX, item.MiddleY);
            g.Move(1, item.MiddleX, item.MiddleY - 100);
            for (var i = 0; i < 60; i++)
            {
                desk.Fight.SkipMoment();
                desk.Picture();
                Assert.AreEqual(Hold.None, desk.Fight.Clock.Holds);
            }
            g.Up(1, 20, 400);
            Assert.Greater(desk.Fight.State.Tick, tick + 25);

            // Together: the text opens, and the fight goes on for everybody.
            var together = new Desk(Fights.Start(3, s => s with { Players = s.Players.Select((p, i) => p with { PlayerSlot = i / 2, UnitSlot = i % 2 }).ToArray() }));
            Assert.AreEqual(2, together.Overlay.Mine.Count, "only my own cards");
            item = together.BoxOf("Item 2");
            tick = together.Fight.State.Tick;
            together.Overlay.Gestures.Down(1, item.MiddleX, item.MiddleY);
            together.Rest(2);
            Assert.IsTrue(together.Overlay.Sheet.Groups.Any(x => x.Id == "Reading"));
            Assert.AreEqual(Hold.None, together.Fight.Clock.Holds);
            Assert.Greater(together.Fight.State.Tick, tick + 50);
            Assert.IsFalse(together.Group("Speed").On, "nobody turns the time of the others");
        }

        /// <summary>Must-hold 3: a fight with the overlay, texts, cut-ins, pauses and another speed ends in the very state of the same inputs without any of it.</summary>
        [Test]
        public void TheFightIsTheSameWithAndWithoutIt()
        {
            var desk = new Desk(Fights.Start(11));
            var hashes = new List<ulong>();
            desk.Fight.Ticked += () => hashes.Add(desk.Fight.Hash);
            var g = desk.Overlay.Gestures;
            var taps = new System.Random(5);
            for (var i = 0; !desk.Fight.IsOver; i++)
            {
                Assert.Less(i, 60 * 1200);
                var column = taps.Next(4);
                var place = desk.BoxOf(taps.Next(3) == 0 ? "Card " + (column + 1) : "Item " + (taps.Next(3) * 4 + column + 1));
                if (i % 7 == 0) g.Down(1, place.MiddleX, place.MiddleY);
                if (i % 7 == 2 && taps.Next(2) == 0) g.Move(1, place.MiddleX, place.MiddleY - 90);
                if (i % 7 == 3) g.Up(1, place.MiddleX, place.MiddleY - 90);
                if (i % 300 == 0) g.Down(2, place.MiddleX, place.MiddleY); // one that rests: a text
                if (i % 300 == 40) g.Up(2, place.MiddleX, place.MiddleY);
                if (i % 500 == 0) desk.Fight.Clock.Set(Hold.CutIn, true);
                if (i % 500 == 50) desk.Fight.Clock.Set(Hold.CutIn, false);
                if (i % 900 == 0) Tap(desk, "Speed");
                if (i % 1500 == 0) Tap(desk, "Auto");
                desk.Picture();
            }
            Assert.Greater(desk.Fight.Inputs.Count, 20);
            var alone = Battle.Create(desk.Fight.Rules, desk.Fight.Setup, desk.Fight.Seed);
            for (var tick = 1; tick <= hashes.Count; tick++)
            {
                alone.Step(desk.Fight.Inputs.Where(x => x.Tick == tick).ToArray());
                Assert.AreEqual(alone.StateHash(), hashes[tick - 1], "tick {0}", tick);
            }
            Assert.AreEqual(alone.State.Outcome, desk.Fight.State.Outcome);
        }

        [Test]
        public void BossRulesAndMarks()
        {
            // The shipped boss: what the config says about it, for some seconds, right above the strip.
            var desk = new Desk(Fights.Start(1, Fights.WithALastingBoss));
            Assert.IsFalse(desk.Overlay.Bosses.Single().IsShown);
            CollectionAssert.AreEqual(new[] { "Weak to Water" }, desk.Overlay.Bosses[0].Facts.Lines);
            CollectionAssert.IsEmpty(desk.Overlay.Bosses[0].Facts.Marks);
            foreach (var tag in desk.Overlay.Tags.Where(t => t.Figure.Unit.Present))
            {
                Assert.IsTrue(tag.Group.On, tag.Group.Id);
                Assert.IsNotEmpty(tag.Group["/Name"].Text);
                Assert.AreEqual(tag.Figure.HealthShare * tag.Group["/Bar/Fill"].Drawn.Width, tag.Group["/Bar/Fill"].Box.Width, 2);
            }
            desk.Until(() => desk.Overlay.Bosses[0].AreRulesShown);
            var boss = desk.Fight.Figures.Single(f => f.IsGiant);
            Assert.IsTrue(boss.Unit.Present);
            Assert.AreEqual("Fire Giant", desk.Group("Boss")["/Name"].Text);
            Assert.Less(desk.BoxOf("Rules").Bottom, desk.Group("Boss")["/Name"].Box.Y + 1);
            desk.Rest(BossPanel.RulesTicks / SimInfo.TicksPerSecond + .5f);
            Assert.IsFalse(desk.Overlay.Bosses[0].AreRulesShown, "they have been read");
            Assert.IsTrue(desk.Overlay.Bosses[0].IsShown);
            Assert.AreEqual(Math.Ceiling(boss.HealthShare * 100) + "%", desk.Group("Boss")["/Percent"].Text);
            Assert.AreEqual(boss.Unit.Break.Orbs, Enumerable.Range(1, 5).Count(i => desk.Group("Boss")["/Orbs/Orb " + i].Picture == "orb_on"));

            // One with everything: two lines at most, those that spoil an attack first, and they stay. A mark for each change.
            desk = new Desk(Fights.Start(1, s => Fights.WithBoss(s, b => b with
            {
                Unit = b.Unit with
                {
                    Break = b.Unit.Break with { DamageOnlyWhileBroken = true, DamageOnlyFrom = DamageType.Magic },
                    BaseStats = b.Unit.BaseStats.Append(new StatValue(StatKind.FaintResist, SimInfo.FullBp)).ToArray(),
                },
                Auto = b.Auto with { Rules = new[] { UnderHealth(2500), UnderHealth(6000), new AutoRule { Condition = AutoCondition.WaveIs, Value = 1, Action = ActionSlot.Skill } } },
            })));
            var panel = desk.Overlay.Bosses.Single();
            CollectionAssert.AreEqual(new[] { "Can only be hurt while it is broken", "Only magic attacks hurt it" }, panel.Facts.Lines);
            CollectionAssert.AreEqual(new[] { .6f, .25f }, panel.Facts.Marks);
            var life = desk.Group("Boss")["/Life"].Box;
            Assert.AreEqual(life.X + life.Width * .6f, desk.Group("Boss")["/Life/Mark 1"].Box.MiddleX, .1f);
            Assert.AreEqual(life.X + life.Width * .25f, desk.Group("Boss")["/Life/Mark 2"].Box.MiddleX, .1f);
            desk.Until(() => panel.IsShown);
            desk.Rest(12);
            Assert.IsTrue(panel.AreRulesShown, "a rule that spoils attacks stays");
            Assert.AreEqual("No effect", desk.Overlay.Numbers.Shown.Where(n => (n.Flags & HitFlags.Immune) != 0).Select(n => n.Group["/Word"].Text).FirstOrDefault() ?? "No effect");

            // A blind unit misses, and the screen says so.
            var blinds = new EffectConfig { Id = 901, Kind = EffectKind.Ailment, StatusKind = StatusKind.Blind, Target = EffectTarget.Self, DurationTicks = 3000, ChanceBp = SimInfo.FullBp };
            desk = new Desk(Fights.Start(2, s => Fights.WithUnit(Fights.WithoutAuto(s), 0, u => u with
            {
                Actions = u.Actions.Select(a => a.Slot == ActionSlot.Equip1 ? a with { Hits = Array.Empty<HitConfig>(), Effects = new[] { blinds } } : a).ToArray(),
            })));
            Tap(desk, "Item 1");
            desk.Until(() => desk.Overlay.Numbers.Shown.Any(n => n.Kind == NumberKind.Missed));
            var miss = desk.Overlay.Numbers.Shown.First(n => n.Kind == NumberKind.Missed).Group;
            Assert.AreEqual("Miss", miss["/Word"].Text);
            Assert.IsTrue(miss["/Word"].On && !miss["/Small"].On && !miss["/Big"].On);
        }

        [Test]
        public void NextBlowGoesFromGreenToRed()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithALastingBoss));
            var panel = desk.Overlay.Bosses.Single();
            desk.Until(() => panel.IsShown);
            var unit = desk.Fight.Figures.Single(f => f.IsGiant).Unit;
            var seen = new HashSet<(string, string)>();
            var before = 0f;
            for (var i = 0; i < 60 * 40 && !desk.Fight.IsOver; i++)
            {
                desk.Picture();
                if (!panel.IsShown) break;
                var ring = desk.Group("Next blow");
                seen.Add((ring["/Fill"].Tint, ring["/Icon"].Picture));
                var isHeld = unit.Break.GaugeStopped || unit.Break.IsBroken || unit.Status.IsStunned;
                if (isHeld) Assert.AreEqual((0f, "icon_lock"), (panel.NextBlow, ring["/Icon"].Picture));
                else if (panel.NextBlow > 0 && panel.NextBlow < before) Assert.Less(unit.Break.Orbs, 5, "it falls only after the blow");
                Assert.AreEqual(unit.Break.Orbs >= 5 && !isHeld, panel.NextBlow == 1);
                before = panel.NextBlow;
            }
            CollectionAssert.IsSupersetOf(seen, new[] { ("health", "icon_target_foe"), ("ready", "icon_target_foe"), ("danger", "icon_blade") });
        }

        [Test]
        public void CardStates()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var unit = desk.Fight.State.Units[0];
            var card = desk.Overlay.Cards[0];
            var g = card.Group;
            int Rings() => Enumerable.Range(1, 3).Count(i => g["/Ring " + i].Picture == "orb_on");
            int SignCount() => Enumerable.Range(1, 5).Count(i => g["/Sign " + i].On);

            desk.Overlay.Draw(0);
            Assert.IsTrue(card.IsReady);
            Assert.AreEqual("", g["/Face"].Tint, "bright: the skill is ready");
            Assert.AreEqual((0, 0, false), (Rings(), SignCount(), g["/Word"].On));
            Assert.AreEqual(unit.Health.ToString("#,0"), g["/Health"].Text);

            // The gauge: a line that grows, a ring and a word for each full level.
            for (var level = 0; level <= 3; level++)
            {
                unit.Gauge.Milli = Math.Min(unit.Gauge.MaxMilli, level * 100_000 + (level < 3 ? 50_000 : 0));
                desk.Overlay.Draw(0);
                Assert.AreEqual(level, Rings());
                Assert.AreEqual(level, card.Level);
                Assert.AreEqual(level > 0, g["/Word"].On);
                if (level > 0) Assert.AreEqual(desk.Words.Arts[level - 1], g["/Word/Text"].Text);
                Assert.AreEqual(level > 0 ? "card_ready" : "card", g[""].Picture, "another shape, not only another color");
                if (level < 3) Assert.AreEqual(.5f, g["/Gauge/Fill"].Box.Width / g["/Gauge/Fill"].Drawn.Width, .01f);
                else Assert.IsTrue(!g["/Gauge/Fill"].On && g["/Gauge/Below"].On);
            }
            for (var i = 0; i < 60; i++) desk.Overlay.Draw(Fights.Picture);
            Assert.AreEqual(-8, g.Y, .5f, "it stands a little higher");

            // While it charges the face is dark and the lower bar fills.
            unit.Gauge.Milli = 0;
            Tap(desk, "Card 1");
            desk.Rest(.5f);
            Assert.IsFalse(card.IsReady);
            Assert.AreNotEqual("", g["/Face"].Tint);
            Assert.Less(g["/SkillBar/Fill"].Box.Width, g["/SkillBar/Fill"].Drawn.Width * .2f);

            // Signs: five and "+n", what stops the unit first. What it has for the whole fight is none.
            while (unit.Status.Running.Count > 0) unit.Status.Running.RemoveAt(0);
            var tick = desk.Fight.State.Tick;
            void Give(EffectKind kind, StatKind stat = StatKind.AttackUp, StatusKind status = StatusKind.Burn, int ticks = 300) =>
                unit.Status.Running.Add(new RunningEffect { Effect = new EffectConfig { Kind = kind, StatKind = stat, StatusKind = status, DurationTicks = ticks }, Until = ticks == SimInfo.Forever ? SimInfo.Forever : tick + ticks, Amount = 100, Left = 100 });
            Give(EffectKind.StatBuff);
            Give(EffectKind.StatBuff, StatKind.DefenseUp);
            Give(EffectKind.StatBuff, StatKind.CriticalRate, StatusKind.Burn, SimInfo.Forever);
            desk.Overlay.Draw(0);
            Assert.AreEqual((2, false), (SignCount(), g["/More"].On));
            Give(EffectKind.StatBuff, StatKind.AttackDown);
            Give(EffectKind.Ailment);
            Give(EffectKind.Barrier);
            Give(EffectKind.StatBuff, StatKind.FireDamageUp);
            Give(EffectKind.Heal);
            Give(EffectKind.Ailment, StatKind.AttackUp, StatusKind.Faint);
            desk.Overlay.Draw(0);
            Assert.AreEqual((5, true, "+3"), (SignCount(), g["/More"].On, g["/More"].Text));
            CollectionAssert.AreEqual(new[] { "icon_dazed", "icon_burn", "icon_down", "icon_barrier", "icon_guard" }, Enumerable.Range(1, 5).Select(i => g["/Sign " + i].Picture));

            // T-129: a bonus that asks something and gets a "no" does nothing now, so nothing says that it works.
            var lines = desk.Words.Running(unit, tick).Count();
            for (var i = 0; i < unit.Status.Running.Count; i++) unit.Status.Running[i].Off = unit.Status.Running[i].Effect.StatKind == StatKind.FireDamageUp;
            desk.Overlay.Draw(0);
            Assert.AreEqual(("+2", lines - 1), (g["/More"].Text, desk.Words.Running(unit, tick).Count()));
            for (var i = 0; i < unit.Status.Running.Count; i++) unit.Status.Running[i].Off = false;
            desk.Overlay.Draw(0);
            var face = g["/Face"].Box;
            for (var i = 1; i <= 5; i++) Assert.IsTrue(face.Holds(g["/Sign " + i].Box.X, g["/Sign " + i].Box.Y) && face.Holds(g["/Sign " + i].Box.Right, g["/Sign " + i].Box.Bottom), "over the foot of the face");

            // Low: a sign of its own. Down: grey, lower, and a word.
            unit.Health = unit.MaxHealth / 5;
            desk.Overlay.Draw(0);
            Assert.IsTrue(card.IsLow && g["/Alarm"].On);
            Assert.AreEqual("danger", g[""].Tint);
            Assert.IsTrue(g["/HealthBar/Lost"].On, "what was lost stays for a moment");
            unit.Gauge.Milli = 300_000;
            unit.Health = 0;
            unit.Alive = false;
            for (var i = 0; i < 120; i++) desk.Overlay.Draw(Fights.Picture);
            Assert.IsTrue(card.IsDead && !card.IsLow && !card.IsReady);
            Assert.AreEqual((0, 0, 0, "Fallen"), (Rings(), SignCount(), card.Level, g["/Word/Text"].Text));
            Assert.IsFalse(g["/HealthBar/Lost"].On || g["/HealthBar/Fill"].On);
            Assert.AreEqual(("band", "shade", "offText"), (g["/Word"].Picture, g["/Word"].Tint, g["/Word/Text"].WordColor), "PaintedTests: so it can be read");
            Assert.Greater(g.Dark, .5f);
            Assert.Greater(g.Y, 5);
        }

        [Test]
        public void ItemStates()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var unit = desk.Fight.State.Units[1];
            Assert.IsTrue(desk.Overlay.Items.All(i => i!.IsReady));
            Assert.IsTrue(desk.Group("Item 2").On && !desk.Group("Item 2 waits").On);
            Tap(desk, "Item 2");
            desk.Until(() => desk.Fight.State.Tick < unit.Action.ReadyAt(ActionSlot.Equip1));
            desk.Rest(2);
            var waits = desk.Group("Item 2 waits");
            Assert.IsTrue(waits.On && !desk.Group("Item 2").On && !desk.Overlay.Items[1]!.IsReady);
            var action = unit.Config.ActionIn(ActionSlot.Equip1)!;
            var left = unit.Action.ReadyAt(ActionSlot.Equip1) - desk.Fight.State.Tick;
            Assert.AreEqual(1 - (float)left / action.CooldownTicks, waits["/Wait/Fill"].Box.Width / waits["/Wait/Fill"].Drawn.Width, .02f, "from the left, as long as it waited");
            Assert.AreEqual(Math.Ceiling((double)left / SimInfo.TicksPerSecond), long.Parse(waits["/Seconds"].Text), 1);
            foreach (var item in desk.Overlay.Items) Assert.IsNotEmpty(desk.Words.Lines(desk.Overlay.Mine[0].Unit.Config.ActionIn(item!.Slot)!).ToArray());
        }

        /// <summary>T-135: what each thing that works on a unit looks like: the sign, its number and how much of it is left. All given by the sim itself, on the card of a hero and in the strip of a boss.</summary>
        [Test]
        public void SignOfEveryKind()
        {
            var desk = Signed(out var boss);
            var (tank, ally, strip) = (desk.Overlay.Cards[0].Group, desk.Overlay.Cards[1].Group, desk.Group("Boss"));
            var units = desk.Fight.State.Units;
            Assert.AreEqual("", SignsOf(desk, tank) + SignsOf(desk, ally) + SignsOf(desk, strip));

            // Cover: he who takes the hits has a sign of his own, and each who stands behind him.
            Give(desk, units[0], units[1], new EffectConfig { Kind = EffectKind.Cover, DurationTicks = 300 });
            Give(desk, units[0], units[2], new EffectConfig { Kind = EffectKind.Cover, DurationTicks = 300 });
            Assert.AreEqual(("taunt", "cover", "cover"), (SignsOf(desk, tank), SignsOf(desk, ally), SignsOf(desk, desk.Overlay.Cards[2].Group)));
            Give(desk, units[1], units[1], new EffectConfig { Kind = EffectKind.Taunt, DurationTicks = 300 });
            Assert.AreEqual("taunt cover", SignsOf(desk, ally));

            // A barrier runs out with what it has taken.
            Give(desk, units[0], units[0], new EffectConfig { Kind = EffectKind.Barrier, Amount = 1000, DurationTicks = 300 });
            Assert.AreEqual("barrier=100% taunt", SignsOf(desk, tank));
            desk.Fight.State.Units[0].Status.Running[0].Left = 250;
            Assert.AreEqual("barrier=25% taunt", SignsOf(desk, tank));
            desk.Fight.State.Units[0].Status.Running[0].Left = 0;
            Assert.AreEqual("taunt", SignsOf(desk, tank), "used up: it takes nothing any more, though the sim clears it a tick later");

            // The state: which stage, and how much of its time is left.
            units[1].Stance.Stage = 1;
            units[1].Stance.Until = desk.Fight.State.Tick + 600;
            Assert.AreEqual("state:1=100% taunt cover", SignsOf(desk, ally));
            units[1].Stance.Stage = 2;
            units[1].Stance.Until = desk.Fight.State.Tick + 150;
            Assert.AreEqual("state:2=25% taunt cover", SignsOf(desk, ally));
            units[1].Stance.Stage = units[1].Stance.Until = 0;

            // Wounds stay until they are healed, and still they are news: 1, 2, 3.
            for (var wounds = 1; wounds <= 4; wounds++)
            {
                Give(desk, units[0], boss, new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Bleed, Level = 1 });
                Assert.AreEqual("wound:" + Math.Min(3, wounds), SignsOf(desk, strip));
            }

            // Layers: the most that one resistance has. Another resistance is no layer of it.
            EffectConfig Down(StatKind stat) => new EffectConfig { Kind = EffectKind.StatBuff, StatKind = stat, RateBp = 2000, DurationTicks = 300, CanStack = true, MaxStacks = 2, StackGroup = 7 };
            Give(desk, units[0], boss, Down(StatKind.FireResistDown));
            Assert.AreEqual("wound:3 resist_down:1", SignsOf(desk, strip));
            Give(desk, units[0], boss, Down(StatKind.MagicResistDown));
            Assert.AreEqual("wound:3 resist_down:1", SignsOf(desk, strip));
            for (var i = 0; i < 2; i++)
            {
                Give(desk, units[0], boss, Down(StatKind.FireResistDown));
                Assert.AreEqual("wound:3 resist_down:2", SignsOf(desk, strip), "two are the most");
            }
            Give(desk, units[0], boss, new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.BreakDamageTakenUp, RateBp = 1000, DurationTicks = 300 });
            Assert.AreEqual("wound:3 resist_down:2 down", SignsOf(desk, strip), "it helps us, not him");

            // Faster items, and several of one kind: one sign that says how many.
            Give(desk, units[3], units[3], new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.ItemSpeedUp, RateBp = 2000, DurationTicks = 300 });
            Give(desk, units[3], units[3], new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.AttackUp, RateBp = 2000, DurationTicks = 300 });
            Give(desk, units[3], units[3], new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.CriticalRate, RateBp = 2000, DurationTicks = 300 });
            Assert.AreEqual("item_speed up:2", SignsOf(desk, desk.Overlay.Cards[3].Group));

            // What grows with lost health is worth nothing at full health, so nothing says that it works.
            Give(desk, units[2], units[2], new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.DamageUp, RateBp = 6000, MostAtHealthBp = 3000, DurationTicks = 300 });
            Assert.AreEqual("cover", SignsOf(desk, desk.Overlay.Cards[2].Group));
            units[2].Status.Running[1].Amount = 1500;
            Assert.AreEqual("cover up", SignsOf(desk, desk.Overlay.Cards[2].Group));

            // One that waits for a larger one does nothing yet.
            units[3].Status.Running[1].Waits = true;
            Assert.AreEqual("item_speed up", SignsOf(desk, desk.Overlay.Cards[3].Group));

            // Whoever has fallen covers nobody.
            Assert.Greater(Signs.CoversUntil(units[0], units), 0);
            units[0].Health = 0;
            Assert.AreEqual(0, Signs.CoversUntil(units[0], units));
            Assert.AreEqual("up", SignsOf(desk, desk.Overlay.Cards[2].Group));
        }

        /// <summary>The five that matter most, always in one order, whatever came first. "+n" is how many more things work on the unit.</summary>
        [Test]
        public void FiveSigns()
        {
            var all = new (string Sign, EffectConfig Effect)[]
            {
                ("dazed", new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Freeze }),
                ("sealed", new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Seal }),
                ("wound:1", new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Bleed, Level = 1 }),
                ("burn", new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Burn }),
                ("resist_down:1", Stat(StatKind.DarkResistDown)),
                ("down", Stat(StatKind.DefenseDown)),
                ("barrier=100%", new EffectConfig { Kind = EffectKind.Barrier, Amount = 500, DurationTicks = 300 }),
                ("taunt", new EffectConfig { Kind = EffectKind.Taunt, DurationTicks = 300 }),
                ("guard", Stat(StatKind.DefenseUp)),
                ("item_speed", Stat(StatKind.MagicItemSpeedUp)),
                ("heal", new EffectConfig { Kind = EffectKind.Heal, Amount = 10, DurationTicks = 300 }),
                ("up", Stat(StatKind.AttackUp)),
            };
            var dice = new System.Random(3);
            for (var round = 0; round < 60; round++)
            {
                var desk = Signed(out var boss);
                var mine = all.OrderBy(_ => dice.Next()).Take(round < 5 ? all.Length : dice.Next(1, all.Length)).ToArray();
                foreach (var unit in new[] { boss, desk.Fight.State.Units[1] })
                    foreach (var (_, effect) in mine) Give(desk, unit, unit, effect);
                var wanted = string.Join(" ", all.Where(mine.Contains).Take(5).Select(a => a.Sign)) + (mine.Length > 5 ? " +" + (mine.Length - 5) : "");
                Assert.AreEqual(wanted, SignsOf(desk, desk.Overlay.Cards[1].Group));
                Assert.AreEqual(wanted, SignsOf(desk, desk.Group("Boss")));
            }

            static EffectConfig Stat(StatKind stat) => new EffectConfig { Kind = EffectKind.StatBuff, StatKind = stat, RateBp = 1000, DurationTicks = 300 };
        }

        /// <summary>
        /// Every effect that the sim can keep on a unit has a sign, with a picture that is there and a text of its own. A new kind is red here until somebody says what it looks like,
        /// or writes it into the list of those that are over at once.
        /// </summary>
        [Test]
        public void NoKindForgotten()
        {
            var atOnce = new[]
            {
                EffectKind.Cleanse, EffectKind.GaugeGift, EffectKind.Push, EffectKind.BreakDamage, EffectKind.Revive, EffectKind.SpendHealth, EffectKind.CooldownCut, EffectKind.BreakBarCut,
                EffectKind.StanceUp, EffectKind.ItemsReady,
            };
            var seen = new HashSet<SignKind>();
            foreach (EffectKind kind in Enum.GetValues(typeof(EffectKind)))
            {
                var kinds = kind == EffectKind.StatBuff ? Enum.GetValues(typeof(StatKind)).Cast<StatKind>().Select(s => new EffectConfig { Kind = kind, StatKind = s })
                    : kind == EffectKind.Ailment ? Enum.GetValues(typeof(StatusKind)).Cast<StatusKind>().Select(s => new EffectConfig { Kind = kind, StatusKind = s })
                    : new[] { new EffectConfig { Kind = kind } };
                foreach (var effect in kinds)
                {
                    var sign = Signs.KindOf(effect);
                    Assert.AreEqual(atOnce.Contains(kind), sign == SignKind.None, "{0} {1} {2}: which sign does it have?", kind, effect.StatKind, effect.StatusKind);
                    if (sign != SignKind.None) seen.Add(sign);
                }
            }
            // Of both sides of one cover, and nobody else has them.
            seen.Add(SignKind.TakesHits);
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(SignKind)).Cast<SignKind>().Where(k => k != SignKind.None), seen, "a sign that nothing has");
            Assert.AreEqual(seen.Count, seen.Select(k => Signs.Look(k).Icon).Distinct().Count(), "two things with one picture");
            foreach (var (icon, tint) in seen.Select(Signs.Look))
            {
                FileAssert.Exists(Desk.LookFile("Pictures/" + icon + ".png"));
                Assert.IsNotEmpty(Desk.Look.Color(tint).Hex);
            }
        }

        /// <summary>
        /// What a player reads about each kind of effect. Without its own line each of them would say what the last one says: ItemsReady was "Skill ready 0 s sooner".
        /// </summary>
        [Test]
        public void EveryEffectSaysWhatItDoes()
        {
            var words = new FightWords(Fights.Texts(), Fights.Config);
            string Says(EffectConfig effect) => words.Lines(new ActionConfig { Effects = new[] { effect with { Target = EffectTarget.Self } } }).Single();
            Assert.AreEqual("All items ready again, once in a fight for yourself", Says(new EffectConfig { Kind = EffectKind.ItemsReady }));
            Assert.AreEqual("Skill ready 2 s sooner for yourself", Says(new EffectConfig { Kind = EffectKind.CooldownCut, Amount = 60 }));
            Assert.AreEqual("Break bar 20% shorter, once in a fight for yourself", Says(new EffectConfig { Kind = EffectKind.BreakBarCut, RateBp = 2000 }));
            Assert.AreEqual("Ignition for yourself, 180 s", Says(new EffectConfig { Kind = EffectKind.Stance, DurationTicks = 5400 }));
            Assert.AreEqual("Lifts the ignition to stage 2 for yourself", Says(new EffectConfig { Kind = EffectKind.StanceUp }));
            var lines = Enum.GetValues(typeof(EffectKind)).Cast<EffectKind>().Select(k => Says(new EffectConfig { Kind = k })).ToArray();
            Assert.AreEqual(lines.Length - 1, lines.Distinct().Count(), "only the two that cost health say the same: " + string.Join("; ", lines));
            Assert.AreEqual(Says(new EffectConfig { Kind = EffectKind.SpendHealth }), Says(new EffectConfig { Kind = EffectKind.Drain }));
        }

        /// <summary>A finger that rests on a card: each sign has its line, in the same order, and the line says how it is now, not how it was given.</summary>
        [Test]
        public void WhatWorksNowIsSaidAsItIs()
        {
            var desk = Signed(out _);
            var units = desk.Fight.State.Units;
            string[] Now(int i) => desk.Words.Running(units[i], desk.Fight.State.Tick, units).ToArray();
            CollectionAssert.IsEmpty(Now(1));
            Give(desk, units[1], units[1], new EffectConfig { Kind = EffectKind.StatBuff, StatKind = StatKind.DamageUp, RateBp = 6000, MostAtHealthBp = 3000, DurationTicks = 300 });
            CollectionAssert.IsEmpty(Now(1), "at full health it is worth nothing");
            units[1].Status.Running[0].Amount = 1500;
            Give(desk, units[1], units[1], new EffectConfig { Kind = EffectKind.Barrier, Basis = AmountBasis.TargetMaxHealth, RateBp = 5000, DurationTicks = 300 });
            units[1].Status.Running[1].Left = 1234;
            Give(desk, units[1], units[0], new EffectConfig { Kind = EffectKind.Cover, DurationTicks = 240 });
            Give(desk, units[1], units[2], new EffectConfig { Kind = EffectKind.Cover, DurationTicks = 300 });
            for (var i = 0; i < 2; i++) Give(desk, units[0], units[1], new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Bleed, Level = 1 });
            units[1].Gauge.Generators.Add(new Generator { Effect = new EffectConfig { Kind = EffectKind.GaugePerSecond, Amount = 1500, DurationTicks = 300 }, Until = desk.Fight.State.Tick + 300, Counts = true });
            units[1].Gauge.Generators.Add(new Generator { Effect = new EffectConfig { Kind = EffectKind.GaugePerSecond, Amount = 1000, DurationTicks = 300 }, Until = desk.Fight.State.Tick + 300 });
            units[1].Stance.Stage = 2;
            units[1].Stance.Until = desk.Fight.State.Tick + 90;
            CollectionAssert.AreEqual(new[]
            {
                "Bleed 2", "Ignited, stage 2, 3 s left", "Barrier 1,234, 10 s left", "Takes the hits of allies, 10 s left", "1.5 gauge each second, 10 s left", "Damage up (15%), 10 s left",
            }, Now(1));
            Assert.AreEqual("wound:2 state:2=15% barrier=" + Math.Round(1234f / units[1].Status.Running[1].Amount * 100) + "% taunt energy +1", SignsOf(desk, desk.Overlay.Cards[1].Group));
        }

        /// <summary>A fight with nothing on anybody and a boss in the field, whose second hero can come into a state of 20 seconds.</summary>
        private static Desk Signed(out UnitState boss)
        {
            var desk = new Desk(Fights.WithAState());
            desk.Until(() => desk.Overlay.Bosses.Count == 1 && desk.Overlay.Bosses[0].IsShown);
            boss = desk.Fight.Figures.Single(f => f.IsGiant).Unit;
            desk.TakeAllAway();
            desk.Overlay.Draw(0);
            return desk;
        }

        private static void Give(Desk desk, UnitState from, UnitState to, EffectConfig effect) => desk.Give(from, to, effect);

        /// <summary>The signs as a player sees them now: "wound:3 barrier=40% +2".</summary>
        private static string SignsOf(Desk desk, Group g)
        {
            desk.Overlay.Draw(0);
            return string.Join(" ", Enumerable.Range(1, 5).Where(i => g["/Sign " + i].On).Select(i =>
            {
                var (number, bar, rest) = (g["/Number " + i], g["/Rest " + i], g["/Rest " + i + "/Fill"]);
                return g["/Sign " + i].Picture.Substring(5) + (number.On ? ":" + number.Text : "") + (bar.On ? "=" + Math.Round((rest.On ? rest.Box.Width / rest.Drawn.Width : 0) * 100) + "%" : "");
            }).Concat(g["/More"].On ? new[] { g["/More"].Text } : Array.Empty<string>()));
        }

        /// <summary>T-132: the bar is the share of the wait that is over, the number the time until the item is ready at the speed of now. So the number falls at once when a buff comes and rises when it goes.</summary>
        [Test]
        public void RingFollowsSpeed()
        {
            var faster = new EffectConfig { Id = 901, Kind = EffectKind.StatBuff, StatKind = StatKind.ItemSpeedUp, Target = EffectTarget.Self, RateBp = 5_000, DurationTicks = 150 };
            var desk = new Desk(Fights.Start(1, s => Fights.WithUnit(Fights.WithoutAuto(s), 1, u => u with
            {
                Actions = u.Actions.Select(a => a.Slot != ActionSlot.Equip2 ? a : a with { Hits = Array.Empty<HitConfig>(), Effects = new[] { faster }, EffectsAtTick = 0, DurationTicks = 0 }).ToArray(),
            }), r => r with { Flow = r.Flow with { ItemSpeedUpMaxBp = SimInfo.FullBp } }));
            var unit = desk.Fight.State.Units[1];
            var all = unit.Config.ActionIn(ActionSlot.Equip1)!.CooldownTicks;
            Tap(desk, "Item 2");
            desk.Until(() => desk.Fight.State.Tick < unit.Action.ReadyAt(ActionSlot.Equip1));
            desk.Until(() => unit.Action.Phase == ActionPhase.None || unit.Action.Slot == ActionSlot.Basic);
            var waits = desk.Group("Item 2 waits");
            float Share() => waits["/Wait/Fill"].Box.Width / waits["/Wait/Fill"].Drawn.Width;
            long Says() => long.Parse(waits["/Seconds"].Text);

            // What each picture says is compared with what then really happens, second by second: rest and speed, before, in and after the buff.
            var before = Says();
            Assert.AreEqual(1.0, Rate(60), .06, "alone it is a clock");
            Assert.AreEqual(before - 2, Says(), 1);
            Tap(desk, "Item 6");
            desk.Until(() => unit.Stats[StatKind.ItemSpeedUp] > 0);
            desk.Overlay.Draw(0);
            var rest = (unit.Action.ReadyAt(ActionSlot.Equip1) - desk.Fight.State.Tick) / 1.5;
            Assert.AreEqual(Math.Ceiling(rest / SimInfo.TicksPerSecond), Says(), 1, "at once two thirds of what it was");
            Assert.AreEqual(1.5, Rate(90), .06, "half as fast again");
            var fast = Says();
            desk.Until(() => unit.Stats[StatKind.ItemSpeedUp] == 0);
            desk.Overlay.Draw(0);
            Assert.Greater(Says(), fast, "the rest takes longer again");
            Assert.AreEqual(1.0, Rate(60), .06);

            // And it is right to the end.
            var (from, said) = (desk.Fight.State.Tick, Says());
            desk.Until(() => desk.Overlay.Items[1]!.IsReady);
            Assert.AreEqual(said, (desk.Fight.State.Tick - from) / (double)SimInfo.TicksPerSecond, 1.1);

            // How many ticks of the wait pass in one tick of the fight.
            double Rate(int ticks)
            {
                var (start, share) = (desk.Fight.State.Tick, Share());
                desk.Until(() => desk.Fight.State.Tick >= start + ticks);
                desk.Overlay.Draw(0);
                return (Share() - share) * all / (desk.Fight.State.Tick - start);
            }
        }

        [Test]
        public void NumbersStayReadable()
        {
            var looks = new Dictionary<string, HitFlags>();
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var desk = new Desk(Fights.Start(seed));
                var last = new Dictionary<int, (int Tick, long Sum)>();
                desk.Fight.Ticked += () =>
                {
                    for (var i = 0; i < desk.Fight.Events.Count; i++)
                    {
                        var e = desk.Fight.Events[i];
                        if (e.Type != BattleEventType.Hit || e.Amount <= 0) continue;
                        var kind = desk.Fight.Figures[e.Target].IsEnemy ? NumberKind.Dealt : NumberKind.Taken;
                        var there = desk.Overlay.Numbers.Shown.Where(n => n.Kind == kind && n.Target == e.Target).ToArray();
                        if (there.Length == 0) continue; // no room for it
                        // Within 0.3 s of the last one it is the same number, and that has grown.
                        if (last.TryGetValue(e.Target, out var before) && e.Tick - before.Tick <= 9 && e.Tick != before.Tick) Assert.IsTrue(there[^1].Sum >= e.Amount);
                        last[e.Target] = (e.Tick, there[^1].Sum);
                        Assert.AreEqual(there[^1].Flags | e.Flags, there[^1].Flags);
                        looks[Shape(there[^1].Group)] = there[^1].Flags & (HitFlags.Critical | HitFlags.SuperCritical | HitFlags.ElementStrong | HitFlags.ElementWeak);
                    }
                };
                while (!desk.Fight.IsOver)
                {
                    desk.Picture(1f / 30);
                    var shown = desk.Overlay.Numbers.Shown.ToArray();
                    Assert.LessOrEqual(shown.Length, 8);
                    Assert.LessOrEqual(desk.Overlay.Sheet.Groups.Count(g => g.Id.StartsWith("Hits/") && g.On), 8);
                    // Of those that can be read well, none lies on another.
                    var clear = shown.Where(n => n.Group.Alpha > .2f).Select(n => n.Group).ToArray();
                    for (var i = 0; i < clear.Length; i++)
                        for (var k = i + 1; k < clear.Length; k++) Assert.IsFalse(Math.Abs(clear[i].X - clear[k].X) < 170 && Math.Abs(clear[i].Y - clear[k].Y) < 100);
                    foreach (var n in shown.Where(n => n.Kind == NumberKind.Healed)) StringAssert.StartsWith("+", n.Group["/Healed"].Text);
                    foreach (var n in shown.Where(n => n.Kind == NumberKind.Taken && n.Sum > 0)) StringAssert.StartsWith("-", n.Group[n.Group["/Big"].On ? "/Big" : "/Small"].Text);
                    foreach (var n in shown.Where(n => n.Kind == NumberKind.Total)) Assert.IsTrue(n.Group["/Big"].On);
                }
            }
            // Each kind of hit has a shape of its own, whatever its color: size, signs, words.
            Assert.AreEqual(looks.Count, looks.Values.Distinct().Count(), string.Join(", ", looks));
            Assert.GreaterOrEqual(looks.Count, 4, string.Join(", ", looks));
        }

        /// <summary>What can be paid now is the brightest thing on the card, and each level has a look of its own. A card that waits or fell does not burn.</summary>
        [Test]
        public void AReadyCardBlazes()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var unit = desk.Fight.State.Units[0];
            var g = desk.Overlay.Cards[0].Group;
            var looks = new HashSet<string>();
            for (var level = 1; level <= 3; level++)
            {
                unit.Gauge.Milli = Math.Min(unit.Gauge.MaxMilli, level * 100_000);
                desk.Overlay.Draw(0);
                Mark blaze = g["/Blaze"], plate = g["/Word"], core = g["/Core"], word = g["/Word/Text"];
                Assert.IsTrue(blaze.On && core.On, "level " + level);
                Assert.IsTrue(blaze.Box.X < plate.Box.X && blaze.Box.Right > plate.Box.Right && blaze.Box.Y < plate.Box.Y && blaze.Box.Bottom > plate.Box.Bottom, "its light comes out on all sides");
                Assert.AreNotEqual("#FFFFFF", Desk.Look.Color(word.WordColor == "" ? Desk.Look.Role(word.Role).Color : word.WordColor).Hex, "no plain white");
                var order = g.Marks.ToList();
                Assert.IsTrue(order.IndexOf(g["/Face"]) < order.IndexOf(blaze) && order.IndexOf(blaze) < order.IndexOf(plate) && order.IndexOf(plate) < order.IndexOf(core) && order.IndexOf(core) < order.IndexOf(word));
                Assert.Less(order.IndexOf(blaze), order.IndexOf(g["/Gauge/Fill"]), "the gauge can be read");
                looks.Add(string.Join(" ", blaze.Tint, plate.Picture, plate.Tint, core.Tint, word.WordColor));
            }
            Assert.AreEqual(3, looks.Count, string.Join(", ", looks));
            unit.Gauge.Milli = 50_000;
            desk.Overlay.Draw(0);
            Assert.IsFalse(g["/Blaze"].On || g["/Core"].On);
            unit.Gauge.Milli = 300_000;
            (unit.Health, unit.Alive) = (0, false);
            desk.Overlay.Draw(0);
            Assert.IsFalse(g["/Blaze"].On || g["/Core"].On);
        }

        /// <summary>
        /// It moves slowly, for it burns as long as the player waits: no place gets brighter more than once in a second, where three times is
        /// the limit (FlashGuard). For a player who wants no flashes it stands still.
        /// </summary>
        [Test]
        public void TheBlazeNeverFlashes([Values(false, true)] bool isCalm)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            if (isCalm) desk.Overlay.Calm = .25f;
            foreach (var unit in desk.Fight.State.Units.Take(4)) unit.Gauge.Milli = unit.Gauge.MaxMilli;
            var g = desk.Overlay.Cards[0].Group;
            const int places = 26, seconds = 10;
            var light = Enumerable.Range(0, places).Select(_ => new List<float>()).ToArray();
            for (var i = 0; i < seconds * 60; i++)
            {
                desk.Overlay.Draw(1f / 60);
                for (var p = 0; p < places; p++)
                {
                    var x = g.Box.X + p * 10 + 4;
                    light[p].Add(new[] { "/Blaze", "/Core", "/Core 2" }.Select(n => g[n]).Where(m => m.Box.X <= x && x <= m.Box.Right).Sum(m => m.Alpha));
                }
            }
            foreach (var place in light)
            {
                var rises = 0;
                for (var i = 1; i < place.Count - 1; i++)
                    if (place[i] > place[i - 1] && !(place[i + 1] > place[i])) rises++;
                Assert.LessOrEqual(rises, isCalm ? 0 : seconds);
                if (isCalm) Assert.AreEqual(place.Min(), place.Max());
            }
            if (!isCalm) Assert.IsTrue(light.All(l => l.Max() > l.Min() + .1f), "and it does move");
        }

        /// <summary>Only how solid it is changes, never a place: Unity would put the canvas of all cards together anew in every picture.</summary>
        [Test]
        public void TheBlazeMovesNoMark()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            foreach (var unit in desk.Fight.State.Units.Take(4)) unit.Gauge.Milli = unit.Gauge.MaxMilli;
            desk.Overlay.Draw(0);
            var marks = desk.Overlay.Cards.SelectMany(c => c.Group.Marks).Where(m => m.Id.Contains("/Blaze") || m.Id.Contains("/Core")).ToArray();
            var at = marks.Select(m => m.Box).ToArray();
            Assert.AreEqual(12, marks.Length);
            for (var i = 0; i < 300; i++)
            {
                desk.Overlay.Draw(1f / 60);
                CollectionAssert.AreEqual(at, marks.Select(m => m.Box));
            }
        }

        /// <summary>Five signs and "+n" leave the middle of the foot free: there is the collar, by which one knows the hero.</summary>
        [Test]
        public void TheSignsLeaveTheCollarFree([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto), glass);
            foreach (var card in desk.Overlay.Cards)
            {
                var (g, face) = (card.Group, card.Group["/Face"].Box);
                var collar = new Box(face.MiddleX - face.Width * .16f, g["/Gauge"].Box.Bottom, face.Width * .32f, face.Bottom - g["/Gauge"].Box.Bottom);
                var signs = Enumerable.Range(1, 5).Select(i => g["/Sign " + i].Box).Append(g["/More"].Box).Append(g["/Alarm"].Box).ToArray();
                for (var i = 0; i < signs.Length; i++)
                {
                    Assert.IsNull(signs[i].Within(collar), "sign " + (i + 1));
                    Assert.IsTrue(face.Holds(signs[i].X, signs[i].Y) && face.Holds(signs[i].Right, signs[i].Bottom), "sign " + (i + 1) + " is on the face");
                    Assert.GreaterOrEqual(signs[i].Y, g["/Gauge"].Box.Bottom);
                    for (var k = 0; k < i; k++) Assert.IsNull(signs[i].Within(signs[k].Grown(-.5f)), i + " on " + k);
                }
                Assert.IsTrue(signs.Take(5).All(s => s.Width >= 40 && s.Height == s.Width), "no smaller than they were made");
                for (var i = 1; i <= 5; i++)
                    for (var k = 0; k < 5; k++) Assert.IsNull(g["/Rest " + i].Box.Within(signs[k].Grown(-.5f)), "what is left of " + i + " on sign " + (k + 1));
                for (var i = 1; i <= 5; i++)
                    foreach (var part in new[] { g["/Number " + i].Box, g["/Rest " + i].Box })
                    {
                        Assert.IsNull(part.Within(collar), "sign " + i);
                        Assert.IsTrue(face.Holds(part.X, part.Y) && face.Holds(part.Right, part.Bottom), "sign " + i);
                    }
                Assert.LessOrEqual(Desk.Width("+9", g["/More"].Role), g["/More"].Box.Width);
            }
        }

        /// <summary>
        /// A number that goes gets small and thin, but its dark rim holds to the end: 4.5 to 1 between the letters and what the rim leaves of a
        /// white field, the worst that an effect puts behind it. And then it is gone within a sixth of a second.
        /// </summary>
        [Test]
        public void ANumberKeepsItsRimToTheEnd()
        {
            foreach (var kind in new[] { NumberKind.Dealt, NumberKind.Taken, NumberKind.Healed, NumberKind.Total })
            {
                var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
                var target = kind == NumberKind.Dealt ? desk.Fight.Figures.First(f => f.IsEnemy).Unit.Index : 0;
                var numbers = desk.Overlay.Numbers;
                numbers.Show(kind, target, 1234, HitFlags.None, 0);
                double went = -1, last = 0;
                for (var now = 6d; ; now += .25)
                {
                    numbers.Draw(desk.Field, now);
                    var shown = numbers.Shown.ToArray();
                    if (shown.Length == 0) break;
                    var group = shown.Single().Group;
                    var word = group.Marks.Single(m => m.On && m.Kind == PieceKind.Word);
                    var role = Desk.Look.Role(word.Role);
                    double Seen(string color) => Light(Desk.Look.Color(color), group.Alpha);
                    Assert.GreaterOrEqual((Seen(word.WordColor == "" ? role.Color : word.WordColor) + .05) / (Seen(role.Outline) + .05), 4.5, $"{kind} at {now}");
                    if (went < 0 && (group.Alpha < 1 || group.Scale < (kind == NumberKind.Total ? 1.3f : 1))) went = now;
                    last = now;
                }
                Assert.IsTrue(went > 0 && last - went <= 5, $"{kind}: {went} to {last}");
            }

            // Over white, so solid, as light as WCAG counts it.
            static double Light(Paint color, float alpha)
            {
                double One(int at)
                {
                    var c = 1 - alpha + alpha * Convert.ToInt32(color.Hex.Substring(at, 2), 16) / 255d;
                    return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
                }
                return .2126 * One(1) + .7152 * One(3) + .0722 * One(5);
            }
        }

        /// <summary>By hand, so that every case is there: a critical and a super critical, weak and resisted, a joined one and nine at once.</summary>
        [Test]
        public void EveryKindOfNumberHasItsShape()
        {
            var shapes = new List<string>();
            foreach (var flags in new[] { HitFlags.None, HitFlags.Critical, HitFlags.Critical | HitFlags.SuperCritical, HitFlags.ElementStrong, HitFlags.ElementWeak, HitFlags.Critical | HitFlags.ElementStrong, HitFlags.Missed })
            {
                var desk = new Desk(Fights.Start(1));
                desk.Overlay.Numbers.Show(flags == HitFlags.Missed ? NumberKind.Missed : NumberKind.Dealt, 4, flags == HitFlags.Missed ? 0 : 1234, flags, 0);
                shapes.Add(Shape(desk.Overlay.Numbers.Shown.Single().Group));
            }
            CollectionAssert.AllItemsAreUnique(shapes);
            StringAssert.Contains("icon_star icon_star", shapes[2], "a super critical carries both flags");

            var numbers = new Desk(Fights.Start(1)).Overlay.Numbers;
            numbers.Show(NumberKind.Dealt, 4, 100, HitFlags.None, 0);
            numbers.Show(NumberKind.Dealt, 4, 50, HitFlags.Critical, 9);
            Assert.AreEqual((150L, HitFlags.Critical), numbers.Shown.Select(n => (n.Sum, n.Flags)).Single());
            for (var i = 0; i < 9; i++) numbers.Show(i % 2 == 0 ? NumberKind.Dealt : NumberKind.Healed, 5, 5, HitFlags.None, 9 + i * 10);
            Assert.AreEqual(4, numbers.Shown.Count(), "three rows at each target, and none on another");
            numbers = new Desk(Fights.Start(1)).Overlay.Numbers;
            numbers.Show(NumberKind.Dealt, 4, 150, HitFlags.Critical, 9);
            numbers.Show(NumberKind.Dealt, 4, 7, HitFlags.None, 18.5);
            Assert.AreEqual(2, numbers.Shown.Count(), "0.3 s are over");
            for (var i = 0; i < 4; i++) numbers.Show(NumberKind.Healed, i, 5, HitFlags.None, 18.5);
            numbers.Show(NumberKind.Total, 4, 9999, HitFlags.None, 18.5);
            for (var i = 0; i < 4; i++) numbers.Show(NumberKind.Taken, i, 5, HitFlags.None, 18.5);
            Assert.AreEqual(8, numbers.Shown.Count());
            Assert.IsTrue(numbers.Shown.Any(n => n.Kind == NumberKind.Total) && numbers.Shown.Any(n => n.Flags == HitFlags.Critical), "what matters is not pushed out by what does not");
        }

        [Test]
        public void EndScreens()
        {
            // Won: the party stands, the word comes and goes, the light goes down, the results.
            var desk = new Desk(Fights.Start(1));
            var sums = new long[4, Tally.Counts];
            desk.Fight.Ticked += () =>
            {
                for (var i = 0; i < desk.Fight.Events.Count; i++)
                {
                    var e = desk.Fight.Events[i];
                    var isHurt = e.Type == BattleEventType.Hit || e.Type == BattleEventType.DamageOverTime;
                    if (isHurt && e.Source >= 0 && e.Source < 4) sums[e.Source, 0] += e.Amount;
                    if (isHurt && e.Target >= 0 && e.Target < 4) sums[e.Target, 1] += e.Amount;
                    if (e.Type == BattleEventType.Healed && e.Source >= 0 && e.Source < 4) sums[e.Source, 2] += e.Amount;
                    if (e.Type == BattleEventType.BreakDamaged && e.Source >= 0 && e.Source < 4) sums[e.Source, 3] += e.Amount;
                }
            };
            var phases = new List<(EndPhase, float)>();
            var clock = 0f;
            desk.Overlay.End.Changed += p => phases.Add((p, clock));
            desk.Until(() => desk.Fight.IsOver);
            Assert.AreEqual(BattleOutcome.Victory, desk.Fight.State.Outcome);
            var hash = desk.Fight.Hash;
            var sawWord = false;
            for (; clock < 10; clock += Fights.Picture)
            {
                desk.Picture();
                if (desk.Overlay.End.Phase == EndPhase.Word) sawWord |= desk.Group("Victory/1").On && desk.Group("Victory/7").On;
                Assert.IsFalse(desk.Group("Defeat/1").On);
            }
            CollectionAssert.AreEqual(new[] { EndPhase.Standing, EndPhase.Word, EndPhase.Darkening, EndPhase.Results }, phases.Select(p => p.Item1));
            Assert.AreEqual(2.2f, phases[1].Item2 - phases[0].Item2, .1f);
            Assert.AreEqual(2.45f, phases[2].Item2 - phases[1].Item2, .1f); // 0.6 to come, 1.2 there, 0.65 to go letter by letter, as in the recording
            Assert.AreEqual(2.3f, phases[3].Item2 - phases[2].Item2, .1f);
            Assert.IsTrue(sawWord);
            Assert.AreEqual(hash, desk.Fight.Hash, "the field is frozen");

            // The four sums of each unit, from the events alone, on both pages.
            var pages = new Pages(desk.Overlay, "The Fire Giant", 5);
            foreach (var page in new[] { pages.Results(desk.Page("results")), pages.Paused(desk.Page("paused")) })
            {
                var parts = page.Elements.ToDictionary(e => e.Id);
                foreach (Count what in Enum.GetValues(typeof(Count)))
                {
                    Assert.IsTrue(pages.Tapped(Pages.Tab + what, (id, change) => change(parts[id])));
                    pages.Pass(Pages.RunSeconds, (id, change) => change(parts[id])); // the sums have run up
                    Assert.AreEqual(Pages.Tab + what, parts.Values.Single(e => e.State == State.Selected).Id);
                    for (var i = 0; i < 4; i++) Assert.AreEqual(sums[i, (int)what], desk.Overlay.Tally.Of(i, what));
                    // The best first, with a star, and each row belongs to one unit altogether.
                    var order = Enumerable.Range(0, 4).OrderByDescending(i => sums[i, (int)what]).ToArray();
                    for (var row = 0; row < 4; row++)
                    {
                        var id = "Row " + (row + 1);
                        Assert.AreEqual(sums[order[row], (int)what].ToString("#,0"), parts[id + "/Bar"].Text2);
                        Assert.AreEqual(desk.Words.NameOf(desk.Overlay.Mine[order[row]].Id), parts[id + "/Bar"].Text);
                        Assert.AreEqual("face" + (order[row] == 0 ? "" : "" + (order[row] + 1)), parts[id + "/Face"].Art);
                        Assert.AreEqual(desk.Overlay.Mine[order[row]].Unit.Config.Element.ToString().ToLowerInvariant(), parts[id + "/Element"].Icon);
                    }
                    Assert.AreEqual(1f, parts["Row 1/Bar"].Value, what + ": the best one is full");
                    Assert.AreEqual("star", parts["Row 1/Best"].Tint);
                }
                Assert.IsFalse(pages.Tapped(Pages.Leave, (_, _) => Assert.Fail()));
            }
            Assert.AreEqual("Victory", pages.Results(desk.Page("results")).Elements.Single(e => e.Id == "Title").Text);
        }

        [Test]
        public void DefeatAndContinue()
        {
            var desk = Lost();
            desk.Overlay.End.MayContinue = true;
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Offer);
            Assert.IsTrue(desk.Group("End").On);
            var pages = new Pages(desk.Overlay, "x", 5);
            var parts = pages.Offer(desk.Page("offer")).Elements.ToDictionary(e => e.Id);
            StringAssert.Contains("5 Crystals", parts["Box"].Text2);
            Assert.AreEqual("5", parts[Pages.StandUp].Text2);
            var end = desk.Overlay.End;

            // Nothing happens before the server said yes, and a no brings the offer back.
            Assert.IsTrue(end.Ask());
            Assert.IsFalse(end.Ask(), "one request, however often somebody taps");
            pages.ShowOffer((id, change) => change(parts[id]));
            Assert.AreEqual((State.Loading, State.Disabled), (parts[Pages.StandUp].State, parts[Pages.GiveUp].State));
            desk.Rest(2);
            Assert.AreEqual((EndPhase.Asking, BattleOutcome.Defeat), (end.Phase, desk.Fight.State.Outcome));
            end.Refused();
            pages.ShowOffer((id, change) => change(parts[id]));
            Assert.AreEqual(State.Normal, parts[Pages.StandUp].State);
            StringAssert.Contains("Nothing was paid", parts["Box"].Text2);

            // Yes: everybody stands again, and the sums go on.
            var taken = desk.Overlay.Tally.Of(0, Count.Taken);
            Assert.Greater(taken, 0);
            end.Ask();
            desk.Fight.Press(BattleInput.Continue(0, 0));
            desk.Rest(.2f);
            Assert.AreEqual((EndPhase.Fighting, BattleOutcome.Running), (end.Phase, desk.Fight.State.Outcome));
            Assert.IsFalse(desk.Group("End").On);
            Assert.IsTrue(desk.Overlay.Cards.All(c => !c.IsDead));
            Assert.GreaterOrEqual(desk.Overlay.Tally.Of(0, Count.Taken), taken);
            Assert.IsFalse(desk.Fight.Inputs.Any(i => i.Action == InputAction.Continue), "the server writes it down itself");

            // Given up, or nobody can take the crystals: the results.
            desk = Lost();
            desk.Overlay.End.MayContinue = true;
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Offer);
            desk.Overlay.End.GiveUp();
            Assert.AreEqual(EndPhase.Results, desk.Overlay.End.Phase);
            desk = Lost();
            var offered = false;
            desk.Overlay.End.Changed += p => offered |= p == EndPhase.Offer;
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Results);
            Assert.IsFalse(offered);

            // In a hurry: a tap goes on, but not the last tap of the fight itself.
            desk = Lost();
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Standing);
            desk.Overlay.TapAnywhere();
            Assert.AreEqual(EndPhase.Standing, desk.Overlay.End.Phase);
            desk.Rest(EndFlow.DeafSeconds + .1f);
            desk.Overlay.TapAnywhere();
            Assert.AreEqual(EndPhase.Word, desk.Overlay.End.Phase);
        }

        /// <summary>A finger on a button, a card or an item means that one. Anywhere else it is a tap on the field.</summary>
        [Test]
        public void OnlyAFreePlaceIsTheField()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Rest(.1f);
            var taps = 0;
            desk.Overlay.FieldTapped += () => taps++;
            int free = 0, taken = 0;
            for (var x = 20f; x < 1080; x += 40)
                for (var y = 20f; y < 1860; y += 40)
                {
                    var before = taps;
                    desk.Overlay.TapAnywhere(x, y);
                    var isFree = desk.Overlay.Under(x, y).Kind == PlaceKind.None;
                    Assert.AreEqual(isFree ? 1 : 0, taps - before, $"{x} {y}");
                    if (isFree) free++;
                    else taken++;
                }
            Assert.IsTrue(free > 100 && taken > 100, $"{free} {taken}");
        }

        /// <summary>One id for one defeat: whatever is lost on the way, the server can tell a new try from a new wish.</summary>
        [Test]
        public void NobodyPaysTwiceForOneDefeat()
        {
            var desk = Lost();
            var end = desk.Overlay.End;
            end.MayContinue = true;
            desk.Until(() => end.Phase == EndPhase.Offer);
            var id = end.RequestId;
            Assert.IsNotEmpty(id);

            // No answer: after a while the buttons work again, the text does not claim to know, and the next try has the same id.
            Assert.IsTrue(end.Ask());
            Assert.AreEqual((id, 1), (end.RequestId, end.Try));
            desk.Rest(EndFlow.AnswerSeconds - .5f);
            Assert.AreEqual(EndPhase.Asking, end.Phase);
            desk.Rest(1);
            Assert.AreEqual((EndPhase.Offer, true, false), (end.Phase, end.IsLate, end.Failed));
            var parts = new Pages(desk.Overlay, "x", 5).Offer(desk.Page("offer")).Elements.ToDictionary(e => e.Id);
            StringAssert.Contains("never pay twice", parts["Box"].Text2);
            StringAssert.DoesNotContain("Nothing was paid", parts["Box"].Text2);
            Assert.IsTrue(end.Ask());
            Assert.AreEqual((id, 2), (end.RequestId, end.Try));

            // The old no does not end the new try. A net that broke says nothing about the crystals. A plain no does.
            Assert.IsFalse(end.Answered(id, 1, false));
            Assert.AreEqual(EndPhase.Asking, end.Phase);
            Assert.IsFalse(end.Answered(id, 2, null));
            Assert.AreEqual((EndPhase.Offer, true, false), (end.Phase, end.IsLate, end.Failed));
            end.Ask();
            Assert.IsFalse(end.Answered(id, 3, false));
            Assert.AreEqual((EndPhase.Offer, false, true), (end.Phase, end.IsLate, end.Failed));

            // A yes that comes after the player gave up waiting was paid, so it counts.
            end.GiveUp();
            Assert.IsTrue(end.Answered(id, 1, true));
            desk.Fight.Press(BattleInput.Continue(0, 0));
            desk.Rest(.2f);
            Assert.AreEqual(EndPhase.Fighting, end.Phase);
            Assert.IsFalse(end.Answered(id, 2, true), "it runs already");

            // The next defeat is another one, and the old yes is not for it.
            desk.Until(() => end.Phase == EndPhase.Offer);
            Assert.AreNotEqual(id, end.RequestId);
            Assert.AreEqual((0, false, false), (end.Try, end.IsLate, end.Failed));
            Assert.IsFalse(end.Answered(id, 2, true));
            Assert.AreEqual(EndPhase.Offer, end.Phase);
        }

        /// <summary>From 0, fast at first and slower to the end, in 0.8 to 1 s, and again for each tab.</summary>
        [Test]
        public void TheSumsRunUp()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Rest(12);
            var pages = new Pages(desk.Overlay, "x", 5);
            var parts = pages.Paused(desk.Page("paused")).Elements.ToDictionary(e => e.Id);
            void Change(string id, Action<Element> change) => change(parts[id]);
            long Number() => long.Parse(parts["Row 1/Bar"].Text2!.Replace(",", ""));
            foreach (var what in new[] { Count.Dealt, Count.Taken })
            {
                if (what != Count.Dealt) pages.Tapped(Pages.Tab + what, Change);
                var all = desk.Overlay.Tally.MostOf(desk.Overlay.Mine, what);
                Assert.Greater(all, 500);
                Assert.AreEqual((0L, 0f), (Number(), parts["Row 1/Bar"].Value));
                var (seconds, before, step) = (0f, 0L, long.MaxValue);
                while (Number() < all)
                {
                    pages.Pass(.1f, Change);
                    seconds += .1f;
                    Assert.LessOrEqual(Number() - before, step, "it gets slower");
                    (step, before) = (Number() - before, Number());
                    Assert.Less(seconds, 3);
                }
                Assert.AreEqual(.9f, seconds, .11f);
                Assert.AreEqual(1f, parts["Row 1/Bar"].Value);
                Assert.AreEqual(all, Number());
                var calls = 0;
                pages.Pass(1, (_, _) => calls++);
                Assert.AreEqual(0, calls, "then nothing moves");
            }
            Assert.Greater(parts["Row 1/Best"].Rect.X, parts["Row 1/Bar"].Rect.Right, "the mark of the best one stands at the right end of its row");
        }

        /// <summary>A server that says the taps later than they were made. Two units of the four are the player's.</summary>
        private sealed class Slow : IFightSource
        {
            private readonly List<BattleInput> _inputs = new List<BattleInput>();
            private readonly List<BattleInput> _under = new List<BattleInput>();

            public int Tick { get; private set; }
            public IReadOnlyList<BattleInput> Inputs => _inputs;
            public ulong? HashAfter(int tick) => null;
            public void Begins(Fight fight) { }
            public void Press(BattleInput input) => _under.Add(input);
            public void Pass(float seconds) => Tick++;
            public void Differs(int tick) => throw new InvalidOperationException("tick " + tick);

            public void LetArrive()
            {
                foreach (var one in _under) _inputs.Add(new BattleInput(Tick + 1, one.PlayerSlot, one.UnitSlot, one.Action, one.TargetSlot));
                _under.Clear();
            }

            public void Lose() => _under.Clear();
        }

        /// <summary>What was tapped stands there at once and does not fall back until it has come, however long that takes within reason. When it never comes, the button says how it is.</summary>
        [Test]
        public void AutoDoesNotFlickerOnTheWayToTheServer([Values(false, true)] bool isLost)
        {
            var plain = Fights.Start(1, s => Fights.WithoutAuto(s) with { Players = Fights.WithoutAuto(s).Players.Select((p, i) => p with { PlayerSlot = i / 2, UnitSlot = i % 2 }).ToArray() });
            var server = new Slow();
            var desk = new Desk(new Fight(plain.Rules, plain.Setup, plain.Seed, plain.Figures.Select(f => f.Id).ToArray(), new[] { 1 }, server), 0, 1);
            void Watch(int pictures, bool isOn, string why)
            {
                for (var i = 0; i < pictures; i++)
                {
                    desk.Picture(1f / SimInfo.TicksPerSecond);
                    Assert.AreEqual(isOn, desk.Overlay.IsAuto, why + ", picture " + i);
                }
            }

            Watch(10, false, "at the start");
            Tap(desk, "Auto");
            Watch(60, true, "on its way");
            if (isLost)
            {
                server.Lose();
                desk.Rest(3);
                Assert.IsFalse(desk.Overlay.IsAuto);
                return;
            }
            server.LetArrive();
            Watch(60, true, "it has come");
            Assert.IsTrue(desk.Overlay.Mine.All(f => f.Unit.Auto[AutoSlot.Skill] == AutoMode.On));
            Tap(desk, "Auto");
            Watch(60, false, "off again");
            server.LetArrive();
            Watch(60, false, "for good");
        }

        /// <summary>
        /// Run 52077061389: a fight of the server waits for no opening, so its first tick was played before the overlay had seen the glass, and
        /// that was a fault in every picture. Whatever happened until then is there with the first picture.
        /// </summary>
        [Test]
        public void TheFightGoesOnBeforeTheGlassIsThere()
        {
            var server = new Slow();
            var desk = Unfitted(server, Fights.WithoutAuto);
            desk.Fight.Pass(Tick);
            Assert.AreEqual(1, desk.Fight.State.Tick, "one tick before the first picture");
            desk.Fit();
            Assert.IsFalse(desk.Overlay.IsAuto);
            Assert.IsFalse(desk.Group("Auto")["/On"].On);

            // Auto comes on, and an item and a hit are seen, all before the glass.
            server = new Slow();
            desk = Unfitted(server, Fights.WithoutAuto);
            var early = desk.Overlay;
            foreach (var figure in early.Mine)
                for (var slot = AutoSlot.Skill; slot <= AutoSlot.Equip3; slot++) desk.Fight.Press(BattleInput.SetAuto(0, 0, figure.Unit.Setup.UnitSlot, slot, AutoMode.On));
            server.LetArrive();
            var used = new List<(int Unit, int Row)>();
            var events = desk.Fight;
            events.Ticked += () =>
            {
                for (var i = 0; i < events.Events.Count; i++)
                    if (events.Events[i] is { Type: BattleEventType.ActionStarted } e && e.Source < 4 && e.Kind >= (int)ActionSlot.Equip1 && e.Kind <= (int)ActionSlot.Equip3) used.Add((e.Source, e.Kind - (int)ActionSlot.Equip1));
            };
            for (var i = 0; i < 3000 && (used.Count == 0 || desk.Fight.Strikes.Count == 0 || desk.Fight.Clock.Time - desk.Fight.Strikes[^1].Since > 1); i++) desk.Fight.Pass(Tick);
            Assert.IsNotEmpty(used);
            desk.Fit();
            Assert.IsTrue(desk.Overlay.IsAuto);
            Assert.IsTrue(desk.Group("Auto")["/On"].On);
            var numbers = desk.Overlay.Numbers.Shown.ToArray();
            Assert.IsNotEmpty(numbers);
            Assert.IsTrue(numbers.All(n => n.Group.On && desk.Overlay.Sheet.Groups.Contains(n.Group)));
            Assert.IsTrue(used.Any(u => desk.Group($"Used {u.Unit + 1}.{u.Row + 1}").On), "the name of the item");
            desk.Rest(1);
        }

        [Test]
        public void TheLastBattleBeginsBeforeTheGlassIsThere()
        {
            var desk = Unfitted(new Slow(), Fights.WithALastingBoss);
            for (var i = 0; i < 20000 && desk.Fight.State.Wave < desk.Fight.State.WaveCount - 1; i++) desk.Fight.Pass(Tick);
            Assert.AreEqual(desk.Fight.State.WaveCount - 1, desk.Fight.State.Wave);
            desk.Fit();
            var seen = 0f;
            for (var i = 0; i < 6 * SimInfo.TicksPerSecond; i++)
            {
                desk.Picture(Tick);
                if (desk.Group("Last/1").On) seen += Tick;
            }
            Assert.AreEqual(1.55f, seen, .1f);
        }

        /// <summary>The glass is made anew when somebody turns a tablet. The fight does not begin anew: an Arts that runs still says what it did in all.</summary>
        [Test]
        public void ATurnedGlassForgetsNoNumbers()
        {
            var (still, turned) = (new Desk(Fights.Start(1)), new Desk(Fights.Start(1)));
            (NumberKind, int, long, HitFlags)[] Shown(Desk desk) => desk.Overlay.Numbers.Shown.Select(n => (n.Kind, n.Target, n.Sum, n.Flags)).ToArray();
            var runs = new HashSet<int>();
            bool begins = false, ends = false, isTurned = false;
            turned.Fight.Ticked += () =>
            {
                for (var i = 0; i < turned.Fight.Events.Count; i++)
                {
                    var e = turned.Fight.Events[i];
                    if (e.Type == BattleEventType.ActionStarted && e.Source < 4 && e.Kind >= (int)ActionSlot.Arts && e.Kind <= (int)ActionSlot.SuperArts) runs.Add(e.ActionSerial);
                    if (e.Type == BattleEventType.Hit && runs.Contains(e.ActionSerial)) begins = true;
                    if (e.Type == BattleEventType.ActionFinished && runs.Contains(e.ActionSerial) && isTurned) ends = true;
                }
            };
            for (var i = 0; i < 1200 * 60 && !ends; i++)
            {
                still.Picture();
                turned.Picture();
                if (begins && !isTurned)
                {
                    isTurned = true;
                    turned.Fit();
                    Assert.IsTrue(turned.Overlay.Numbers.Shown.All(n => n.Group.On && turned.Overlay.Sheet.Groups.Contains(n.Group)));
                }
                CollectionAssert.AreEqual(Shown(still), Shown(turned), "picture " + i);
                foreach (var plate in still.Overlay.Sheet.Groups.Where(g => g.Id.StartsWith("Used ", StringComparison.Ordinal))) Assert.AreEqual(plate.On, turned.Group(plate.Id).On, plate.Id);
            }
            Assert.IsTrue(ends);
            Assert.IsTrue(turned.Overlay.Numbers.Shown.Any(n => n.Kind == NumberKind.Total && n.Sum > 0));
        }

        private const float Tick = 1f / SimInfo.TicksPerSecond;

        /// <summary>As the scene has it in its first picture: the overlay is made, and no glass is known yet.</summary>
        private static Desk Unfitted(IFightSource server, Func<BattleSetup, BattleSetup>? change = null)
        {
            var plain = Fights.Start(1, change);
            return new Desk(new Fight(plain.Rules, plain.Setup, plain.Seed, plain.Figures.Select(f => f.Id).ToArray(), new[] { 1 }, server), isFitted: false);
        }

        /// <summary>Alone in a raid all four are his, and still the server runs it: no pause, no speed, no Continue.</summary>
        [Test]
        public void AloneInAFightOfTheServerIsNotSolo()
        {
            var plain = Fights.Start(1);
            var desk = new Desk(new Fight(plain.Rules, plain.Setup, plain.Seed, plain.Figures.Select(f => f.Id).ToArray(), new[] { 1, 2 }, new Slow()));
            desk.Rest(.2f);
            Assert.AreEqual(4, desk.Overlay.Mine.Count);
            Assert.IsFalse(desk.Overlay.Hands.IsSolo);
            Assert.IsFalse(desk.Group("Speed").On);
            Assert.AreEqual("Menu", new Pages(desk.Overlay, "x", 5).Paused(desk.Page("paused")).Elements.Single(e => e.Id == "Title").Text);
        }

        [Test]
        public void AutoAndSpeed()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            Assert.IsFalse(desk.Overlay.IsAuto);
            Tap(desk, "Auto");
            desk.Rest(.1f);
            Assert.IsTrue(desk.Overlay.IsAuto);
            foreach (var unit in desk.Fight.State.Units.Take(4))
                for (var slot = AutoSlot.Skill; slot <= AutoSlot.Equip3; slot++) Assert.AreEqual(AutoMode.On, unit.Auto[slot]);
            Assert.IsTrue(desk.Group("Auto")["/On"].On);
            Tap(desk, "Auto");
            desk.Rest(.1f);
            Assert.IsFalse(desk.Overlay.IsAuto);
            Tap(desk, "Speed");
            desk.Picture();
            Assert.AreEqual((2, "2x"), (desk.Fight.Clock.Speed, desk.Group("Speed")["/Label"].Text));
            var asked = 0;
            desk.Overlay.MenuAsked += () => asked++;
            Tap(desk, "Menu");
            Assert.AreEqual(1, asked);
        }

        /// <summary>The words of the way: the stage at the start, the line between two battles, the last battle.</summary>
        [Test]
        public void TheWayFromBattleToBattle()
        {
            var desk = new Desk(FightOrder.Test(Fights.Config, 1).Start(Fights.Config));
            desk.Rest(.5f);
            Assert.IsTrue(desk.Group("Opening").On);
            Assert.AreEqual("Fire Giant", desk.Group("Opening")["/Stage"].Text);
            for (var wave = 1; wave < 3; wave++)
            {
                desk.Until(() => desk.Fight.Moment.Kind == MomentKind.Between);
                var from = 1e9f;
                var seconds = 0f;
                var sawLast = 0f;
                var darkest = 0f;
                while (desk.Fight.Moment.Kind == MomentKind.Between || seconds < 5)
                {
                    desk.Picture();
                    seconds += Fights.Picture;
                    darkest = Math.Max(darkest, desk.Group("Dark").Alpha);
                    if (desk.Group("Last/1").On) sawLast += Fights.Picture;
                    if (!desk.Group("Way").On) continue;
                    Assert.AreEqual("Battle " + (wave + 1) + "/3", desk.Group("Way")["/Count"].Text);
                    var x = desk.Group("Way")["/Mark"].Box.X;
                    Assert.LessOrEqual(x, from, "from the right to the left, as the party walks");
                    from = x;
                }
                Assert.Greater(darkest, .9f);
                Assert.IsFalse(desk.Group("Dark").On);
                Assert.AreEqual(wave == 2 ? 1.55f : 0, sawLast, .1f);
            }
        }

        /// <summary>Somebody who only taps what is bright and flicks up the card that shows a word, on the clock of the player, from the first picture on.</summary>
        [Test]
        public void ANewPlayerCanCastArtsWithinAMinute()
        {
            for (ulong seed = 1; seed <= 5; seed++)
            {
                var desk = new Desk(FightOrder.Test(Fights.Config, seed).Start(Fights.Config));
                desk.Overlay.Draw(0);
                if (desk.Overlay.IsAuto) Tap(desk, "Auto");
                float seconds = 0, shown = -1;
                var cast = false;
                desk.Fight.Ticked += () =>
                {
                    for (var i = 0; i < desk.Fight.Events.Count; i++)
                    {
                        var e = desk.Fight.Events[i];
                        cast |= e.Type == BattleEventType.ActionStarted && e.Source >= 0 && e.Source < 4 && e.Kind >= (int)ActionSlot.Arts && e.Kind <= (int)ActionSlot.SuperArts;
                    }
                };
                for (var picture = 0; !cast; picture++)
                {
                    desk.Picture();
                    seconds += Fights.Picture;
                    Assert.Less(seconds, 60f, "seed {0}", seed);
                    var ready = desk.Overlay.Cards.FirstOrDefault(c => c.Level > 0);
                    if (ready != null && shown < 0) shown = seconds;
                    if (picture % 60 != 0) continue; // one thing a second
                    if (ready != null && seconds > shown + 3) // time to see it
                    {
                        var box = ready.Group.Box;
                        desk.Overlay.Gestures.Down(1, box.MiddleX, box.MiddleY);
                        desk.Overlay.Gestures.Move(1, box.MiddleX, box.MiddleY - 100);
                        desk.Overlay.Gestures.Up(1, box.MiddleX, box.MiddleY - 100);
                    }
                    else if (desk.Overlay.Cards.FirstOrDefault(c => c.IsReady) is { } bright) Tap(desk, bright.Group.Id);
                }
                TestContext.Out.WriteLine("seed {0}: the word after {1:0} s, the first Arts after {2:0} s", seed, shown, seconds);
            }
        }

        /// <summary>60 pictures each second on a phone: what is drawn again and again leaves nothing behind for the garbage collector.</summary>
        [Test]
        public void DrawingMakesNoGarbage()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithALastingBoss));
            desk.Until(() => desk.Overlay.Bosses[0].IsShown);
            desk.Rest(3);
            long made = 0, pictures = 0;
            for (var i = 0; i < 1200 && !desk.Fight.IsOver; i++)
            {
                desk.Fight.Pass(Fights.Picture);
                var before = GC.GetAllocatedBytesForCurrentThread();
                desk.Overlay.Draw(Fights.Picture);
                made += GC.GetAllocatedBytesForCurrentThread() - before;
                pictures++;
            }
            Assert.Greater(pictures, 300);
            Assert.Less(made / pictures, 8, "bytes for each picture");
        }

        [Test]
        public void EveryTextIsThere()
        {
            var texts = Fights.Texts();
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()!).ToArray();
            foreach (var id in ids.Where(i => !i.EndsWith("."))) Assert.Contains(id, texts.TextIds.ToArray());
            foreach (StatKind kind in Enum.GetValues(typeof(StatKind))) Assert.Contains(TextIds.StatOf + kind, texts.TextIds.ToArray());
            foreach (StatusKind kind in Enum.GetValues(typeof(StatusKind))) Assert.Contains(TextIds.StateOf + kind, texts.TextIds.ToArray());
            var words = new FightWords(texts, Fights.Config);
            foreach (var unit in Fights.Config.Tables.UnitTable.All) Assert.IsNotEmpty(words.NameOf(unit.Id));
            foreach (var enemy in Fights.Config.Tables.EnemyTable.All) Assert.IsNotEmpty(words.NameOf(enemy.Id));
            foreach (var stage in Fights.Config.Tables.StageTable.All) Assert.IsNotEmpty(words.NameOfStage(stage.Id));
        }

        /// <summary>A fight of the Arena is on no stage of the config.</summary>
        [Test]
        public void TheArenaHasItsName()
        {
            var texts = Fights.Texts();
            Assert.AreEqual(texts.Text("arena.title"), new FightWords(texts, Fights.Config).NameOfStage(ArenaSetup.StageId));
        }

        [Test]
        public void AStageThatNobodyKnowsIsNoticed() => Assert.Throws<InvalidOperationException>(() => new FightWords(Fights.Texts(), Fights.Config).NameOfStage("arena_2"));

        /// <summary>A party of paper against the shipped enemies.</summary>
        private static Desk Lost()
        {
            var desk = new Desk(Fights.Start(1, s => s with { Players = s.Players.Select(p => p with { Unit = p.Unit with { MaxHealth = 60, Attack = 1 } }).ToArray() }));
            desk.Until(() => desk.Fight.IsOver);
            Assert.AreEqual(BattleOutcome.Defeat, desk.Fight.State.Outcome);
            return desk;
        }

        private static AutoRule UnderHealth(long bp) => new AutoRule { Condition = AutoCondition.OwnHealthUnder, Value = bp, Action = ActionSlot.Skill };

        private static string Shape(Group g) => string.Join(" ", g.Marks.Where(m => m.On).Select(m =>
            m.Kind == PieceKind.Picture ? m.Picture : m.Id.EndsWith("/Word") ? m.Text : m.Role + (m.Text.EndsWith("!!") ? "!!" : m.Text.EndsWith("!") ? "!" : "")));

        private static string Reading(Desk desk) => string.Join("\n", desk.Group("Reading").Marks.Where(m => m.Kind == PieceKind.Word).Select(m => m.Text));

        private static void Tap(Desk desk, string id)
        {
            var box = desk.Overlay.Sheet.Groups.Single(g => g.Id == id).Box;
            desk.Overlay.Gestures.Down(9, box.MiddleX, box.MiddleY);
            desk.Overlay.Gestures.Up(9, box.MiddleX, box.MiddleY);
        }
    }
}
