using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact.Tests
{
    /// <summary>The one guard knows of every large change of brightness when and where it is, and whoever wants one asks it first.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class LightBudgetTests
    {
        private static readonly LightBox Large = LightBox.Around(400, 600, 420, 420), Small = LightBox.Around(400, 600, 180, 180), Beside = LightBox.Around(800, 600, 180, 180), Far = LightBox.Around(400, 200, 180, 180);

        // ---- The guard itself

        [Test]
        public void PlacesWithThreeFlashesStaySmallTogether()
        {
            var fight = Fights.Start(1);
            var guard = fight.Flashes;
            Assert.Less(180 * 180 * 2, FlashGuard.Area);
            Assert.Greater(180 * 180 * 3, FlashGuard.Area, "so two of the small places fit, and not three");
            Assert.IsTrue(Three(Small), "a small place may flash three times");
            Assert.IsTrue(Three(Beside), "and another one");
            Assert.IsFalse(Three(Far), "but all together they stay small");
            Wait(fight, 1.6f);
            Assert.IsFalse(Three(Large), "a large one only twice");
            Wait(fight, 1.6f);
            Assert.IsTrue(guard.AskHere(Large, .1f), "a second later all of it is free again");

            bool Three(LightBox place)
            {
                // Each at its own moment, for what comes together is one.
                for (var i = 0; i < 3; i++)
                {
                    if (!guard.AskHere(place, .05f)) return false;
                    Wait(fight, .1f);
                }
                return true;
            }
        }

        [Test]
        public void WhatChangesTheWholeGlassCountsInEveryPlace()
        {
            var fight = Fights.Start(1);
            var guard = fight.Flashes;
            for (var i = 0; i < 4; i++) guard.Change();
            Wait(fight, .1f);
            Assert.IsFalse(guard.AskHere(Large, .1f), "the third flash of a large place");
            Assert.IsTrue(guard.AskHere(Small, .1f), "of a small one");

            // And the other way round: what burns in one place leaves less for the whole glass.
            Wait(fight, 1.6f);
            Assert.IsTrue(guard.AskHere(Large, .05f));
            Wait(fight, .1f);
            Assert.IsTrue(guard.AskHere(Large, .05f));
            Assert.IsTrue(guard.HasRoom(1));
            Assert.IsFalse(guard.HasRoom(2), "or it would flash there a third time");
            Assert.IsFalse(guard.HasRoom(Beside, 0, 2), "wherever the one who asks is");
        }

        [Test]
        public void ManyInOneMomentAreOne()
        {
            var fight = Fights.Start(1);
            var guard = fight.Flashes;
            for (var i = 0; i < 6; i++) Assert.IsTrue(guard.AskHere(Large, .3f), "hits of one tick");
            Wait(fight, .1f);
            Assert.IsTrue(guard.AskHere(Large, .1f), "were one flash");
            Wait(fight, .05f);
            Assert.IsFalse(guard.AskHere(Large, .3f), "and this would be a third one");
        }

        [Test]
        public void WhatCameHasItsPlaceToGo()
        {
            var fight = Fights.Start(1);
            var guard = fight.Flashes;
            guard.Open();
            Assert.AreEqual(2, Free(guard), "it came, and it will go");
            Wait(fight, 5);
            Assert.AreEqual(3, Free(guard), "it is still to go, however long it stays");
            guard.Change();
            guard.Change();
            guard.Change();
            Assert.AreEqual(0, Free(guard));
            guard.Close();
            Assert.AreEqual(0, Free(guard), "its place was kept, so going is nothing new");
            Wait(fight, 1.1f);
            Assert.AreEqual(4, Free(guard));
            guard.Close();
            Assert.AreEqual(4, Free(guard), "nothing is there that could go");
        }

        // ---- Who asks it

        /// <summary>The dark behind an Arts. It would be the fifth large change of this second, so it is late.</summary>
        [Test]
        public void TheDarkWaitsForRoom()
        {
            var stage = Calm();
            for (var i = 0; i < 3; i++) stage.Fight.Flashes.Change();
            stage.Fight.Ticked += () => SetArts(stage.Fight);
            stage.Rest(.9f);
            Assert.AreEqual(0, stage.Dark, "one more has room, but it also has to go again");
            stage.Rest(.3f);
            Assert.Greater(stage.Dark, .4f * ImpactShow.PlainCovers, "a second later it comes"); // the place shows through it since T-264

            // With room it comes at once.
            stage = Calm();
            stage.Fight.Ticked += () => SetArts(stage.Fight);
            SetArts(stage.Fight);
            stage.Rest(.12f);
            Assert.Greater(stage.Dark, .4f * ImpactShow.PlainCovers);
        }

        /// <summary>A light over the field goes in this moment, and is counted. Dark that comes with it is the same change for the eye, and later it is not.</summary>
        [TestCase(.03f, true)]
        [TestCase(.05f, true)]
        [TestCase(.13f, false)]
        public void TheDarkGoesAlongWithALight(float after, bool comes)
        {
            var stage = Calm();
            stage.Show.Strike(StrikeKind.Break, 0, stage.Enemy.Unit.Index, Element.Light);
            stage.Next();
            Assert.Greater(stage.ScreenLight, 0, "a light over the whole field");
            stage.Fight.Flashes.Change();
            stage.Fight.Flashes.Change();
            Assert.AreEqual(0, Free(stage.Fight.Flashes));
            stage.Rest(after - Stage.Picture);
            stage.Fight.Ticked += () => SetArts(stage.Fight);
            SetArts(stage.Fight);
            stage.Rest(.1f);
            Assert.AreEqual(comes, stage.Dark > 0);
        }

        /// <summary>The light of an element over the field lasts four times as long as the white one, and the guard is told so: its end still counts when the white one is forgotten.</summary>
        [TestCaseSource(typeof(Attacks), nameof(Attacks.Elements))]
        public void TheGuardKnowsHowLongALightLasts(Element element)
        {
            var fight = Attacks.AgainstTheBoss(2, setup => Attacks.OnlyOneArts(Attacks.Endless(Attacks.All(setup, element))));
            var screen = new WholeScreen(fight, false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            for (var i = 0; i < 1200 && !screen.Effects.HasScreen; i++)
            {
                if (screen.Now > 1.5) fight.Press(new BattleInput(0, 0, fight.Figures[0].Unit.Setup.UnitSlot, InputAction.Arts));
                screen.Next();
            }
            Assert.IsTrue(screen.Effects.HasScreen);
            // Nobody draws from here on, so nothing else is counted.
            fight.Clock.Set(Hold.Player, true);
            Wait(fight, 1.2f);
            Assert.AreEqual(3, Free(fight.Flashes), "its end was less than a second ago");
            Wait(fight, .3f);
            Assert.AreEqual(4, Free(fight.Flashes));
        }

        /// <summary>In a place that flashed twice the effect of an Arts comes small, and where even that is too much the hit has only its sparks.</summary>
        [Test]
        public void WithoutRoomAnEffectIsSmallAndThenGone()
        {
            var fight = Fights.Start(2, setup => Attacks.All(setup, Element.Light));
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var effects = Attacks.Of(fight);
            var target = fight.Figures.First(f => f.IsEnemy && f.Unit.Present).Unit.Index;
            effects.Draw(0, false, layout);
            var sizes = new List<float>();
            for (var i = 0; i < 3; i++)
            {
                // Before the third one another place is full of flashes too.
                for (var k = 0; k < 6 && i == 2; k++) fight.Flashes.Change(LightBox.Around(210, 210, 180, 180));
                var isThere = effects.Hit(0, target, ActionSlot.Arts, 0, true, true, false, i);
                effects.Draw(i, false, layout);
                var halos = effects.Over.Quads.Take(effects.Over.Count).Where(q => q.Layer == EffectLayer.Impact && q.Cell == EffectCell.Halo).ToArray();
                Assert.AreEqual(isThere, halos.Length > 0);
                sizes.Add(isThere ? halos.Max(q => q.Width) : 0);
                Wait(fight, .1f);
                effects.Clear();
            }
            Assert.AreEqual(sizes[0], sizes[1], .02f * sizes[0]);
            Assert.AreEqual(.7f * sizes[0], sizes[2], .02f * sizes[0], "the third flash of this place");
            for (var i = 0; i < 6; i++) fight.Flashes.Change(LightBox.Around(210, 210, 300, 300));
            Assert.IsFalse(effects.Hit(0, target, ActionSlot.Arts, 0, true, true, false, 9), "with another place full of flashes there is room for none");
        }

        /// <summary>What an effect tells the guard is true: nowhere does it change more of the glass than that, on any ground.</summary>
        [TestCaseSource(typeof(Attacks), nameof(Attacks.Elements))]
        public void AnEffectIsNoLargerThanItSays(Element element)
        {
            const int cell = 30;
            var grounds = new[] { .05f, .2f, .45f, .8f };
            var fight = Fights.Start(2, setup => Attacks.All(setup, element));
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var effects = Attacks.Of(fight);
            var target = fight.Figures.First(f => f.IsEnemy && f.Unit.Present);
            var high = Math.Min(1, fight.Place(layout, target).Height / 240);
            effects.Draw(0, false, layout);
            Assert.IsTrue(effects.Hit(0, target.Unit.Index, ActionSlot.Arts, 0, true, true, false, 0));
            var color = Glass.Colors;
            var tint = (.2126f * color[(int)element * 3]) + (.7152f * color[((int)element * 3) + 1]) + (.0722f * color[((int)element * 3) + 2]);
            var most = 0;
            for (var picture = 0; picture < 26; picture++)
            {
                effects.Draw(picture * Stage.Picture, false, layout);
                var changed = new int[grounds.Length];
                for (var x = cell / 2; x < layout.Width; x += cell)
                    for (var y = cell / 2; y < layout.FieldHeight; y += cell)
                    {
                        float black = 0, part = 1;
                        foreach (var sheet in new[] { effects.Under, effects.Over })
                            for (var q = 0; q < sheet.Count; q++)
                            {
                                ref var quad = ref sheet.Quads[q];
                                if (quad.Layer != EffectLayer.Impact && quad.Layer != EffectLayer.Glow && quad.Layer != EffectLayer.Floor) continue;
                                var (there, hot) = Attacks.At(quad, x - quad.X, (quad.Y - y) / quad.Flat);
                                var stays = 1 - Math.Min(EffectSheet.HidesAtMost, there * quad.Cover);
                                black = (black * stays) + (tint * quad.Light * there) + ((tint + ((1 - tint) * .65f)) * quad.Core * hot);
                                part *= stays;
                            }
                        for (var g = 0; g < grounds.Length; g++)
                        {
                            var light = black + (part * grounds[g]);
                            if (Math.Abs(light - grounds[g]) > .1f && Math.Min(light, grounds[g]) < .8f) changed[g]++;
                        }
                    }
                most = Math.Max(most, changed.Max());
                fight.Pass(Stage.Picture);
            }
            var says = EffectShow.AreaOf(element, false) * high * high;
            TestContext.Out.WriteLine($"{element}: {most * cell * cell / 1000}k of {says / 1000:0}k");
            Assert.LessOrEqual(most * cell * cell, says);
            Assert.Greater(most * cell * cell, says * .4f, "nor does it take room that it does not need");
        }

        // ---- A plain hit

        [TestCaseSource(typeof(Attacks), nameof(Attacks.Elements))]
        public void APlainHitThrowsItsElement(Element element) => PlainHit(element, true);

        [Test]
        public void APlainHitWithoutElementThrowsSparks() => PlainHit(Element.Neutral, false);

        private static void PlainHit(Element element, bool hasSpray)
        {
            var fight = Fights.Start(1, setup => WithoutArts(Attacks.All(setup, element)));
            var screen = new WholeScreen(fight, false, (float?)null);
            var hits = 0;
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                    if (fight.Events[i].Type == BattleEventType.Hit && (fight.Events[i].Flags & (HitFlags.Missed | HitFlags.Immune)) == 0) hits++;
            };
            for (var i = 0; i < 2400 && hits < 5; i++)
            {
                screen.Next();
                if (hits == 0) continue;
                var spray = new[] { screen.Effects.Under, screen.Effects.Over }.SelectMany(s => s.Quads.Take(s.Count)).Where(q => q.Layer == EffectLayer.Spray).ToArray();
                Assert.IsTrue(spray.All(q => q.Element == element));
                if (hits == 1) Assert.AreEqual(hasSpray, spray.Length > 0, "pieces of the element");
                var sparks = screen.Show.Field.Count(p => p.Picture == ImpactPicture.Spark && p.Alpha > 0);
                if (hasSpray) Assert.AreEqual(0, sparks, "and no plain sparks");
                else if (hits == 1) Assert.Greater(sparks, 0, "the plain sparks stay");
            }
            Assert.GreaterOrEqual(hits, 5);
        }

        private static BattleSetup WithoutArts(BattleSetup setup) => setup with
        {
            Players = setup.Players.Select(p => p with { Unit = p.Unit with { Actions = p.Unit.Actions.Where(a => a.Slot == ActionSlot.Basic).ToArray() } }).ToArray(),
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = e.Unit with { Actions = e.Unit.Actions.Where(a => a.Slot == ActionSlot.Basic).ToArray() } }).ToArray() }).ToArray(),
        };

        // ---- From whom, on whom, and what is left

        /// <summary>He gathers it round himself, and it flies from him to the other. He strikes from far away, so the two places are not the same.</summary>
        [TestCaseSource(typeof(Attacks), nameof(Attacks.Elements))]
        public void ItFliesFromTheOneToTheOther(Element element)
        {
            var fight = Attacks.AgainstTheBoss(2, setup => FromAfar(Attacks.OnlyOneArts(Attacks.Endless(Attacks.All(setup, element)))));
            var screen = new WholeScreen(fight, false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            var source = fight.Figures[0];
            var (gathered, way) = (0, new List<float>());
            for (var i = 0; i < 60 * 20 && way.Count < 9; i++)
            {
                if (i > 90) fight.Press(new BattleInput(0, 0, source.Unit.Setup.UnitSlot, InputAction.Arts));
                screen.Next();
                if (source.Unit.Action.Phase != ActionPhase.Performing || source.Unit.Action.Slot != ActionSlot.Arts) continue;
                var layout = screen.Desk.Field;
                float from = fight.Place(layout, source).X, to = fight.Place(layout, fight.Figures[source.Unit.Action.Target]).X;
                Assert.Greater(from - to, 250, "the party stands on the right, and he far away");
                var quads = new[] { screen.Effects.Under, screen.Effects.Over }.SelectMany(s => s.Quads.Take(s.Count)).ToArray();
                var charge = quads.Where(q => q.Layer == EffectLayer.Charge).ToArray();
                if (charge.Length > 0)
                {
                    gathered++;
                    Assert.Less(Math.Abs(charge.Average(q => q.X) - from), 125, "round himself");
                }
                var flies = quads.Where(q => q.Layer == EffectLayer.Travel).ToArray();
                if (flies.Length > 0) way.Add((from - flies.Average(q => q.X)) / (from - to));
            }
            Assert.Greater(gathered, 0);
            Assert.GreaterOrEqual(way.Count, 5);
            Assert.That(way[0], Is.InRange(-.1f, .7f), "it begins at him");
            Assert.Greater(way.Max(), way[0], "and comes nearer to the other");
            Assert.Less(way.Max(), 1.2f);
        }

        /// <summary>Nobody walks, on neither side.</summary>
        private static BattleSetup FromAfar(BattleSetup setup) => setup with
        {
            Players = setup.Players.Select(p => p with { Unit = Stays(p.Unit) }).ToArray(),
            Waves = setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = Stays(e.Unit) }).ToArray() }).ToArray(),
        };

        private static UnitConfig Stays(UnitConfig unit) =>
            unit with { Movement = unit.Movement with { Style = MovementStyle.Ranged }, Actions = unit.Actions.Select(a => a with { ReachMilli = 0 }).ToArray() };

        /// <summary>Time went by and nobody drew, as when the game was away: whatever burned then is not there any more.</summary>
        [Test]
        public void NothingBurnsAfterAJump()
        {
            var fight = Attacks.AgainstTheBoss(2, Attacks.Endless);
            var screen = new WholeScreen(fight, false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            var tap = Attacks.Tapping(fight);
            while (screen.Effects.Under.Count + screen.Effects.Over.Count < 30)
            {
                tap();
                screen.Next();
            }
            fight.Pass(Stage.Picture);
            fight.Pass(Stage.Picture);
            screen.Show.Draw(Stage.Picture);
            Assert.AreEqual(0, screen.Effects.Under.Count + screen.Effects.Over.Count);
            Assert.IsFalse(screen.Effects.HasScreen);
        }

        /// <summary>Four hits on one target in one moment are not four times as bright.</summary>
        [Test]
        public void ManyOnOneShareTheirLight()
        {
            float Brightest(int hits)
            {
                var fight = Fights.Start(2, setup => Attacks.All(setup, Element.Light));
                var effects = Attacks.Of(fight);
                effects.Draw(0, false, new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
                var target = fight.Figures.First(f => f.IsEnemy && f.Unit.Present).Unit.Index;
                for (var i = 0; i < hits; i++) Assert.IsTrue(effects.Hit(i, target, ActionSlot.Arts, 0, true, true, false, 0));
                effects.Draw(0, false, new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
                return effects.Over.Quads.Take(effects.Over.Count).Where(q => q.Layer == EffectLayer.Impact && q.Cell == EffectCell.Halo).Sum(q => q.Light);
            }
            Assert.LessOrEqual(Brightest(4), 1.01f * Brightest(1));
        }

        // ---- What had no room

        /// <summary>The panel found no room when it was due. As soon as there is some it comes, in the same cut-in.</summary>
        [Test]
        public void APanelWithoutRoomComesLate()
        {
            var stage = Calm();
            for (var i = 0; i < 3; i++) stage.Fight.Flashes.Change();
            Wait(stage.Fight, .8f);
            stage.Next();
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Rest(.13f);
            Assert.AreEqual(0, stage.Count(ImpactPicture.Panel), "there was no room yet");
            stage.Rest(.25f);
            Assert.AreEqual(1, stage.Count(ImpactPicture.Panel));
            Assert.IsTrue(stage.Show.CutIn.IsOn);
        }

        /// <summary>And without room it does not come late either, nor does the band of its name.</summary>
        [Test]
        public void WithoutRoomNothingOfItComes()
        {
            var stage = Calm();
            stage.Show.Call(0, ActionSlot.Arts);
            for (var i = 0; i < 40; i++)
            {
                // Full again and again, for whoever asks.
                if (i % 10 == 0) for (var k = 0; k < 4; k++) stage.Fight.Flashes.Change();
                stage.Next();
                Assert.IsTrue(stage.Show.CutIn.IsOn);
                Assert.AreEqual(0, stage.Count(ImpactPicture.Panel), "the panel at " + i);
                Assert.IsFalse(HasBand(stage), "the band at " + i);
            }

            stage = Calm();
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Rest(.3f);
            Assert.IsTrue(HasBand(stage), "with room it is there");

            // Dark, from one side to the other, and no higher than two lines. The borders of the panel are bright.
            static bool HasBand(Stage stage) => stage.Show.Over.Any(p => p.Alpha > 0 && p.Picture == ImpactPicture.Bar && p.Width >= stage.Layout.Width && p.Height is > 20 and < 300);
        }

        /// <summary>One cut-in follows the other: if the first one faded before that, the field would blink between the two.</summary>
        [Test]
        public void ACutInThatIsFollowedStays()
        {
            var stage = Stage.Of(Fights.Start(1, null, false), new SeenCutIns(null, _ => { }) { Mode = CutInMode.Short });
            stage.Rest(1.2f);
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Show.Call(1, ActionSlot.Arts);
            stage.Until(() => stage.Count(ImpactPicture.Panel) == 1);
            Assert.AreEqual(0, stage.Show.CutIn.Unit);
            var pictures = 0;
            stage.Until(() => stage.Show.CutIn.Unit == 1, () =>
            {
                pictures++;
                Assert.Greater(stage.Show.Over.Where(p => p.Picture == ImpactPicture.Panel).Max(p => p.Alpha), .85f, "picture " + pictures);
            });
            Assert.Greater(pictures, 5);
        }

        /// <summary>The star of a strong hit covers as much as an effect. Without room for it the hit has its sparks alone.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ALargeStarAsksForItsPlace(bool isFull)
        {
            var stage = Calm();
            var place = stage.Fight.Place(stage.Layout, stage.Enemy);
            for (var i = 0; i < 6 && isFull; i++) stage.Fight.Flashes.Change(LightBox.Around(place.X, place.FeetY - (place.Height / 2), 420, 420));
            stage.Show.Strike(StrikeKind.Critical, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Next();
            Assert.AreEqual(isFull ? 0 : 1, stage.Count(ImpactPicture.Burst));
            Assert.Greater(stage.Count(ImpactPicture.Spark), 0);
        }

        /// <summary>In a real fight: where the effect of an Arts finds no room, nothing of it is there, and the hit has what a plain one has: pieces of its element.</summary>
        [Test]
        public void ARefusedHitLooksLikeAPlainOne()
        {
            var fight = Attacks.AgainstTheBoss(2, setup => Attacks.OnlyOneArts(Attacks.Endless(Attacks.All(setup, Element.Fire))));
            var screen = new WholeScreen(fight, false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            var source = fight.Figures[0].Unit;
            var (hits, before) = (0, 0);
            int Pieces() => new[] { screen.Effects.Under, screen.Effects.Over }.SelectMany(s => s.Quads.Take(s.Count)).Count(q => q.Layer == EffectLayer.Spray) + screen.Show.Field.Count(p => p.Picture == ImpactPicture.Spark && p.Alpha > 0);
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                    if (fight.Events[i].Type == BattleEventType.Hit && fight.Events[i].Source == 0 && source.Action.Slot == ActionSlot.Arts) hits++;
            };
            for (var i = 0; i < 1200 && hits == 0; i++)
            {
                before = Pieces();
                if (screen.Now > 1.5) fight.Press(new BattleInput(0, 0, source.Setup.UnitSlot, InputAction.Arts));
                if (i % 20 == 0) for (var k = 0; k < 6; k++) fight.Flashes.Change();
                screen.Next();
            }
            Assert.Greater(hits, 0);
            Assert.IsFalse(new[] { screen.Effects.Under, screen.Effects.Over }.SelectMany(s => s.Quads.Take(s.Count)).Any(q => q.Layer == EffectLayer.Impact));
            Assert.Greater(Pieces(), before);
        }

        /// <summary>The last gate can refuse what the guard allowed. Then the hits of that picture get their plain sparks too, one picture later.</summary>
        [Test]
        public void WhatTheGateRefusesHasItsPlainSparksToo()
        {
            // Which picture of the blinking the hit falls on decides whether there is room for it. So every one of the 16 has its turn.
            (bool IsRefused, int Sparks) Hit(int? blink)
            {
                var fight = Attacks.AgainstTheBoss(2, setup => Attacks.OnlyOneArts(Attacks.Endless(Attacks.All(setup, Element.Dark))));
                var screen = new WholeScreen(fight, false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
                var source = fight.Figures[0].Unit;
                var hits = 0;
                fight.Ticked += () =>
                {
                    for (var i = 0; i < fight.Events.Count; i++)
                        if (fight.Events[i].Type == BattleEventType.Hit && fight.Events[i].Source == 0 && source.Action.Slot == ActionSlot.Arts) hits++;
                };
                for (var i = 0; i < 1200 && hits == 0; i++)
                {
                    if (screen.Now > 1.5) fight.Press(new BattleInput(0, 0, source.Setup.UnitSlot, InputAction.Arts));
                    // Somebody else, whom the guard does not know, blinks before the whole field as often as the gate lets him.
                    fight.Gate.Paint(LightSheet.Words).Lay(LightBox.Everywhere, 1, blink != null && (i + blink) / 8 % 2 == 0 ? .5f : 0);
                    fight.Gate.Shows();
                    screen.Next();
                }
                screen.Next();
                return (screen.Show.HeldBack[(int)LightSheet.Target] > 0, screen.Show.Field.Count(p => p.Picture == ImpactPicture.Spark && p.Alpha > 0));
            }
            Assert.AreEqual((false, 0), Hit(null), "the effect takes their place");
            var refused = Enumerable.Range(0, 16).Select(blink => Hit(blink)).Where(h => h.IsRefused).ToArray();
            Assert.IsNotEmpty(refused, "the dark is the largest effect, so it is refused when the gate is full");
            foreach (var one in refused) Assert.Greater(one.Sparks, 0);
        }

        // ---- What the shapes do

        /// <summary>Stone is no light: it stands before what is behind it.</summary>
        [Test]
        public void TheStonesOfTheEarthHide()
        {
            var (effects, _) = Struck(Element.Earth, true, false);
            Assert.Greater(effects.Over.Quads.Take(effects.Over.Count).Count(q => q.Layer == EffectLayer.Impact && q.Cell >= EffectCell.Rock1 && q.Cell <= EffectCell.Rock4 && q.Cover > .8f), 3);
        }

        /// <summary>A hit that got no light from the guard comes with less than half of it.</summary>
        [TestCaseSource(typeof(Attacks), nameof(Attacks.Elements))]
        public void WithoutLightAnEffectIsFaint(Element element)
        {
            float Light(bool isLit) => Struck(element, isLit, false).Effects is var effects ? effects.Over.Quads.Take(effects.Over.Count).Where(q => q.Layer == EffectLayer.Impact).Sum(q => q.Light * q.Width * q.Height) : 0;
            var lit = Light(true);
            Assert.Greater(lit, 0);
            Assert.Less(Light(false), .5f * lit);
        }

        /// <summary>Light over the field that had to give way is over, also when there is room again in the next picture.</summary>
        [Test]
        public void LightThatGaveWayDoesNotComeBack()
        {
            var (effects, layout) = Struck(Element.Fire, true, true);
            Assert.IsTrue(effects.HasScreen);
            effects.NoScreen();
            Assert.IsFalse(effects.HasScreen);
            effects.Draw(.18f, false, layout);
            Assert.IsFalse(effects.HasScreen);
            Assert.AreEqual(0, effects.Under.Screens + effects.Over.Screens);
        }

        /// <summary>A panel and the white of a cut-in are two layers over the field, so there is no third one.</summary>
        [Test]
        public void TheLightOfAnElementGivesWayToACutIn()
        {
            var fight = Fights.Start(1, setup => Attacks.All(setup, Element.Light), false);
            var screen = new WholeScreen(fight, false, (float?)null);
            var target = fight.Figures.First(f => f.IsEnemy && f.Unit.Present).Unit.Index;
            for (var i = 0; i < 72; i++) screen.Next();
            screen.Show.Call(0, ActionSlot.Arts);
            int Covering() => screen.Show.Over.Count(p => p.Alpha > 0 && p.Picture is ImpactPicture.Panel or ImpactPicture.Disc);
            for (var i = 0; i < 40 && Covering() < 2; i++) screen.Next();
            Assert.AreEqual(2, Covering(), "there are two");
            screen.Effects.Hit(0, target, ActionSlot.Arts, 0, true, true, true, screen.Now);
            screen.Next();
            Assert.AreEqual(2, Covering());
            Assert.IsFalse(screen.Effects.HasScreen);
            Assert.AreEqual(0, screen.Effects.Under.Screens + screen.Effects.Over.Screens);
        }

        /// <summary>The way to the next battle gets dark by itself. A dark of a hit that came now would only blink before it.</summary>
        [Test]
        public void NoDarkOfAHitOnTheWay()
        {
            var stage = Stage.Of(Fights.Start(1), new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            stage.Until(() => stage.Fight.Moment.Kind == MomentKind.Between);
            var (before, pictures) = (stage.Show.Field[0].Alpha, 0);
            while (stage.Fight.Moment.Kind == MomentKind.Between)
            {
                stage.Show.Strike(StrikeKind.Arts, 0, stage.Enemy.Unit.Index, Element.Fire);
                stage.Next();
                if (stage.Fight.Moment.Kind != MomentKind.Between) break;
                Assert.LessOrEqual(stage.Show.Field[0].Alpha, before, "picture " + pictures);
                (before, pictures) = (stage.Show.Field[0].Alpha, pictures + 1);
            }
            Assert.Greater(pictures, 10);
        }

        /// <summary>An eighth of a second after an Arts hit.</summary>
        private static (EffectShow Effects, FieldLayout Layout) Struck(Element element, bool isLit, bool hasScreen)
        {
            var fight = Fights.Start(2, setup => Attacks.All(setup, element));
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var effects = Attacks.Of(fight);
            effects.Draw(0, false, layout);
            Assert.IsTrue(effects.Hit(0, fight.Figures.First(f => f.IsEnemy && f.Unit.Present).Unit.Index, ActionSlot.Arts, 0, isLit, true, hasScreen, 0));
            Wait(fight, .15f);
            effects.Draw(.15f, false, layout);
            return (effects, layout);
        }

        /// <summary>Only the lower left quarter of this picture is there. The gate has to see it in that quarter of the glass, and in the next one when the picture lies on its side: textures begin at the bottom, the glass at the top.</summary>
        [TestCase(0, true, true)]
        [TestCase(90, false, true)]
        [TestCase(180, false, false)]
        [TestCase(-90, true, false)]
        public void TheGateSeesAPictureTheRightWayUp(float turn, bool isLeft, bool isLow)
        {
            const int Fine = ShowcaseLayer.Fine;
            // Two digits for how much of a place is there, and two for its light, the lowest row first.
            var light = string.Concat(Enumerable.Range(0, Fine * Fine).Select(i => i % Fine < Fine / 2 && i / Fine < Fine / 2 ? "ff00" : "0000"));
            var quarter = ShowcaseBook.Read("{\"unit\":\"u01\",\"arts\":{\"face\":[0.5,0.2],\"layers\":[{\"file\":\"quarter\",\"from\":\"drawn\",\"light\":\"" + light + "\"}]}}", "u01").Of(ActionSlot.Arts)!.Layers[0];
            var map = new LightMap();
            LightPainter.Lay(map, new Piece { X = 540, Y = 542, Width = 800, Height = 800, Turn = turn, Alpha = 1, Tint = "sign", Layer = quarter, Within = LightBox.Everywhere });
            var seen = 0;
            for (var row = 0; row < LightGate.Rows; row++)
                for (var column = 0; column < LightGate.Columns; column++)
                {
                    if (map.Stays[(row * LightGate.Columns) + column] == 1) continue;
                    var (x, y) = map.MiddleOf(column, row);
                    Assert.AreEqual((isLeft, isLow), (x < 540, y > 542), $"{x} {y}");
                    seen++;
                }
            Assert.That(seen, Is.InRange(36, 49), "a quarter of it, in places of 60");
        }

        // ---- Tools

        private static Stage Calm()
        {
            var stage = Stage.Quiet();
            stage.Rest(1.2f); // whatever changed at the start is long over
            return stage;
        }

        /// <summary>An Arts of the first one works.</summary>
        private static void SetArts(Fight fight)
        {
            var action = fight.Figures[0].Unit.Action;
            (action.Phase, action.Slot) = (ActionPhase.Performing, ActionSlot.Arts);
        }

        /// <summary>The guard runs on a real clock, whoever draws.</summary>
        private static void Wait(Fight fight, float seconds)
        {
            for (var left = seconds; left > 0; left -= Stage.Picture) fight.Pass(Math.Min(left, Stage.Picture));
        }

        /// <summary>How many large changes still fit into this second.</summary>
        private static int Free(FlashGuard guard)
        {
            var free = 0;
            while (guard.HasRoom(free + 1)) free++;
            return free;
        }
    }
}
