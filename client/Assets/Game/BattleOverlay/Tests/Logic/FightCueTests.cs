using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    public sealed class FightCueTests
    {
        private static readonly FightWords Words = new FightWords(Fights.Texts(), Fights.Config);

        /// <summary>The whole fight against the giant, picture by picture, beside what the sim says.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void WarningHealingStrengthAndTheMusic(bool lasts)
        {
            var fight = lasts ? Fights.Start(1, Fights.WithALastingBoss) : Fights.Start(1, Fights.Saving);
            using var ear = new Ear();
            new FightCues(fight, Words, null).Begin();
            Assert.AreEqual(Track.GiantBoss, ear.Music);
            Assert.IsFalse(ear.Upper);
            var giant = fight.Figures.Last(f => Words.IsGiant(f.Id)).Unit;
            var (warned, healed, stronger) = (0, 0, 0);
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                {
                    var e = fight.Events[i];
                    var isHero = e.Target >= 0 && !fight.Figures[e.Target].IsEnemy;
                    if (e.Type == BattleEventType.BossWarning) warned++;
                    if (e.Type == BattleEventType.Healed && isHero && e.Amount * 20 >= fight.Figures[e.Target].Unit.MaxHealth) healed++;
                    if (e.Type == BattleEventType.BuffStarted && isHero && e.Amount > 0) stronger++;
                }
            };
            var heard = new List<Cue>();
            var wasUpper = false;
            for (var i = 0; i < 600 && !fight.IsOver && warned < 3; i++)
            {
                heard.AddRange(ear.Hear(ms => fight.Pass(ms / 1000), 1000));
                wasUpper |= ear.Upper;
                if (!fight.IsOver) Assert.AreEqual(giant.Health * 2 < giant.MaxHealth, ear.Upper);
            }
            Assert.AreEqual(warned, heard.Count(c => c == Cue.Warning), "each warning, whatever else happens then");
            Assert.That(heard.Count(c => c == Cue.Heal), Is.InRange(healed > 0 ? 1 : 0, healed));
            Assert.That(heard.Count(c => c == Cue.Strengthen), Is.InRange(1, stronger));
            // The first one ends too soon for a warning, the second one has them.
            Assert.AreEqual(lasts, warned >= 3);
            if (lasts) return;
            Assert.IsTrue(wasUpper);
            Assert.IsTrue(fight.IsOver);
            var won = fight.State.Outcome == BattleOutcome.Victory;
            Assert.AreEqual(won ? Track.Victory : Track.Defeat, ear.Music);
            Assert.AreEqual(won ? 0 : 1, heard.Count(c => c == Cue.Defeat), "a victory has its own, with the last blow");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ADraughtIsHeardAndALittleHealthIsNot(bool isHurt)
        {
            var fight = Fights.Start(1, s => Fights.WithADraughtForOne(Fights.WithoutAuto(s)));
            using var ear = new Ear();
            new FightCues(fight, Words, null).Begin();
            var hero = fight.Figures.First(f => !f.IsEnemy).Unit;
            hero.Health = isHurt ? hero.MaxHealth / 10 : hero.MaxHealth - 1;
            fight.Press(new BattleInput(0, hero.Setup.PlayerSlot, hero.Setup.UnitSlot, InputAction.Equip1, hero.Index));
            var healed = 0;
            fight.Ticked += () => healed += Enumerable.Range(0, fight.Events.Count).Count(i => fight.Events[i].Type == BattleEventType.Healed && fight.Events[i].Amount > 0);
            Assert.AreEqual(isHurt, ear.Hear(ms => fight.Pass(ms / 1000), 1500).Contains(Cue.Heal));
            Assert.Greater(healed, 0);
        }

        [Test]
        public void ARaidHasItsOwnMusic()
        {
            var plain = Fights.Start(1);
            var ids = plain.Figures.Select(f => Words.IsGiant(f.Id) ? Fights.Config.Tables.EnemyTable.All.First(e => e.Kind == Game.Config.EnemyKind.WeeklyRaid).Id : f.Id).ToArray();
            using var ear = new Ear();
            new FightCues(new Fight(plain.Rules, plain.Setup, 1, ids, Fights.Config.Combat.Auto.SoloSpeeds), Words, null).Begin();
            Assert.AreEqual(Track.WeeklyRaid, ear.Music);
        }

        /// <summary>The line was gone, and the rest of the fight runs by unseen: nothing of it is heard, but the music knows how it ended.</summary>
        [Test]
        public void ItEndsWhileItCatchesUp()
        {
            var plain = Fights.Start(1);
            var fight = new Fight(plain.Rules, plain.Setup, 1, plain.Figures.Select(f => f.Id).ToArray(), Fights.Config.Combat.Auto.CoopSpeeds, new Far());
            using var ear = new Ear();
            new FightCues(fight, Words, null).Begin();
            Assert.IsEmpty(ear.Hear(ms => fight.Pass(ms / 1000), 20_000).Where(c => c != Cue.Defeat));
            Assert.IsTrue(fight.IsOver);
            Assert.AreEqual(fight.State.Outcome == BattleOutcome.Victory ? Track.Victory : Track.Defeat, ear.Music);
        }

        /// <summary>The ball is heard when it is at the card, and not when it leaves the enemy. A red one, for the boss, is not heard. Many at once are not a rattle.</summary>
        [Test]
        public void AGoldBallIsHeardWhereItArrives()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            using var ear = new Ear();
            new FightCues(desk.Fight, Words, null).Begin(desk.Overlay.Hands, desk.Overlay.Balls);
            var giant = desk.Fight.Figures.Last(f => f.IsEnemy).Unit.Index;
            desk.Fight.Clock.Set(Hold.CutIn, true); // nobody hits, and what flies goes on
            ear.Hear(_ => desk.Overlay.Draw(Fights.Picture), 200);
            desk.Overlay.Balls.Drop(giant, 0, false);
            var first = ear.Hear(_ => desk.Overlay.Draw(Fights.Picture), BallWay.Seconds * 1000 - 50);
            CollectionAssert.DoesNotContain(first, Cue.GoldBall);
            CollectionAssert.AreEqual(new[] { Cue.GoldBall }, ear.Hear(_ => desk.Overlay.Draw(Fights.Picture), 200));
            desk.Overlay.Balls.Drop(giant, giant, true);
            CollectionAssert.DoesNotContain(ear.Hear(_ => desk.Overlay.Draw(Fights.Picture), 1500), Cue.GoldBall);
            for (var i = 0; i < Balls.Most; i++) desk.Overlay.Balls.Drop(giant, i % 4, false);
            Assert.That(ear.Hear(_ => desk.Overlay.Draw(Fights.Picture), 1500).Count(c => c == Cue.GoldBall), Is.InRange(3, 11));
        }

        [Test]
        public void CardsAreTouchedToo()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            using var ear = new Ear();
            new FightCues(desk.Fight, Words, null).Begin(desk.Overlay.Hands);
            Assert.AreEqual(Cue.Roar, ear.Hear(_ => desk.Rest(Fights.Picture), 100).First(), "the giant says that he is there");
            desk.Overlay.Hands.Pressed(new TouchPlace(PlaceKind.Card, 0), 10, 10);
            Assert.AreEqual(Cue.Tap, ear.Strongest);
            Assert.AreEqual(0, Readiness.ArtsLevel(desk.Overlay.Mine[0].Unit), "nothing for an Arts yet");
            desk.Overlay.Hands.Flicked(0);
            Assert.AreEqual(Cue.Refused, ear.Strongest);
        }

        /// <summary>A giant roars once, as his fight begins. Heroes say that they go and that they are ready, and who falls is heard.</summary>
        [Test]
        public void WhoComesWhoGoesAndWhoFalls()
        {
            var fight = Fights.Start(1);
            using var ear = new Ear();
            var said = new List<Cue>();
            new FightCues(fight, Words, null).Begin();
            var strongest = Cues.Listener!;
            Cues.Listener = cue => { said.Add(cue); strongest(cue); };
            var (skills, falls) = (0, 0);
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                {
                    var e = fight.Events[i];
                    if (e.Type == BattleEventType.ActionStarted && e.Source >= 0 && !fight.Figures[e.Source].IsEnemy && (ActionSlot)e.Kind == ActionSlot.Skill) skills++;
                    if (e.Type == BattleEventType.UnitDied && e.Target >= 0) falls++;
                }
            };
            ear.Hear(ms => fight.Pass(ms / 1000), 120_000);
            Assert.AreEqual(1, said.Count(c => c == Cue.Roar));
            Assert.AreEqual(Cue.Roar, said[0]);
            Assert.Greater(skills, 0);
            Assert.AreEqual(skills, said.Count(c => c == Cue.SkillCalled));
            Assert.AreEqual(falls, said.Count(c => c is Cue.EnemyFalls or Cue.HeroFalls));
            Assert.Greater(said.Count(c => c == Cue.ArtsReady), 0);
        }

        private sealed class Far : IFightSource
        {
            public int Tick => 1_000_000;
            public IReadOnlyList<BattleInput> Inputs => Array.Empty<BattleInput>();
            public ulong? HashAfter(int tick) => null;
            public void Begins(Fight fight) { }
            public void Press(BattleInput input) { }
            public void Pass(float seconds) { }
            public void Differs(int tick) { }
        }

        /// <summary>The strongest cue of each picture, as SoundBoard takes it. It is not used here: that would lead every test of a fight to all of the menus.</summary>
        private sealed class Ear : IDisposable
        {
            private readonly Action<Cue>? _before = Cues.Listener;
            private readonly Action<Track, bool>? _musicBefore = Cues.MusicListener;
            private Cue? _strongest;

            public Ear()
            {
                Cues.Listener = cue => _strongest = _strongest > cue ? _strongest : cue;
                Cues.MusicListener = (track, upper) => (Music, Upper) = (track, upper);
            }

            public Cue? Strongest => _strongest;
            public Track? Music { get; private set; }
            public bool Upper { get; private set; }

            public List<Cue> Hear(Action<float> pass, float milliseconds)
            {
                var heard = new List<Cue>();
                for (var t = 0f; t < milliseconds; t += Fights.Picture * 1000)
                {
                    _strongest = null;
                    pass(Fights.Picture * 1000);
                    if (_strongest is { } cue) heard.Add(cue);
                }
                return heard;
            }

            public void Dispose() => (Cues.Listener, Cues.MusicListener) = (_before, _musicBefore);
        }
    }
}
