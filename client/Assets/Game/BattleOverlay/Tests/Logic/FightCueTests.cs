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
            var fight = lasts ? Fights.Start(1, Fights.WithALastingBoss) : Fights.Start(1);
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
