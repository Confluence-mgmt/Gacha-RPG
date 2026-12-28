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

        public static ComfortSettings Settings => _settings ??= new ComfortSettings(Path.Combine(PhoneFolder.Path, "comfort.json"), Report);

        /// <summary>For tests, before the scene is loaded: another file. Null: the real one again.</summary>
        public static void Use(ComfortSettings? settings)
        {
            if (_settings != null) _settings.Changed -= SetFrameRate;
            _settings = settings;
            Settings.Changed += SetFrameRate;
            SetFrameRate();
        }

        /// <summary>Phones obey only this one and not vSyncCount. In the editor it is the other way round, unless VSync is off.</summary>
        internal static void SetFrameRate() =>
            Application.targetFrameRate = FrameRate.For(Settings.BatterySaver, Screen.currentResolution.refreshRateRatio.value);

        private static void Report(string problem) => Debug.LogWarning("comfort: " + problem);

        /// <summary>The editor can start the game twice without loading the code anew.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => _settings = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            Use(null);
            Object.DontDestroyOnLoad(new GameObject("Comfort", typeof(ComfortKeeper)));
        }
    }
}
