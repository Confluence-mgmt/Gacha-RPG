using System;
using System.IO;
using System.Threading;
using Game.Sim;

namespace Game.Resume
{
    /// <summary>
    /// Adds the taps of one fight to its file, on a thread of its own: whoever hands them over never waits for the disk and makes no
    /// garbage. What reached the system stays when the app is killed; the disk itself is asked to be sure at each tap, and every few seconds beside that.
    /// </summary>
    public sealed class TapWriter : IDisposable
    {
        /// <summary>So often it writes how far the fight is when nobody taps, and so often it makes sure that this survives an empty battery.</summary>
        public const int EveryTicks = 3, SureEveryTicks = 5 * SimInfo.TicksPerSecond;
        public const int TryAgainMs = 1000;

        private readonly object _gate = new object();
        private readonly Func<bool, Stream> _open;
        private readonly Action _drop;
        private readonly Action<string> _report;
        private readonly Thread _thread;
        private BattleInput[] _taps = new BattleInput[64], _out = new BattleInput[64];
        private byte[]? _head;
        private byte[] _block = new byte[SavedFight.SizeOf(64)];
        private Stream? _file;
        private int _count, _tick, _taken, _written, _sure;
        private long _length;
        private ulong _hash, _sum;
        private bool _hasNew, _wantsNow, _wantsSure, _ends, _failed;

        /// <param name="open">Opens the file, on the thread of this one. True: as a new one.</param>
        /// <param name="drop">Takes the file away, on the same thread.</param>
        /// <param name="saved">What it holds already: it goes on behind that. Null: a new file.</param>
        public TapWriter(Func<bool, Stream> open, Action drop, FightName name, SavedFight? saved, ulong startHash, Action<string> report)
        {
            (_open, _drop, _report) = (open, drop, report);
            if (saved == null)
            {
                _head = SavedFight.Begin(name, startHash, ref _sum);
                (_wantsNow, _written) = (true, -1);
            }
            else
            {
                (_sum, _length) = (saved.Sum, saved.Length);
                _tick = _taken = _written = _sure = saved.Marks[saved.Marks.Count - 1].Tick;
            }
            _thread = new Thread(Run) { IsBackground = true, Name = "taps of a fight" };
            _thread.Start();
        }

        /// <summary>All up to this tick is in the file. -1: nothing yet.</summary>
        public int Written => Volatile.Read(ref _written); // no lock in every picture

        /// <summary>It cannot write now, and tries again and again.</summary>
        public bool Fails => Volatile.Read(ref _failed);

        /// <summary>It has let go of the file. After Dispose this can take longer, when the disk hangs.</summary>
        public bool IsDone => !_thread.IsAlive;

        /// <summary>The fight has played this tick with these taps. All in one step: the thread may take what is there at any moment, and a mark must not hold a tap that comes after it.</summary>
        /// <param name="now">Do not wait for the next mark.</param>
        public void Reached(int tick, ulong hash, BattleInput[] taps, int count, bool now)
        {
            lock (_gate)
            {
                while (_taps.Length < _count + count) Array.Resize(ref _taps, _taps.Length * 2);
                Array.Copy(taps, 0, _taps, _count, count);
                _count += count;
                (_tick, _hash, _hasNew) = (tick, hash, true);
                if (!now && _count == 0 && tick - _taken < EveryTicks) return;
                _wantsNow = true;
                Monitor.PulseAll(_gate);
            }
        }

        /// <summary>For when the app goes to the back: waits until all is on the disk, but never longer than this.</summary>
        public void Settle(int milliseconds)
        {
            var end = Environment.TickCount + milliseconds;
            lock (_gate)
            {
                (_wantsNow, _wantsSure) = (true, true);
                Monitor.PulseAll(_gate);
                while ((_written < _tick || _sure < _tick) && !_failed && !_ends && end - Environment.TickCount is var left && left > 0) Monitor.Wait(_gate, left);
            }
        }

        /// <summary>Writes what is there, and lets go of the file.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                _ends = true;
                Monitor.PulseAll(_gate);
            }
            _thread.Join(2000);
        }

        private void Run()
        {
            while (true)
            {
                int count, tick;
                ulong hash;
                bool sure, ends;
                lock (_gate)
                {
                    while (!_wantsNow && !_ends) Monitor.Wait(_gate);
                    (count, tick, hash, sure, ends) = (_hasNew ? _count : 0, _hasNew ? _tick : -1, _hash, _wantsSure || _ends, _ends);
                    if (_hasNew)
                    {
                        (_taps, _out) = (_out, _taps);
                        _count = 0;
                        _taken = tick;
                    }
                    (_hasNew, _wantsNow, _wantsSure) = (false, false, false);
                }
                var isWritten = Put(tick, hash, count, sure);
                if (isWritten && !ends) continue;
                try { _file?.Dispose(); }
                catch (Exception) { } // nobody can do more
                _file = null;
                return;
            }
        }

        /// <summary>At once, not at the next try: the app can be closed before that, and a file with a half block at its end is refused. An empty one too, so that goes.</summary>
        private void CutBack()
        {
            try
            {
                if (_length == 0)
                {
                    _drop();
                    return;
                }
                using var file = _open(false);
                file.SetLength(_length);
            }
            catch (Exception) { } // the next try does it
        }

        /// <summary>Tries until it works. False: it did not, and the fight is over.</summary>
        private bool Put(int tick, ulong hash, int count, bool sure)
        {
            var size = 0;
            if (tick >= 0)
            {
                if (_block.Length < SavedFight.SizeOf(count)) _block = new byte[SavedFight.SizeOf(_out.Length)];
                // The head has its sum in _sum already, and is not in the file before it is written.
                size = SavedFight.Write(_block, tick, hash, _out, count, ref _sum);
            }
            while (true)
            {
                try
                {
                    if (_file == null)
                    {
                        _file = _open(_length == 0);
                        // CutBack may have failed too, and the block after a half one could not be read.
                        _file.SetLength(_length);
                        _file.Position = _length;
                    }
                    if (_head != null) _file.Write(_head, 0, _head.Length);
                    if (size > 0) _file.Write(_block, 0, size);
                    sure |= count > 0 || _head != null || tick - _sure >= SureEveryTicks;
                    if (sure && _file is FileStream real) real.Flush(true);
                    else _file.Flush();
                    _length += size + (_head?.Length ?? 0);
                    _head = null;
                    break;
                }
                catch (Exception e)
                {
                    if (!_failed) _report("the taps of a fight cannot be kept: " + e.GetType().Name);
                    try { _file?.Dispose(); }
                    catch (Exception) { } // it is opened anew
                    _file = null;
                    CutBack();
                    lock (_gate)
                    {
                        _failed = true;
                        Monitor.PulseAll(_gate);
                        if (_ends) return false;
                        var again = Environment.TickCount + TryAgainMs;
                        while (!_ends && again - Environment.TickCount is var left && left > 0) Monitor.Wait(_gate, left);
                    }
                }
            }
            lock (_gate)
            {
                _failed = false;
                if (tick >= 0 || _written < 0) _written = Math.Max(0, tick); // the head holds the start
                if (sure) _sure = _written;
                Monitor.PulseAll(_gate);
            }
            return true;
        }
    }
}
