using System;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Sim;
using static Game.Impact.ImpactRows;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    // The heaviest blows of two heroes never fall into one another (T-258). By hand their orders keep them apart (Hands). On Auto the sim has them fall as it likes, so here the time between them goes slower.
    public sealed partial class ImpactShow
    {
        /// <summary>In seconds on a real clock, with a picture to spare.</summary>
        private const float ClimaxApart = .3f, APicture = 1 / 30f;

        /// <summary>It never stands quite still: that would look as if the app hangs.</summary>
        private const float Slowest = .06f;

        /// <summary>
        /// While somebody who was asked for waits for the one before him, the fight runs faster: one after the other they need as long as they did when they lay over each other (T-264, ChainLengthTests).
        /// At the usual speed it still runs slower than the button for it lets it.
        /// </summary>
        private const float HurriesSlow = 1.2f, HurriesFast = 1.5f;

        /// <summary>So much faster or slower it gets in a second: nobody sees a step.</summary>
        private const float HurriesBy = 2.5f;

        private float _hurry = 1;

        private double _climaxAt = double.NegativeInfinity;
        private int _climaxOf = -1;

        private void Climaxes(in BattleEvent hit)
        {
            if (hit.Source < 0 || _fight.Figures[hit.Source].IsEnemy) return;
            foreach (var action in _fight.Figures[hit.Source].Unit.Config.Actions)
                if (action.Id == hit.ActionId && IsArts(action.Slot) && Climax.HitOf(action) == hit.HitIndex) (_climaxAt, _climaxOf) = (_time, hit.Source);
        }

        private void KeepApart(float seconds)
        {
            var wanted = _fight.Source == null && Casting.HasQueue && !_fight.IsOver ? _fight.Clock.Speed > 1 ? HurriesFast : HurriesSlow : 1;
            if (!_fight.Clock.IsHeld) _hurry = wanted > _hurry ? Math.Min(wanted, _hurry + (HurriesBy * seconds)) : Math.Max(wanted, _hurry - (HurriesBy * seconds));
            _fight.Pace = _hurry;
            var needs = ClimaxApart + APicture - (_time - _climaxAt);
            if (_fight.Source != null || needs <= 0 || _fight.IsOver) return;
            for (var i = 0; i < _fight.Figures.Count && !_fight.Figures[i].IsEnemy; i++)
            {
                if (i == _climaxOf || !_fight.Figures[i].Unit.Alive || Climax.Left(_fight, _fight.Figures[i].Unit) is not { } left) continue;
                var has = (left - _fight.Clock.Blend) / SimInfo.TicksPerSecond / _fight.Clock.Speed;
                if (has < needs) _fight.Pace = _hurry = Math.Min(_hurry, Math.Max(Slowest, (float)(has / needs))); // and from there it gets faster bit by bit
            }
        }
    }
}
