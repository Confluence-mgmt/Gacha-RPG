using System;
using System.Collections.Generic;
using Game.App;
using UnityEngine;

namespace Game.Impact
{
    /// <summary>Plays the sounds of a fight. What is heard, how loud and by which voice says <see cref="BlowDesk"/>; here are only the voices.</summary>
    internal sealed class Speaker : IDisposable
    {
        private readonly AudioSource[] _voices = new AudioSource[BlowDesk.Voices];
        private readonly AudioSource _rise;
        private readonly GameObject _holder;
        private readonly BlowDesk _desk = new BlowDesk(Mix.Now, BlowClips.Lasts);

        public Speaker(SceneFrame frame)
        {
            _holder = new GameObject("Impact sounds");
            _holder.transform.SetParent(frame.transform, false);
            // Unity plays nothing without one, and complains about two.
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null) _holder.AddComponent<AudioListener>();
            BlowClips.Load();
            // Unity has 32 voices for everything. When they run out, those with the smallest number stay.
            for (var i = 0; i < _voices.Length; i++) _voices[i] = NewVoice(64);
            _rise = NewVoice(48);
            _rise.loop = true;
        }

        /// <param name="volume">What the player has set, 0 to 1.</param>
        public void Play(ImpactShow show, float volume)
        {
            _desk.Begin(show, Time.unscaledDeltaTime, volume);
            for (var i = 0; i < _voices.Length && _desk.StopsAll; i++) _voices[i].Stop();
            while (_desk.Take(show, out var ask, out var at))
            {
                var voice = _voices[at];
                voice.clip = BlowClips.Of(ask.Family, ask.Version);
                (voice.pitch, voice.panStereo, voice.volume) = (ask.Pitch, ask.Side, _desk.Loud(at));
                voice.Play();
            }
            for (var i = 0; i < _voices.Length; i++) _voices[i].volume = _desk.Loud(i);
            Swell(show.Rise, _desk.LoudOfTheRise(show));
        }

        private void Swell(Rise rise, float loud)
        {
            _rise.volume = loud;
            if (rise.Family == null || loud <= 0)
            {
                if (_rise.isPlaying) _rise.Pause();
                return;
            }
            _rise.pitch = rise.Pitch;
            var clip = BlowClips.Of(rise.Family, 0);
            if (_rise.clip != clip) _rise.clip = clip;
            if (!_rise.isPlaying && clip != null) _rise.Play();
        }

        private AudioSource NewVoice(int priority)
        {
            var voice = _holder.AddComponent<AudioSource>();
            (voice.playOnAwake, voice.spatialBlend, voice.priority) = (false, 0, priority);
            return voice;
        }

        public void Dispose()
        {
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
        }
    }

    /// <summary>The files of all blows and of the portal, read once beside the game and kept unpacked, so that none of them begins late: eleven MB. What is not there yet is silent.</summary>
    public static class BlowClips
    {
        private static readonly Dictionary<string, ResourceRequest[]> Files = new Dictionary<string, ResourceRequest[]>();

        /// <summary>At the start of the app, so that the first blow has its sound.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Load()
        {
            foreach (var family in BlowSounds.Families)
            {
                if (Files.ContainsKey(family)) continue;
                var files = new ResourceRequest[BlowSounds.CountOf(family)];
                for (var i = 0; i < files.Length; i++) files[i] = Resources.LoadAsync<AudioClip>(BlowSounds.FileOf(family, i));
                Files[family] = files;
            }
        }

        public static AudioClip? Of(string family, int version) =>
            Files.TryGetValue(family, out var files) && files[version].isDone ? files[version].asset as AudioClip : null;

        internal static float Lasts(string family, int version) => Of(family, version) is { } clip && clip != null ? clip.length : 0;
    }
}
