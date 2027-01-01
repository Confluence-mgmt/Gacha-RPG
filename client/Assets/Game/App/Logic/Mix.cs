using System;

namespace Game.App
{
    /// <summary>What belongs together in the ear. The later one matters more: it makes room for itself.</summary>
    public enum Bus { Music, Menu, Blows, Arts }

    /// <summary>Who asks the others to step back, and how long. The numbers: client/Assets/Game/Sound/README.md, "The mix".</summary>
    public enum Room
    {
        /// <summary>A reward, a level, a warning: only the music goes down a little.</summary>
        Moment,
        CutIn,

        /// <summary>The short hush just before a heavy blow. Said again in each picture of it.</summary>
        Hush,
        HeavyBlow,
        Break,
        Portal,
    }

    /// <summary>
    /// The mixer of the game: every voice asks it how loud its bus is now. It is code and not an AudioMixer of Unity, because that one can only be made in the editor, and because a test
    /// can play a whole fight through this one (FightMixTests). It changes nothing but loudness.
    /// </summary>
    public sealed class Mix
    {
        /// <summary>So fast it goes down. Nothing clicks, and it is down before the blow has reached its loudest.</summary>
        private const float DownMs = 15;
        private static readonly int Buses = Enum.GetValues(typeof(Bus)).Length;

        private readonly float[] _down = new float[Buses], _target = new float[Buses], _holds = new float[Buses], _back = new float[Buses];
        private readonly bool[] _goesDown = new bool[Buses];

        /// <summary>The one of the app. SoundKeeper moves its time.</summary>
        public static Mix Now { get; } = new Mix();

        public void Make(Room room)
        {
            switch (room)
            {
                case Room.Moment: Lower(Bus.Music, 4, 300, 700); break;
                case Room.CutIn:
                    Lower(Bus.Music, 4, 500, 600);
                    Lower(Bus.Blows, 5, 300, 300);
                    break;
                case Room.Hush:
                    Lower(Bus.Music, 9, 40, 400);
                    Lower(Bus.Blows, 14, 40, 200);
                    Lower(Bus.Menu, 9, 40, 200);
                    break;
                case Room.HeavyBlow:
                    Lower(Bus.Music, 8, 450, 700);
                    Lower(Bus.Blows, 9, 450, 350);
                    Lower(Bus.Menu, 6, 300, 300);
                    break;
                case Room.Break:
                    Lower(Bus.Music, 12, 900, 900);
                    Lower(Bus.Blows, 9, 600, 400);
                    Lower(Bus.Menu, 9, 400, 300);
                    break;
                case Room.Portal: Lower(Bus.Music, 10, 900, 1200); break;
            }
        }

        /// <summary>0 to 1.</summary>
        public float Loud(Bus bus) => _down[(int)bus] <= 0 ? 1 : (float)Math.Pow(10, -_down[(int)bus] / 20);

        /// <summary>Once for each picture, on a real clock.</summary>
        public void Tick(float milliseconds)
        {
            if (!(milliseconds > 0)) return;
            for (var i = 0; i < Buses; i++)
            {
                if (_target[i] <= 0) continue;
                var left = milliseconds;
                if (_goesDown[i])
                {
                    var needs = (_target[i] - _down[i]) / _target[i] * DownMs;
                    _down[i] = Math.Min(_target[i], _down[i] + (_target[i] * left / DownMs));
                    if (left < needs) continue;
                    left -= needs;
                    _goesDown[i] = false;
                }
                var over = left - _holds[i];
                _holds[i] = Math.Max(0, -over);
                if (over <= 0) continue;
                _down[i] = Math.Max(0, _down[i] - (_target[i] * over / _back[i]));
                if (_down[i] <= 0) _target[i] = 0;
            }
        }

        /// <summary>A new scene begins with everything up.</summary>
        public void Forget()
        {
            Array.Clear(_down, 0, Buses);
            Array.Clear(_target, 0, Buses);
            Array.Clear(_holds, 0, Buses);
            Array.Clear(_goesDown, 0, Buses);
        }

        /// <summary>Two that ask at once: the lower one counts, and the longer one.</summary>
        private void Lower(Bus bus, float decibels, float holdsMs, float backMs)
        {
            var i = (int)bus;
            var isHeld = _goesDown[i] || _holds[i] > 0;
            _target[i] = Math.Max(Math.Max(decibels, _down[i]), isHeld ? _target[i] : 0);
            _goesDown[i] = _down[i] < _target[i];
            _holds[i] = Math.Max(holdsMs, _holds[i]);
            _back[i] = isHeld ? Math.Max(backMs, _back[i]) : backMs;
        }
    }

    /// <summary>
    /// So many sounds at once and no more. A new one takes a free voice, else that of the least important one, and of those the oldest. What matters less than all that is heard gives way
    /// itself: a small blow never cuts a Break off.
    /// </summary>
    public sealed class VoicePool
    {
        /// <summary>The same one a third time so soon is no third blow, only mud.</summary>
        public const double SameMs = 50;
        public const int MostSame = 2;

        private readonly (int Matters, int What, double From, double Until)[] _voices;

        public VoicePool(int voices)
        {
            _voices = new (int, int, double, double)[voices];
            Empty();
        }

        /// <summary>Which voice may play it. -1: none.</summary>
        /// <param name="matters">How much. More is more.</param>
        /// <param name="what">The family of the sound: two versions of one are the same.</param>
        /// <param name="now">In milliseconds, as the length.</param>
        public int Take(int matters, int what, double now, double lasts)
        {
            int best = -1, same = 0;
            for (var i = 0; i < _voices.Length; i++)
            {
                ref var voice = ref _voices[i];
                if (voice.What == what && now - voice.From < SameMs) same++;
                if (best < 0 || IsBetter(voice, _voices[best], now)) best = i;
            }
            if (same >= MostSame || (_voices[best].Until > now && _voices[best].Matters > matters)) return -1;
            _voices[best] = (matters, what, now, now + lasts);
            return best;
        }

        public void Empty()
        {
            for (var i = 0; i < _voices.Length; i++) _voices[i] = (int.MinValue, -1, double.NegativeInfinity, double.NegativeInfinity);
        }

        private static bool IsBetter(in (int Matters, int What, double From, double Until) a, in (int Matters, int What, double From, double Until) than, double now)
        {
            bool free = a.Until <= now, other = than.Until <= now;
            if (free != other) return free;
            return !free && (a.Matters != than.Matters ? a.Matters < than.Matters : a.From < than.From);
        }
    }

    /// <summary>Which of its versions a sound takes: any, but never the one it had just now.</summary>
    public sealed class Versions
    {
        private readonly System.Collections.Generic.Dictionary<int, int> _last = new System.Collections.Generic.Dictionary<int, int>();

        /// <param name="what">The family.</param>
        /// <param name="count">How many versions there are.</param>
        /// <param name="dice">0 to 1.</param>
        public int Next(int what, int count, float dice)
        {
            if (count <= 1) return 0;
            var next = Math.Min(count - 1, (int)(dice * count));
            if (_last.TryGetValue(what, out var last))
            {
                next = Math.Min(count - 2, (int)(dice * (count - 1)));
                if (next >= last) next++;
            }
            _last[what] = next;
            return next;
        }
    }
}
