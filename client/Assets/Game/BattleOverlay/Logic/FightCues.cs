using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Sim;

namespace Game.BattleOverlay
{
    /// <summary>
    /// What a fight lets be heard beside its blows, which belong to Impact: that heroes are healed or grow stronger, the warning of a boss, a defeat, and the music. It lives as
    /// long as the fight.
    /// </summary>
    public sealed class FightCues
    {
        /// <summary>Less health than this share comes back with every blow or from second to second: that is not told each time.</summary>
        private const long LeastHealBp = 500;

        /// <summary>From here down the music of a giant has its second layer (spec 16).</summary>
        private const long UpperUnderBp = 5000;

        private readonly Fight _fight;
        private readonly Track _track;
        private readonly Figure? _giant;
        private readonly bool[] _isReady;
        private bool _hasBegun;

        /// <param name="order">Null: the test fight.</param>
        public FightCues(Fight fight, FightWords words, FightOrder? order)
        {
            _fight = fight;
            _isReady = new bool[fight.Figures.Count];
            _giant = fight.Figures.LastOrDefault(f => f.IsEnemy && words.IsGiant(f.Id));
            _track = _giant != null ? words.IsRaidBoss(_giant.Id) ? Track.WeeklyRaid : Track.GiantBoss
                // The same stage has the same music each time.
                : Track.Battle1 + (order?.Stage ?? FightOrder.TestStage).Sum(c => c) % 3;
        }

        /// <param name="hands">The cards, items and buttons, which are no parts of the kit. Null: nobody plays here.</param>
        /// <param name="balls">What flies to the cards.</param>
        public void Begin(Hands? hands = null, Balls? balls = null)
        {
            if (balls != null) balls.Arrived += () => Cues.Say(Cue.GoldBall);
            _fight.Ticked += Read;
            _fight.Skipped += Skip;
            _fight.Passed += Roar;
            LookWhoIsReady();
            Play();
            if (hands == null) return;
            hands.Touched += (_, x, y) => Cues.Say(Cue.Tap);
            hands.Refused += (_, why) => Cues.Say(Cue.Refused);
            hands.Swiped += _ => Cues.Say(Cue.Swipe);
        }

        /// <summary>What nobody sees is not heard, but the fight can end in it.</summary>
        private void Skip()
        {
            _hasBegun = true;
            LookWhoIsReady();
            Play();
        }

        /// <summary>In the first picture he stands there alone, and says so.</summary>
        private void Roar()
        {
            if (!_hasBegun && _giant != null) Cues.Say(Cue.Roar);
            _hasBegun = true;
            _fight.Passed -= Roar;
        }

        private bool LookWhoIsReady()
        {
            var isNew = false;
            for (var i = 0; i < _isReady.Length; i++)
            {
                var ready = IsHero(i) && _fight.Figures[i].Unit.Alive && Readiness.ArtsLevel(_fight.Figures[i].Unit) > 0;
                isNew |= ready && !_isReady[i];
                _isReady[i] = ready;
            }
            return isNew;
        }

        private void Read()
        {
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Type)
                {
                    case BattleEventType.BossWarning: Cues.Say(Cue.Warning); break;
                    case BattleEventType.Healed when IsHero(e.Target) && e.Amount * SimInfo.FullBp >= LeastHealBp * _fight.Figures[e.Target].Unit.MaxHealth: Cues.Say(Cue.Heal); break;
                    // What a hero brings into the fight is there before its first tick, so it does not come by here.
                    case BattleEventType.BuffStarted when IsHero(e.Target) && e.Amount > 0: Cues.Say(Cue.Strengthen); break;
                    case BattleEventType.ActionStarted when IsHero(e.Source) && (ActionSlot)e.Kind == ActionSlot.Skill: Cues.Say(Cue.SkillCalled); break;
                    case BattleEventType.UnitDied when e.Target >= 0: Cues.Say(IsHero(e.Target) ? Cue.HeroFalls : Cue.EnemyFalls); break;
                    case BattleEventType.BattleEnded when (BattleOutcome)e.Kind != BattleOutcome.Victory: Cues.Say(Cue.Defeat); break;
                }
            }
            if (LookWhoIsReady() && !_fight.IsOver) Cues.Say(Cue.ArtsReady);
            Play();
        }

        private void Play()
        {
            if (_fight.IsOver) Cues.Play(_fight.State.Outcome == BattleOutcome.Victory ? Track.Victory : Track.Defeat);
            else Cues.Play(_track, _giant != null && _giant.Unit.Health * SimInfo.FullBp < UpperUnderBp * _giant.Unit.MaxHealth);
        }

        private bool IsHero(int unit) => unit >= 0 && !_fight.Figures[unit].IsEnemy;
    }
}
