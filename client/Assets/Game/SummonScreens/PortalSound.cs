using Game.Comfort;
using Game.Impact;
using UnityEngine;

namespace Game.SummonScreens
{
    /// <summary>The one sound of these pages, at the moment the portal opens. It lives as long as it is heard, and is as loud as the player has set effects.</summary>
    internal static class PortalSound
    {
        public static void Play(Sound sound, float loud)
        {
            var volume = GameComfort.Settings.EffectsVolume / (float)ComfortSettings.LoudestVolume * loud;
            if (volume <= 0) return;
            var wave = Sounds.Make(sound);
            var clip = AudioClip.Create("Portal", wave.Length, 1, Sounds.Rate, false);
            clip.SetData(wave, 0);
            var holder = new GameObject("Portal sound");
            // Unity plays nothing without one, and complains about two.
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null) holder.AddComponent<AudioListener>();
            var voice = holder.AddComponent<AudioSource>();
            (voice.clip, voice.volume, voice.spatialBlend) = (clip, volume, 0);
            voice.Play();
            UnityEngine.Object.Destroy(holder, clip.length + .2f);
            UnityEngine.Object.Destroy(clip, clip.length + .2f);
        }
    }
}
