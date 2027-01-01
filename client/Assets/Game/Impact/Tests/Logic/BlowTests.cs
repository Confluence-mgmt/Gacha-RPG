using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>Which sound a blow takes, how loud, and by which voice.</summary>
    public sealed class BlowTests
    {
        private static List<SoundAsk> Strike(StrikeKind kind, Element element, int times, bool together = false)
        {
            var stage = Stage.Quiet();
            var heard = new List<SoundAsk>();
            for (var i = 0; i < times; i++)
            {
                stage.Show.Strike(kind, 0, stage.Enemy.Unit.Index, element);
                if (together && i + 1 < times) continue;
                stage.Fight.Pass(Stage.Picture);
                stage.Show.Draw(Stage.Picture);
                while (stage.Show.TakeSound(out var ask)) heard.Add(ask);
            }
            return heard;
        }

        /// <summary>In one fight the same Skill sounded 123 times.</summary>
        [Test]
        public void NeverTheSameTwice()
        {
            var heard = Strike(StrikeKind.Skill, Element.Water, 60);
            Assert.AreEqual(60, heard.Count);
            for (var i = 1; i < heard.Count; i++)
            {
                Assert.AreNotEqual(heard[i - 1].Version, heard[i].Version);
                Assert.Greater(Math.Abs(heard[i - 1].Pitch - heard[i].Pitch) + Math.Abs(heard[i - 1].Loud - heard[i].Loud), .0005f);
            }
            Assert.AreEqual(4, heard.Select(h => h.Version).Distinct().Count());
        }

        [TestCase(Element.Fire, "skill_fire", "arts_fire")]
        [TestCase(Element.Dark, "skill_dark", "arts_dark")]
        [TestCase(Element.Neutral, "skill_neutral", "arts_neutral")]
        public void EachElementHasItsOwn(Element element, string skill, string arts)
        {
            Assert.AreEqual(skill, Strike(StrikeKind.Skill, element, 1).Single().Family);
            Assert.AreEqual(arts, Strike(StrikeKind.Arts, element, 1).Single().Family);
        }

        /// <summary>A whole group is hit at once: two are heard and not five, and a small one never takes the voice of a great one.</summary>
        [Test]
        public void ManyAtOnceAreNotMud()
        {
            var stage = Stage.Quiet();
            var desk = new BlowDesk(new Mix(), (_, _) => 1);
            for (var i = 0; i < 6; i++) stage.Show.Strike(StrikeKind.Skill, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Show.Strike(StrikeKind.Arts, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Fight.Pass(Stage.Picture);
            stage.Show.Draw(Stage.Picture);
            desk.Begin(stage.Show, Stage.Picture, 1);
            var heard = new List<Sound>();
            while (desk.Take(stage.Show, out var ask, out _)) heard.Add(ask.Sound);
            Assert.AreEqual(VoicePool.MostSame, heard.Count(s => s == Sound.Skill));
            Assert.AreEqual(1, heard.Count(s => s == Sound.Arts));
        }

        /// <summary>What has no file is no error and takes no voice.</summary>
        [Test]
        public void WithoutAFileItIsSilent()
        {
            var stage = Stage.Quiet();
            var desk = new BlowDesk(new Mix(), (_, _) => 0);
            stage.Show.Strike(StrikeKind.Skill, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Next();
            desk.Begin(stage.Show, Stage.Picture, 1);
            Assert.IsFalse(desk.Take(stage.Show, out _, out _));
        }

        /// <summary>An Arts makes room for itself, by its loudness on the slider, and with the effects at zero the music does not duck under what nobody hears.</summary>
        [TestCase(StrikeKind.Arts, 1f)]
        [TestCase(StrikeKind.Arts, .5f)]
        [TestCase(StrikeKind.Arts, 0f)]
        [TestCase(StrikeKind.Break, 1f)]
        [TestCase(StrikeKind.Break, 0f)]
        public void AHeavyBlowMakesRoomOnlyWhenItIsHeard(StrikeKind kind, float volume)
        {
            var stage = Stage.Quiet();
            var mix = new Mix();
            var desk = new BlowDesk(mix, (_, _) => 1);
            stage.Show.Strike(kind, 0, stage.Enemy.Unit.Index, Element.Fire);
            var (heard, voice) = (0, -1);
            for (var t = 0f; t < .4f; t += Stage.Picture)
            {
                stage.Fight.Pass(Stage.Picture);
                stage.Show.Draw(Stage.Picture);
                desk.Begin(stage.Show, Stage.Picture, volume);
                while (desk.Take(stage.Show, out var ask, out var at))
                {
                    (heard, voice) = (heard + 1, at);
                    Assert.AreEqual(ask.Loud * mix.Loud(BlowSounds.BusOf(ask.Sound)) * volume, desk.Loud(at), .0001f, "the slider");
                }
                mix.Tick(Stage.Picture * 1000);
                var isDown = heard > 0 && volume > 0;
                Assert.AreEqual(isDown, mix.Loud(Bus.Music) < .45f, "the music");
                Assert.AreEqual(isDown, mix.Loud(Bus.Blows) < .45f, "the ordinary blows");
                if (t < .2f) Assert.AreEqual(isDown, mix.Loud(Bus.Menu) < .6f, "the menu");
                if (!isDown) Assert.AreEqual(1, mix.Loud(Bus.Music));
            }
            Assert.AreEqual(volume > 0 ? 1 : 0, heard);
            if (heard == 0) Assert.IsTrue(Enumerable.Range(0, BlowDesk.Voices).All(v => desk.Loud(v) == 0));
        }

        /// <summary>Before a Break everything drops out: first all voices go to zero, and one picture later they stop, so nothing clicks and nothing goes on behind it.</summary>
        [Test]
        public void AllStopsBeforeABreak()
        {
            var stage = Stage.Quiet();
            var desk = new BlowDesk(new Mix(), (_, _) => 5);
            var (stops, silent, came) = (-1, -1, -1);
            stage.Show.Strike(StrikeKind.Skill, 0, stage.Enemy.Unit.Index, Element.Fire);
            for (var i = 0; i < 40 && came < 0; i++)
            {
                if (i == 3) stage.Show.Strike(StrikeKind.Break, 0, stage.Enemy.Unit.Index, Element.Fire);
                stage.Fight.Pass(Stage.Picture);
                stage.Show.Draw(Stage.Picture);
                desk.Begin(stage.Show, Stage.Picture, 1);
                if (desk.StopsAll && stops < 0) stops = i;
                while (desk.Take(stage.Show, out var ask, out _))
                    if (ask.Sound == Sound.Break) came = i;
                var isSilent = Enumerable.Range(0, BlowDesk.Voices).All(v => desk.Loud(v) == 0);
                if (i == 2) Assert.IsFalse(isSilent, "the Skill sounds");
                if (isSilent && silent < 0 && i >= 3) silent = i;
            }
            Assert.GreaterOrEqual(silent, 3);
            Assert.AreEqual(silent + 1, stops);
            Assert.GreaterOrEqual(came, stops, "then the Break");
        }

        /// <summary>A little to where it happens: to the left ear what stands on the left.</summary>
        [Test]
        public void LeftIsLeft()
        {
            var stage = Stage.Quiet();
            stage.Rest(3);
            var seen = new HashSet<int>();
            foreach (var figure in stage.Fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive))
            {
                stage.Show.Strike(StrikeKind.Arts, 0, figure.Unit.Index, Element.Fire);
                var fromMiddle = (stage.Fight.PlaceSeen(stage.Layout, figure).X / stage.Layout.Width) - .5f;
                stage.Fight.Pass(Stage.Picture);
                stage.Show.Draw(Stage.Picture);
                Assert.IsTrue(stage.Show.TakeSound(out var ask));
                if (Math.Abs(fromMiddle) < .05f) continue;
                Assert.AreEqual(Math.Sign(fromMiddle), Math.Sign(ask.Side), figure.Id);
                Assert.LessOrEqual(Math.Abs(ask.Side), .35f, "never in one ear alone");
                seen.Add(Math.Sign(ask.Side));
            }
            Assert.AreEqual(2, seen.Count, "both sides have somebody");
        }

        /// <summary>A fist and a claw are no swords.</summary>
        [Test]
        public void WhatTheEnemiesHitWithIsNoSteel()
        {
            var fight = Attacks.AgainstTheBoss(2, Attacks.Endless);
            var stage = Stage.Of(fight);
            var (theirs, ours) = (0, 0);
            var (isTheirs, isOurs) = (false, false);
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                    if (fight.Events[i] is { Type: BattleEventType.Hit } hit && hit.Source >= 0)
                        if (fight.Figures[hit.Source].IsEnemy) isTheirs = true;
                        else isOurs = true;
            };
            for (var i = 0; i < 60 * 30; i++)
            {
                (isTheirs, isOurs) = (false, false);
                fight.Pass(Stage.Picture);
                stage.Show.Draw(Stage.Picture);
                while (stage.Show.TakeSound(out var ask))
                {
                    if (!(ask.Sound is Sound.Basic or Sound.Skill) || isTheirs == isOurs) continue;
                    Assert.AreEqual(isTheirs, ask.Family == "hit_body", ask.Family);
                    if (isTheirs) theirs++;
                    else ours++;
                }
            }
            Assert.Greater(theirs, 5);
            Assert.Greater(ours, 5);
        }

        /// <summary>The light blows of a series are softer than the one they lead to.</summary>
        [Test]
        public void ASeriesLeadsToItsLast()
        {
            var fight = Attacks.AgainstTheBoss(2, setup =>
            {
                var all = Attacks.Endless(setup);
                return all with
                {
                    Players = all.Players.Select((p, i) => p with
                    {
                        Unit = p.Unit with
                        {
                            BaseStats = Array.Empty<StatValue>(),
                            Actions = p.Unit.Actions.Where(a => i == 0 && a.Slot == ActionSlot.Skill)
                                .Select(a => a with { CooldownTicks = 60, DurationTicks = 50, Hits = new[] { 0, 1, 2, 3 }.Select(n => a.Hits[0] with { AtTick = 5 + (10 * n), RateBp = n < 3 ? 500 : 10_000 }).ToArray() }).ToArray(),
                        },
                    }).ToArray(),
                    Waves = all.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = e.Unit with { Actions = Array.Empty<ActionConfig>() } }).ToArray() }).ToArray(),
                };
            });
            var stage = Stage.Of(fight);
            var (light, heavy) = (new List<float>(), new List<float>());
            var hit = -1;
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                    if (fight.Events[i] is { Type: BattleEventType.Hit } what) hit = what.HitIndex;
            };
            for (var i = 0; i < 60 * 40; i++)
            {
                if (i % 30 == 0) fight.Press(new BattleInput(0, fight.Figures[0].Unit.Setup.PlayerSlot, fight.Figures[0].Unit.Setup.UnitSlot, InputAction.Skill));
                hit = -1;
                fight.Pass(Stage.Picture);
                stage.Show.Draw(Stage.Picture);
                while (stage.Show.TakeSound(out var ask))
                    if (ask.Sound == Sound.Skill && hit >= 0) (hit < 3 ? light : heavy).Add(ask.Loud);
            }
            Assert.Greater(heavy.Count, 3);
            Assert.Greater(light.Count, 9);
            Assert.Less(light.Max(), heavy.Min());
        }

        /// <summary>The first hero (fire) calls an Arts that strikes late, the second one (water) right after him one that strikes before it: two that swell, one after the other.</summary>
        private static (Fight Fight, ImpactShow Show) TwoArts()
        {
            var fight = Attacks.AgainstTheBoss(2, setup =>
            {
                var all = Attacks.With(Element.Fire, Element.Water)(Attacks.Endless(setup));
                return all with
                {
                    Players = all.Players.Select((p, i) => p with
                    {
                        Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray() },
                        Unit = p.Unit with
                        {
                            Actions = p.Unit.Actions.Where(a => i < 2 && a.Slot == ActionSlot.Arts)
                                .Select(a => a with { CooldownTicks = 3000, DurationTicks = 90, Hits = new[] { a.Hits[0] with { AtTick = i == 0 ? 75 : 8 } } }).ToArray(),
                        },
                    }).ToArray(),
                };
            });
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            show.Fit(new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            return (fight, show);
        }

        private static void Pass(Fight fight, ImpactShow show)
        {
            fight.Pass(Stage.Picture);
            show.Draw(Stage.Picture);
        }

        private static void Call(Fight fight, int hero) => fight.Press(new BattleInput(0, fight.Figures[hero].Unit.Setup.PlayerSlot, fight.Figures[hero].Unit.Setup.UnitSlot, InputAction.Arts));

        /// <summary>Until this hero performs his Arts, and so many ticks of it are over.</summary>
        private static void Perform(Fight fight, ImpactShow show, int hero, int ticks)
        {
            var unit = fight.Figures[hero].Unit;
            for (var i = 0; i < 60 * 20; i++)
            {
                if (unit.Action.Phase == ActionPhase.Performing && unit.Action.Slot == ActionSlot.Arts && fight.State.Tick - unit.Action.StartTick >= ticks) return;
                if (unit.Action.Phase == ActionPhase.None) Call(fight, hero);
                Pass(fight, show);
            }
            Assert.Fail("he never did");
        }

        /// <summary>What swells changes its file only when it is silent: cut hard it clicks. And it is always of the element of the one who strikes next.</summary>
        [Test]
        public void OneSwellGoesBeforeTheNextComes()
        {
            var (fight, show) = TwoArts();
            Perform(fight, show, 0, 57);
            Assert.AreEqual("rise_fire", show.Rise.Family);
            Assert.Greater(show.Rise.Loud, .2f);
            Call(fight, 1);
            var families = new List<string> { "rise_fire" };
            var (before, loudest) = (show.Rise, 0f);
            for (var i = 0; i < 60 * 2; i++)
            {
                Pass(fight, show);
                if (show.Rise.IsHush) break;
                if (before.Family != show.Rise.Family)
                {
                    Assert.Less(Math.Max(before.Family == null ? 0 : before.Loud, show.Rise.Family == null ? 0 : show.Rise.Loud), .13f, $"from {before.Family} to {show.Rise.Family}");
                    families.Add(show.Rise.Family!);
                }
                if (show.Rise.Family == "rise_water") loudest = Math.Max(loudest, show.Rise.Loud);
                before = show.Rise;
            }
            CollectionAssert.AreEqual(new[] { "rise_fire", "rise_water" }, families);
            Assert.Greater(loudest, .4f, "and it is as strong as any other");
        }

        /// <summary>When the fight is held, what swells goes, and nobody else has to be still. It comes back with the fight.</summary>
        [Test]
        public void AHeldFightSwellsNotOn()
        {
            var (fight, show) = TwoArts();
            Perform(fight, show, 0, 60);
            var was = show.Rise.Loud;
            Assert.Greater(was, .2f);
            fight.Clock.Set(Hold.Player, true);
            for (var i = 0; i < 12; i++) Pass(fight, show);
            Assert.AreEqual(0, show.Rise.Loud);
            Assert.IsFalse(show.Rise.IsHush);
            fight.Clock.Set(Hold.Player, false);
            for (var i = 0; i < 12; i++) Pass(fight, show);
            Assert.Greater(show.Rise.Loud, was);
        }

        /// <summary>The hush before the blow is for what comes after it: who has the effects at zero keeps his music.</summary>
        [TestCase(1f)]
        [TestCase(0f)]
        public void TheHushOfWhatNobodyHearsIsNone(float volume)
        {
            var (fight, show) = TwoArts();
            var mix = new Mix();
            var desk = new BlowDesk(mix, (_, _) => 1);
            Perform(fight, show, 0, 60);
            for (var i = 0; i < 60 && !show.Rise.IsHush; i++)
            {
                Pass(fight, show);
                desk.Begin(show, Stage.Picture, volume);
                Assert.AreEqual(show.Rise.IsHush ? 0 : show.Rise.Loud * volume, desk.LoudOfTheRise(show), .0001f);
            }
            Assert.IsTrue(show.Rise.IsHush);
            mix.Tick(20);
            Assert.AreEqual(volume > 0, mix.Loud(Bus.Music) < .5f);
            if (volume <= 0) Assert.AreEqual(1, mix.Loud(Bus.Music));
        }
    }
}
