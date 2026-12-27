using System;
using Game.BattleView;
using Game.Sim;

namespace Game.Resume
{
    /// <summary>
    /// Watches one fight and hands every tap that was played to the writer, with its tick. It holds the fight when the phone is
    /// more than half a second of the fight late with writing: so nobody sees more than that of a fight that a closed app would forget.
    /// </summary>
    public sealed class FightRecorder : IDisposable
    {
        /// <summary>Half a second of the fight. At 2x that is a quarter of a second for the player.</summary>
        public const int MostBehind = SimInfo.TicksPerSecond / 2;

        /// <summary>A disk that takes longer than this, or takes nothing any more, stops no game: the fight goes on, and a closed app goes on from an earlier moment.</summary>
        public const int LongestHoldMs = 2000;

        private readonly Fight _fight;
        private readonly TapWriter _writer;
        private BattleInput[] _new = new BattleInput[32];
        private int _given, _continues, _heldSince;
        private bool _holds, _gaveUp;

        /// <param name="fight">It stands at its start, or where the file ends.</param>
        public FightRecorder(Fight fight, TapWriter writer)
        {
            (_fight, _writer) = (fight, writer);
            (_given, _continues) = (fight.Inputs.Count, fight.State.Continues);
            fight.Ticked += Read;
            fight.Passed += LetGo;
        }

        /// <summary>All up to this tick is in the file.</summary>
        public int Written => _writer.Written;

        /// <summary>The app goes to the back, where it may be ended without a word: waits a moment until all is on the disk.</summary>
        public void Settle(int milliseconds = 500)
        {
            _writer.Settle(milliseconds);
            LetGo(); // nothing is late any more, unless it took longer
        }

        public void Dispose()
        {
            _fight.Ticked -= Read;
            _fight.Passed -= LetGo;
            _writer.Dispose();
            _fight.Clock.Set(Hold.Saving, false);
        }

        /// <summary>After each tick. No garbage, and nothing that waits.</summary>
        private void Read()
        {
            var state = _fight.State;
            // Fight.Inputs leaves it out, because the server writes it itself. Without it the fight would end at the defeat.
            var count = state.Continues != _continues ? 1 : 0;
            if (count == 1) _new[0] = BattleInput.Continue(state.Tick, state.Units[0].Setup.PlayerSlot);
            _continues = state.Continues;
            for (; _given < _fight.Inputs.Count; _given++)
            {
                if (count == _new.Length) Array.Resize(ref _new, count * 2);
                _new[count++] = _fight.Inputs[_given];
            }
            var isOver = _fight.IsOver;
            _writer.Reached(state.Tick, _fight.Hash, _new, count, isOver);
            if (isOver || _gaveUp || state.Tick - _writer.Written < MostBehind || _writer.Fails) return;
            _holds = true;
            _heldSince = Environment.TickCount;
            _fight.Clock.Set(Hold.Saving, true);
        }

        /// <summary>Once for each picture, also while it is held.</summary>
        private void LetGo()
        {
            var isLate = _fight.State.Tick - _writer.Written >= MostBehind;
            if (!isLate) _gaveUp = false;
            if (!_holds) return;
            if (isLate && !_writer.Fails && Environment.TickCount - _heldSince < LongestHoldMs) return;
            _gaveUp = isLate;
            _holds = false;
            _fight.Clock.Set(Hold.Saving, false);
        }
    }
}
