using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Desk = Game.BattleOverlay.Tests.Desk;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>What the review of T-023 left open: T-029, point 5.</summary>
    public sealed class ImpactLeftoverTests
    {
        /// <summary>In the very tick of the last blow a card flares up and nearly all light of this second is used. The blow gets what is left.</summary>
        [Test]
        public void TheLastHitOfAFightShinesFirst()
        {
            // Lights are what runs short here, not the place for one: so a fight whose end has that, and somebody whose card may
            // flare then, whatever the lengths of the abilities are.
            var seed = Enumerable.Range(1, 8).Select(i => (ulong)i).First(IsFit);
            var end = Fights.Start(seed, Fights.WithSetHealth);
            Fights.PlayUntil(end, () => end.IsOver);
            var screen = new WholeScreen(Fights.Start(seed, Fights.WithSetHealth), false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            var fight = screen.Fight;
            while (fight.State.Tick < end.State.Tick - 1) screen.Next();
            var card = CardOf(screen);
            fight.Ticked += () => SetArts(fight, card);
            while (fight.Flashes.Ask(FlashGuard.Limit - 1)) { }
            while (!fight.IsOver) screen.Next();
            Assert.IsTrue(screen.Show.Field.Any(p => p.Picture == ImpactPicture.Edge && p.Alpha > 0), "the light of the last blow");
            Assert.IsFalse(screen.Desk.Group("Card " + (card + 1))["/Flare"].On, "the card does without");

            static int CardOf(WholeScreen screen) => Array.FindIndex(new[] { 0, 1, 2, 3 }, i => !screen.Desk.Group("Card " + (i + 1))["/Flare"].On && screen.Fight.Figures[i].Unit.Action.Phase != ActionPhase.Performing);

            static bool IsFit(ulong seed)
            {
                var free = new WholeScreen(Fights.Start(seed, Fights.WithSetHealth), false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
                var card = -1;
                while (!free.Fight.IsOver)
                {
                    card = CardOf(free);
                    free.Next();
                }
                return card >= 0 && free.Show.Field.Any(p => p.Picture == ImpactPicture.Edge && p.Alpha > 0);
            }
        }

        /// <summary>No room for light over the field: then at least the blow itself shines on whom it fells.</summary>
        [Test]
        public void TheLastHitHasASmallLightWhenThereIsNoRoomForALargeOne()
        {
            // A fight in whose last second the place where he falls was not bright too often: there the guard would refuse the small one too.
            const ulong Seed = 7; // 6 until T-258: two heaviest blows never fall together now, and there the same place was bright too often. Of the first twelve fights 7 are like that, before 8
            var end = Fights.Start(Seed, Fights.WithSetHealth);
            Fights.PlayUntil(end, () => end.IsOver);
            var stage = Stage.Of(Fights.Start(Seed, Fights.WithSetHealth), new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            while (stage.Fight.State.Tick < end.State.Tick - 1) stage.Next();
            stage.Rest(0);
            for (var i = 0; i < 4; i++) stage.Fight.Flashes.Change();
            while (!stage.Fight.IsOver) stage.Next();
            Assert.AreEqual(0, stage.Count(ImpactPicture.Edge));
            Assert.Greater(stage.Light, .3f);
        }

        /// <summary>
        /// Whoever plays a fight faster than pictures are drawn sees no cut-in, but for one: an Arts that begins right after a picture. Then the clock stands still until the next picture, and a loop that
        /// draws none stands there for ever. ResultSceneTests did so now and then (T-134): it let a picture through only while the phone was keeping the taps.
        /// </summary>
        [Test]
        public void AnArtsRightAfterAPictureWaitsForTheNextOne()
        {
            var ahead = Fights.Start(1, Fights.WithSetHealth);
            var arts = false;
            ahead.Ticked += () =>
            {
                for (var i = 0; i < ahead.Events.Count; i++)
                {
                    var what = ahead.Events[i];
                    arts |= what.Type == BattleEventType.ActionStarted && what.Source >= 0 && !ahead.Figures[what.Source].IsEnemy && (ActionSlot)what.Kind == ActionSlot.Arts;
                }
            };
            var before = 0;
            for (; before < 5000 && !arts; before++) Play(ahead);
            Assert.IsTrue(arts);

            var fight = Fights.Start(1, Fights.WithSetHealth);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }));
            show.Fit(new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            for (var i = 0; i < before - 1; i++) Play(fight);
            Assert.IsFalse(fight.Clock.IsHeld, "nobody draws, so nothing holds it up");
            show.Draw(Stage.Picture);
            Play(fight);
            Assert.AreEqual(Hold.CutIn, fight.Clock.Holds);
            var tick = fight.State.Tick;
            for (var i = 0; i < 5000; i++) Play(fight);
            Assert.AreEqual(tick, fight.State.Tick, "it waits for a picture");

            // As the scene tests play it: a picture whenever the clock is held.
            for (var i = 0; i < 5000 && !fight.IsOver; i++)
            {
                if (fight.Clock.IsHeld) show.Draw(Stage.Picture);
                Play(fight);
            }
            Assert.IsTrue(fight.IsOver);

            static void Play(Fight fight)
            {
                if (fight.Moment.Kind != MomentKind.None) fight.SkipMoment();
                if (fight.Waiting.Count == 0) fight.Press(new BattleInput(0, 0, fight.Figures[0].Unit.Setup.UnitSlot, InputAction.Arts)); // it begins once he has the energy
                fight.Pass(.1f);
            }
        }

        [Test]
        public void ABurningCardAsksBeforeItFlares()
        {
            foreach (var isFree in new[] { true, false })
            {
                var desk = new Desk(Fights.Start(1));
                desk.Fight.Clock.Set(Hold.Player, true);
                desk.Rest(1.2f); // whatever shone at the start is long over
                while (!isFree && desk.Fight.Flashes.Ask()) { }
                SetArts(desk.Fight, 0);
                desk.Overlay.Draw(Stage.Picture);
                var card = desk.Group("Card 1");
                Assert.AreEqual(isFree, card["/Flare"].On);
                Assert.IsTrue(card["/Burn"].On, "its edge burns in any case");
                Assert.AreEqual(!isFree, NoLightIsLeft(desk.Fight.Flashes), "and what flares is counted");
                desk.Overlay.Draw(Stage.Picture);
                Assert.AreEqual(isFree, card["/Flare"].On, "it is asked once, not in each picture");
            }

            bool NoLightIsLeft(FlashGuard guard) => !(guard.Ask() && guard.Ask());
        }

        /// <summary>Its band goes across the whole glass: coming and going it takes the place of a light.</summary>
        [Test]
        public void TheBandOfABigWordIsCounted()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Overlay.Calm = .25f;
            desk.Until(() => desk.Fight.Moment.LeadsToTheLast);
            var free = 0;
            while (!desk.Group("Last/Band").On)
            {
                free = Free(desk.Fight.Flashes);
                desk.Picture();
            }
            Assert.AreEqual(1, free - Free(desk.Fight.Flashes), "the band comes, and there is no room for its light so soon after the dark");

            // Defeat has no light at all: only the band counts.
            var lost = new Desk(new FightOrder(FightOrder.TestStage, FightOrder.Test(Fights.Config, 1).Party.Select(u => new Game.Sim.FromConfig.PlayerUnit { UnitId = u.UnitId, MaxHealth = 60, Attack = 1, Equipment = u.Equipment, UnitSlot = u.UnitSlot }).ToArray(), 1).Start(Fights.Config));
            lost.Until(() => lost.Fight.IsOver);
            lost.Rest(1.1f);
            var before = Free(lost.Fight.Flashes);
            lost.Until(() => lost.Group("Defeat/Band").On);
            Assert.AreEqual(before - 1, Free(lost.Fight.Flashes), "it comes");
            lost.Until(() => Free(lost.Fight.Flashes) == 4);
            lost.Until(() => !lost.Group("Defeat/Band").On);
            Assert.AreEqual(3, Free(lost.Fight.Flashes), "it goes");
        }

        [Test]
        public void TheDarkOnTheWayIsCounted()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Until(() => desk.Fight.Moment.Kind == MomentKind.Between && !desk.Group("Dark").On && Free(desk.Fight.Flashes) == 4);
            desk.Until(() => desk.Group("Dark").On);
            Assert.AreEqual(3, Free(desk.Fight.Flashes), "down");
            desk.Until(() => Free(desk.Fight.Flashes) == 4);
            Assert.IsTrue(desk.Group("Dark").On);
            desk.Until(() => !desk.Group("Dark").On);
            Assert.AreEqual(4 - 2, Free(desk.Fight.Flashes), "up, from black to half and from half to light");
        }

        [Test]
        public void NoBellIsLostInTheSilenceOfABreak()
        {
            var stage = Stage.Quiet();
            var enemy = stage.Enemy.Unit.Index;
            // A cut-in in the same moment, before the Break: other sounds drop out, its own sound only waits.
            stage.Show.Strike(StrikeKind.Skill, 0, enemy, Element.Fire);
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Show.Strike(StrikeKind.Break, 0, enemy, Element.Fire);
            stage.Rest(.1f);
            Assert.IsEmpty(stage.Heard);
            stage.Rest(.1f);
            CollectionAssert.AreEquivalent(new[] { Sound.CutIn, Sound.Break }, stage.Heard.Where(h => h.Sound != Sound.Rush).Select(h => h.Sound));
            Assert.IsTrue(stage.Heard.All(h => h.At > .115f), "none of them in the silence");
        }

        /// <summary>The thin part in Unity does everything through this one.</summary>
        [Test]
        public void AThrowInTheMiddleTakesBackOnce()
        {
            var said = new List<string>();
            var (steps, back) = (0, 0);
            var beside = new Beside(e => said.Add(e.Message), () => throw new InvalidOperationException("cannot be taken back"), () => back++);
            void Step()
            {
                steps++;
                if (steps == 3) throw new InvalidOperationException("no picture");
            }
            Action step = Step;
            for (var i = 0; i < 10; i++) Assert.AreEqual(i < 2, beside.Try(step), i.ToString());
            Assert.AreEqual((3, 1), (steps, back), "nothing runs after it, and the second one is taken back though the first one cannot");
            CollectionAssert.AreEqual(new[] { "no picture", "cannot be taken back" }, said);
            Assert.IsTrue(beside.IsGone);
            beside.End();
            Assert.AreEqual(1, back, "once, also when the scene goes");

            var other = new Beside(e => said.Add(e.Message), () => back++);
            Assert.IsTrue(other.Try(() => { }));
            other.End();
            other.End();
            Assert.AreEqual(2, back);
            Assert.IsFalse(other.Try(step));
        }

        private static void SetArts(Fight fight, int unit)
        {
            var action = fight.Figures[unit].Unit.Action;
            (action.Phase, action.Slot) = (ActionPhase.Performing, ActionSlot.Arts);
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
