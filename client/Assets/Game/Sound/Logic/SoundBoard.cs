using System;
using Game.App;
using Game.Comfort;

namespace Game.Audio
{
    /// <summary>One sound to be played now.</summary>
    public readonly struct SoundNow
    {
        public SoundNow(Cue cue, float pitch, float loud) => (Cue, Pitch, Loud) = (cue, pitch, loud);

        public Cue Cue { get; }

        /// <summary>1: as it was made.</summary>
        public float Pitch { get; }

        /// <summary>0 to 1, with what the player has set.</summary>
        public float Loud { get; }
    }

    /// <summary>What the three sliders of Options say, 0 to 1.</summary>
    public static class Levels
    {
        public static float Music(ComfortSettings settings) => settings.MusicVolume / (float)ComfortSettings.LoudestVolume;
        public static float Effects(ComfortSettings settings) => settings.EffectsVolume / (float)ComfortSettings.LoudestVolume;

        /// <summary>Nobody speaks yet. Whoever brings the first voice takes this.</summary>
        public static float Voice(ComfortSettings settings) => settings.VoiceVolume / (float)ComfortSettings.LoudestVolume;
    }

    /// <summary>
    /// Decides what is heard. One picture, one sound: the most important one. The same one again waits a little, numbers and levels climb, and no tap
    /// is quite like the one before.
    /// </summary>
    public sealed class SoundBoard
    {
        /// <summary>A tap five hundred times: so much higher or lower, and so much softer, each one is.</summary>
        private const float PitchAway = .03f, Softer = .15f;

        private static readonly int Kinds = Enum.GetValues(typeof(Cue)).Length;

        private readonly double[] _last = new double[Kinds];
        private readonly int[] _climbed = new int[Kinds];
        private readonly Func<float> _volume;
        private readonly Func<Cue, bool> _has;
        private uint _dice = 0x2545F491;
        private double _time;
        private Cue? _next;
        private float _turn;

        /// <param name="volume">Of effects, 0 to 1. Asked for each sound.</param>
        /// <param name="has">Whether this cue has a sound now. One without takes the picture from no other: a tap that opens a page is heard as a tap as long as pages are silent. Null: all have.</param>
        public SoundBoard(Func<float> volume, Func<Cue, bool>? has = null)
        {
            _volume = volume;
            _has = has ?? (_ => true);
            for (var i = 0; i < Kinds; i++) _last[i] = double.NegativeInfinity;
        }

        /// <summary>The app is not in front, somebody calls, or the phone is mute. What happens meanwhile is not heard later either.</summary>
        public bool IsMute { get; set; }

        public void Say(Cue cue)
        {
            if ((_next == null || cue > _next) && _has(cue)) _next = cue;
        }

        /// <summary>Once for each picture, after everything in it has happened. False: there is nothing to hear.</summary>
        public bool Take(float milliseconds, out SoundNow sound)
        {
            sound = default;
            _time += milliseconds;
            var next = _next;
            _next = null;
            if (!(next is { } cue) || IsMute) return false;
            var volume = _volume();
            var i = (int)cue;
            var since = _time - _last[i];
            if (!(volume > 0) || since < Gap(cue)) return false;
            _last[i] = _time;
            var (within, most) = Climbs(cue);
            _climbed[i] = since <= within ? Math.Min(most, _climbed[i] + 1) : 0;
            sound = new SoundNow(cue, Step(cue, _climbed[i]) * (IsTouch(cue) ? Another() : 1), Math.Min(1, volume) * (IsTouch(cue) ? 1 - Softer * Roll() : 1));
            return true;
        }

        /// <summary>What a finger does, over and over, and what flies to the cards. A number that runs climbs instead.</summary>
        private static bool IsTouch(Cue cue) => cue >= Cue.GoldBall && cue <= Cue.Page;

        /// <summary>So long after itself it is not heard again, in milliseconds.</summary>
        private static float Gap(Cue cue) => cue switch
        {
            Cue.Count => 60,
            Cue.GoldBall => 90,
            Cue.Heal => 600,
            Cue.Strengthen => 600,
            Cue.Warning => 1500,
            _ => 40,
        };

        /// <summary>What comes again so soon goes on climbing, in so many steps at most.</summary>
        private static (float Within, int Most) Climbs(Cue cue) => cue switch
        {
            Cue.Count => (250, 24),
            Cue.Chest => (250, 6),
            Cue.LevelUp => (1500, 4),
            _ => (0, 0),
        };

        /// <summary>Levels climb a scale of five notes, which sounds right wherever it ends.</summary>
        private static float Step(Cue cue, int step) => cue == Cue.LevelUp ? Five[step] : 1 + .02f * step;

        private static readonly float[] Five = { 1, 9 / 8f, 5 / 4f, 3 / 2f, 5 / 3f };

        /// <summary>To the other side of the middle than the last one, so two in a row are never the same.</summary>
        private float Another() => 1 + (_turn = (_turn > 0 ? -1 : 1) * PitchAway * (.25f + .75f * Roll()));

        private float Roll()
        {
            _dice ^= _dice << 13;
            _dice ^= _dice >> 17;
            _dice ^= _dice << 5;
            return _dice / (float)uint.MaxValue;
        }
    }
}
