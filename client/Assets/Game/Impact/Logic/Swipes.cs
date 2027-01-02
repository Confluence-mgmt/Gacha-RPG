using System;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using static Game.Impact.ImpactRows;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    // A flick is answered in its own picture (T-258). The sim hears of it when the player is done, and its rules stay as they are.
    public sealed partial class ImpactShow
    {
        /// <summary>After the last cut-in of several the field stands so long, with all of them poised. In ms.</summary>
        private const float ChainStill = 400;

        private readonly ActionSlot[] _aheadAt; // and for this one
        private readonly bool[] _isAhead; // his cut-in has been called by a flick, and the sim has not begun his Arts yet
        private readonly bool[] _isLate; // there was no time left for his cut-in, or no light for his picture in that time
        private readonly bool[] _cameLate; // and then it came: once for each Arts
        private readonly Casting _casting;
        private int _chain;
        private float _seconds;

        /// <summary>Who stands where while he works on an Arts.</summary>
        internal Casting Casting => _casting;

        /// <summary>A flick has chosen this Arts, or raised it to this one.</summary>
        /// <param name="unit">The place in Fight.Figures.</param>
        /// <param name="isSoon">He can begin soon. If not, he is only lit, and his cut-in comes with his Arts.</param>
        public void Swipe(int unit, ActionSlot level, bool isSoon)
        {
            if (_layout == null || _fight.IsOver) return;
            _hits.Answer(unit, TintOf(_fight.Figures[unit].Unit.Config.Element), _time, _layout);
            // No time is left for one more cut-in now: then his comes with his Arts too, when the fight has gone on for a while.
            if (!isSoon || (!_isAhead[unit] && Seen.Mode != CutInMode.Off && !HasTimeFor(_waits + 1))) return;
            _casting.Call(unit, level);
            var was = _isAhead[unit];
            _isAhead[unit] = true;
            // He waits already, and has had his cut-in or still gets it: the same flick again is lit, and nothing is played twice.
            if (!was) (_isLate[unit], _cameLate[unit]) = (false, false);
            var isTheSame = was && level <= _aheadAt[unit];
            if (!was || level > _aheadAt[unit]) _aheadAt[unit] = level;
            if (isTheSame) return;
            if (Seen.Mode == CutInMode.Off) return;
            if (_isOn && _goodbye <= 0 && _now.Unit == unit && was)
            {
                if (level > _now.Level && HasTimeFor(_waits + 1)) Raise(level);
                return;
            }
            for (var i = 0; i < _waits; i++)
            {
                if (_waiting[i].Unit != unit) continue;
                _waiting[i].Level = level;
                return;
            }
            Call(unit, level);
        }

        /// <summary>What a flick has called does not come. A cut-in that runs already runs to its end.</summary>
        public void Drop(int unit)
        {
            if (!_isAhead[unit]) return;
            _isAhead[unit] = false;
            _casting.Drop(unit);
            for (var i = 0; i < _waits; i++)
            {
                if (_waiting[i].Unit != unit) continue;
                Array.Copy(_waiting, i + 1, _waiting, i, --_waits - i);
                return;
            }
        }

        /// <summary>The same hero in the same place, one step higher: as one cut-in follows another, without a field between them.</summary>
        private void Raise(ActionSlot level)
        {
            if (_waits == MostWaiting) _waits--;
            Array.Copy(_waiting, 0, _waiting, 1, _waits++);
            _waiting[0] = new Called { Unit = _now.Unit, Level = level, IsMine = _now.IsMine, IsWhole = _now.IsWhole };
            var (ms, chain, isThere) = (_ms, _chain, _hasRushed);
            if (!isThere) _isOn = false; // nobody has seen him yet: he comes at once as what he is now
            Begin();
            if (!isThere) _ms = ms;
            _chain = chain;
        }

        // ---- How long the fight may stand

        /// <summary>However somebody swipes, the fight stands at most so long in a row for cut-ins. Those that wait share what is left of it, and for who finds nothing left it comes later, when his Arts begins. In ms.</summary>
        private const float MostStandsMs = 2500;

        /// <summary>After so long a way on, all of it is there again, and after less so much less.</summary>
        private const float GoesOnMs = 250;

        private float _stood, _stoodAtFirst;
        private float _waited; // for light, in this row of cut-ins

        /// <summary>The breath after the last one. While somebody waited for his light all of them were seen poised already, so it is shorter by that.</summary>
        private float Breath => Math.Max(0, _still - _waited);

        private bool IsHeld => _holds && (_isWaitedFor || (_fight.Clock.Holds & Hold.CutIn) != 0);

        private void Stands(float ms)
        {
            if (_isWaitedFor)
            {
                _waited += ms;
                return; // it hardly goes on, but it does not stand: whoever waits for his light takes nothing from those after him
            }
            _stood = IsHeld ? _stood + ms : Math.Max(0, _stood - (ms * MostStandsMs / GoesOnMs));
        }

        /// <summary>So long each needs, its light included, for its picture to be seen. In ms.</summary>
        private const float EachNeedsMs = 500;

        /// <summary>Whom one has seen for so long one knows: nobody who has come goes sooner for the next one. In ms.</summary>
        private const float KnownAfterMs = 280;

        /// <summary>A latecomer is seen for so long, and the fight stands for it. In ms.</summary>
        private const float LateMs = 420;

        /// <summary>And he comes as long as his heaviest blow is still so far away, in ticks: his light ones fall while the one before him strikes.</summary>
        private const float LateBefore = 5;

        private void StandForHim()
        {
            if (_holds) _fight.Clock.Set(Hold.CutIn, true);
            (_length, _still) = (_ms + LateMs, 0);
        }

        /// <summary>It had to end before the light had room for his picture: that comes as he begins. Whoever was seen, for however short a time, does not come twice.</summary>
        private void WasHeSeen() => _isLate[_now.Unit] |= _holds && _painting != null && !_came && !_cameLate[_now.Unit] && _goodbye <= 0;

        /// <summary>Who began when no time was left has his cut-in now, when the fight has gone on for a moment and he has not struck yet.</summary>
        private void Latecomers()
        {
            for (var i = 0; i < _isLate.Length && !_isOn; i++)
            {
                if (!_isLate[i]) continue;
                var unit = _fight.Figures[i].Unit;
                var canCome = unit.Alive && !_fight.IsOver && unit.Action.Phase != ActionPhase.None && IsArts(unit.Action.Slot) && (unit.Action.NextHit == 0 || BattleOverlay.Climax.Left(_fight, unit) > LateBefore);
                if (_isAhead[i] || (canCome && !HasTimeFor(1))) continue; // his Arts is still to come, or no time yet
                (_isLate[i], _cameLate[i]) = (false, true);
                if (canCome) Call(i, unit.Action.Slot, true);
            }
        }

        /// <summary>For so many more each is still seen, and the breath after the last one is left.</summary>
        private bool HasTimeFor(int more) => !_holds || _stood + (more * EachNeedsMs) + (_isOn ? ChainStill + Math.Max(0, EachNeedsMs - (_stood - _stoodAtFirst)) : 0) <= MostStandsMs;

        /// <summary>Others wait, and his part of the time is over, whether the light had room for his picture or not.</summary>
        private bool IsItsTimeOver(float ms) => _holds && _stood + ms - _stoodAtFirst >= ((MostStandsMs - ChainStill - _stoodAtFirst) / (_waits + 1)) + (_came || _painting == null ? 0 : RatherWaitsMs);

        /// <summary>The light mostly has room for the next picture right after the time of this one: then his comes, and those who follow have a little less. Else only his name was seen. In ms.</summary>
        private const float RatherWaitsMs = 300;

        /// <summary>The last one ends in time, and on the way it always goes.</summary>
        private void EndInTime(CutInSteps steps)
        {
            if (!IsHeld) return;
            var over = _length + _still - _ms - (MostStandsMs - _stood);
            if (over <= 0) return;
            // Several end with the breath in which all of them stand there poised. One alone rather gives some of that than of its picture.
            var breath = Math.Min(_still, _chain > 1 ? Math.Max(0, over - Math.Max(0, _length - _ms - steps.ExitMs)) : over);
            _still -= breath;
            _length = Math.Max(Math.Min(_length, _ms + steps.ExitMs), _length - (over - breath));
        }

        /// <summary>The sim begins an Arts whose cut-in a flick has called already.</summary>
        private bool WasCalled(int unit)
        {
            if (!_isAhead[unit]) return false;
            _isAhead[unit] = false;
            return true;
        }
    }
}
