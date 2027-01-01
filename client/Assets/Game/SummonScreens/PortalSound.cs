using Game.App;
using Game.Comfort;
using Game.Impact;
using UnityEngine;

namespace Game.SummonScreens
{
    /// <summary>The sound of these pages, at the moment the portal opens. It lives as long as it is heard, and is as loud as the player has set effects.</summary>
    internal static class PortalSound
    {
        private static readonly Versions Another = new Versions();

        public static void Play(Sound sound, float loud)
        {
            var volume = GameComfort.Settings.EffectsVolume / (float)ComfortSettings.LoudestVolume * loud;
            if (volume <= 0) return;
            var family = BlowSounds.FamilyOf(sound, default, default);
            var clip = BlowClips.Of(family, Another.Next(BlowSounds.NumberOf(family), BlowSounds.CountOf(family), Random.value));
            if (clip == null) return;
            if (BlowSounds.RoomOf(sound) is { } room) Mix.Now.Make(room);
            var holder = new GameObject("Portal sound");
            // Unity plays nothing without one, and complains about two.
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null) holder.AddComponent<AudioListener>();
            var voice = holder.AddComponent<AudioSource>();
            (voice.clip, voice.volume, voice.spatialBlend, voice.priority) = (clip, volume, 0, 32);
            voice.Play();
            UnityEngine.Object.Destroy(holder, clip.length + .2f);
        }
    }
}
