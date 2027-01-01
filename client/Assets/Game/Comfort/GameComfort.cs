using System.IO;
using Game.App;
using UnityEngine;

namespace Game.Comfort
{
    /// <summary>
    /// The comfort settings of this phone, for every feature: put Game.Comfort in the asmdef, then
    /// <code>
    /// if (!GameComfort.Settings.ReducedShake) Shake();
    /// GameComfort.Settings.Changed += Refresh; // and -= in OnDestroy
    /// </code>
    /// The settings are there before the first scene, and stay the same object as long as the app runs.
    /// </summary>
    public static class GameComfort
    {
        private static ComfortSettings? _settings;
        private static SoundDelay _sound = new SoundDelay();

        public static ComfortSettings Settings => _settings ??= new ComfortSettings(Path.Combine(PhoneFolder.Path, "comfort.json"), Report);

        /// <summary>For tests, before the scene is loaded: another file. Null: the real one again.</summary>
        public static void Use(ComfortSettings? settings)
        {
            if (_settings != null) _settings.Changed -= Apply;
            _settings = settings;
            Settings.Changed += Apply;
            Apply();
        }

        private static void Apply()
        {
            SetFrameRate();
            SetSoundBuffer();
        }

        /// <summary>
        /// The file of the project has the small one. To begin anew cuts off every sound and tells it in OnAudioConfigurationChanged, where SoundKeeper fills its clips again:
        /// https://docs.unity3d.com/6000.3/Documentation/ScriptReference/AudioSettings.Reset.html
        /// </summary>
        private static void SetSoundBuffer()
        {
            if (!(_sound.Wanted(Settings.LargeSoundBuffer) is { } samples)) return;
            var now = AudioSettings.GetConfiguration();
            if (now.dspBufferSize == samples) return;
            now.dspBufferSize = samples;
            if (!AudioSettings.Reset(now)) Report("the sound did not take a buffer of " + samples);
        }

        private static void AnotherDevice(bool deviceWasChanged)
        {
            if (!deviceWasChanged) return; // our own Reset
            _sound.AnotherDevice();
            SetSoundBuffer();
        }

        /// <summary>Phones obey only this one and not vSyncCount. In the editor it is the other way round, unless VSync is off.</summary>
        internal static void SetFrameRate() =>
            Application.targetFrameRate = FrameRate.For(Settings.BatterySaver, Screen.currentResolution.refreshRateRatio.value);

        private static void Report(string problem) => Debug.LogWarning("comfort: " + problem);

        /// <summary>The editor can start the game twice without loading the code anew.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => (_settings, _sound) = (null, new SoundDelay());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            AudioSettings.OnAudioConfigurationChanged -= AnotherDevice;
            AudioSettings.OnAudioConfigurationChanged += AnotherDevice;
            Use(null);
            Object.DontDestroyOnLoad(new GameObject("Comfort", typeof(ComfortKeeper)));
        }
    }
}
