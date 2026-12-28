using System;
using System.Collections.Generic;
using Game.App;

namespace Game.Audio.Tests
{
    /// <summary>Hears what a player would hear, picture by picture, and gives the place back to the real one at the end: in Unity that one is there.</summary>
    public sealed class Ear : IDisposable
    {
        private const float Picture = 1000f / 60;

        private readonly Action<Cue>? _before = Cues.Listener;
        private readonly Action<Track, bool>? _musicBefore = Cues.MusicListener;

        public Ear()
        {
            Cues.Listener = Board.Say;
            Cues.MusicListener = (track, upper) => (Music, Upper) = (track, upper);
        }

        public SoundBoard Board { get; } = new SoundBoard(() => 1);
        public Track? Music { get; private set; }
        public bool Upper { get; private set; }

        /// <summary>Lets this time pass and says what was heard in it, in order.</summary>
        public List<Cue> Hear(Action<float> pass, float milliseconds)
        {
            var heard = new List<Cue>();
            Take(0);
            for (var t = 0f; t < milliseconds; t += Picture)
            {
                pass(Picture);
                Take(Picture);
            }
            return heard;

            void Take(float passed)
            {
                if (Board.Take(passed, out var sound)) heard.Add(sound.Cue);
            }
        }

        public void Dispose() => (Cues.Listener, Cues.MusicListener) = (_before, _musicBefore);
    }
}
