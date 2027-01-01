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
            if (!isSoon) return;
            _casting.Call(unit, level);
            var was = _isAhead[unit];
            _isAhead[unit] = true;
            // He waits already, and has had his cut-in or still gets it: the same flick again is lit, and nothing is played twice.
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

        /// <summary>However somebody swipes, the fight stands at most so long in a row for cut-ins. Those that wait share what is left of it, and who finds nothing left has his Arts without one. In ms.</summary>
        private const float MostStandsMs = 2500;

        /// <summary>So long it has to go on in between, or for the player it is one stand.</summary>
        private const float GoesOnMs = 500;

        private float _stood, _stoodAtFirst, _ran;

        private bool IsHeld => _holds && (_fight.Clock.Holds & Hold.CutIn) != 0;

        private void Stands(float ms)
        {
            if (IsHeld) (_stood, _ran) = (_stood + ms, 0);
            else if (_stood > 0 && (_ran += ms) >= GoesOnMs) _stood = 0;
        }

        /// <summary>For so many more each can still be read.</summary>
        private bool HasTimeFor(int more) => !_holds || _stood + (more * _rules.CutIns.WaitingStopMs) <= MostStandsMs - (_isOn ? Math.Max(0, _rules.CutIns.WaitingStopMs - (_stood - _stoodAtFirst)) : 0);

        /// <summary>Others wait, and his part of the time is over, whether the light had room for his picture or not.</summary>
        private bool IsItsTimeOver(float ms) => _holds && _stood + ms - _stoodAtFirst >= (MostStandsMs - _stoodAtFirst) / (_waits + 1);

        /// <summary>The last one ends in time, and on the way it always goes.</summary>
        private void EndInTime(CutInSteps steps)
        {
            if (!IsHeld) return;
            var over = _length + _still - _ms - (MostStandsMs - _stood);
            if (over <= 0) return;
            var still = Math.Min(_still, over);
            _still -= still;
            _length = Math.Max(Math.Min(_length, _ms + steps.ExitMs), _length - (over - still));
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
