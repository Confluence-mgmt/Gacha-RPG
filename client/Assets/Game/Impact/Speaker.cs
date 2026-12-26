using System;
using System.Linq;
using Game.App;
using UnityEngine;

namespace Game.Impact
{
    /// <summary>Plays the sounds. A few voices, made once: when all are busy the oldest one stops.</summary>
    internal sealed class Speaker : IDisposable
    {
        private const int Voices = 10;

        private readonly AudioClip?[] _clips;
        private readonly AudioSource[] _voices = new AudioSource[Voices];
        private readonly GameObject _holder;
        private int _next;
        private bool _isQuiet;

        public Speaker(SceneFrame frame, float[][] waves)
        {
            _holder = new GameObject("Impact sounds");
            _holder.transform.SetParent(frame.transform, false);
            // Unity plays nothing without one, and complains about two.
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null) _holder.AddComponent<AudioListener>();
            _clips = new AudioClip?[waves.Length];
            for (var i = 0; i < waves.Length; i++)
            {
                if (waves[i].Length == 0) continue; // None
                var clip = AudioClip.Create("Impact " + (Sound)i, waves[i].Length, 1, Sounds.Rate, false);
                clip.SetData(waves[i], 0);
                _clips[i] = clip;
            }
            for (var i = 0; i < Voices; i++)
            {
                _voices[i] = _holder.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
                _voices[i].spatialBlend = 0;
            }
        }

        /// <summary>Beside the main thread.</summary>
        public static float[][] MakeAll() => ((Sound[])Enum.GetValues(typeof(Sound))).Select(Sounds.Make).ToArray();

        /// <param name="volume">What the player has set, 0 to 1.</param>
        public void Play(ImpactShow show, float volume)
        {
            if (_isQuiet != show.IsQuiet)
            {
                _isQuiet = show.IsQuiet;
                // Whatever still rings drops out for good, so that the deep bell comes out of silence.
                for (var i = 0; i < Voices && _isQuiet; i++) _voices[i].Stop();
            }
            while (show.TakeSound(out var ask))
            {
                if (volume <= 0 || _clips[(int)ask.Sound] is not { } clip) continue;
                var voice = _voices[_next];
                _next = (_next + 1) % Voices;
                voice.clip = clip;
                voice.pitch = ask.Pitch;
                voice.volume = ask.Loud * volume;
                voice.Play();
            }
        }

        public void Dispose()
        {
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            foreach (var clip in _clips)
                if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}
