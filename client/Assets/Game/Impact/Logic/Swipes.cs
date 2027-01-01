using System;
using Game.BattleView;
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
                if (level > _now.Level) Raise(level);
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

        /// <summary>The sim begins an Arts whose cut-in a flick has called already.</summary>
        private bool WasCalled(int unit)
        {
            if (!_isAhead[unit]) return false;
            _isAhead[unit] = false;
            return true;
        }
    }
}
