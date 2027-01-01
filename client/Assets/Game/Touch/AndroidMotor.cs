#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using Game.Comfort;
using UnityEngine;

namespace Game.Haptics
{
    /// <summary>
    /// Android's own interface: https://developer.android.com/reference/android/os/Vibrator. What the player set in his phone counts too: each shake says that it belongs to a
    /// game, and Android keeps it back when such ones are off there. Plugins/Touch.androidlib asks for the permission, of which no player is asked.
    /// </summary>
    internal sealed class AndroidMotor : IMotor
    {
        private const int Android11 = 30, Android13 = 33;
        private const int UsageMedia = 19; // VibrationAttributes: "games, or any interactive media that isn't for touch feedback specifically"
        private const int UsageGame = 14; // AudioAttributes, before Android 13

        private readonly AndroidJavaObject _vibrator, _usage;
        private readonly AndroidJavaObject[] _effects;
        private bool _isBroken;

        private AndroidMotor(AndroidJavaObject vibrator, AndroidJavaObject usage, AndroidJavaObject[] effects) => (_vibrator, _usage, _effects) = (vibrator, usage, effects);

        /// <summary>Null: this phone has no motor, or one that can only buzz.</summary>
        public static AndroidMotor? Find()
        {
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                var android = version.GetStatic<int>("SDK_INT");
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null) return null;
                var feels = (Feel[])Enum.GetValues(typeof(Feel));
                var ids = Array.ConvertAll(feels, PhoneMotor.EffectOf);
                // As one object: else C# takes Call<T>(string, T[]), which answers nothing.
                var support = android >= Android11 ? vibrator.Call<int>("areAllEffectsSupported", (object)ids) : PhoneMotor.Unknown;
                if (!PhoneMotor.CanFeel(vibrator.Call<bool>("hasVibrator"), vibrator.Call<bool>("hasAmplitudeControl"), support))
                {
                    vibrator.Dispose();
                    return null;
                }
                using var effect = new AndroidJavaClass("android.os.VibrationEffect");
                return new AndroidMotor(vibrator, UsageOf(android), Array.ConvertAll(ids, id => effect.CallStatic<AndroidJavaObject>("createPredefined", id)));
            }
            catch (AndroidJavaException e)
            {
                Debug.LogWarning("touch: this phone stays still: " + e.Message);
                return null;
            }
        }

        public void Shake(Feel feel)
        {
            if (_isBroken) return;
            try { _vibrator.Call("vibrate", _effects[(int)feel], _usage); }
            catch (AndroidJavaException e)
            {
                _isBroken = true; // it would not go the next time either
                Debug.LogWarning("touch: this phone stays still from now on: " + e.Message);
            }
        }

        private static AndroidJavaObject UsageOf(int android)
        {
            if (android >= Android13)
            {
                using var attributes = new AndroidJavaClass("android.os.VibrationAttributes");
                return attributes.CallStatic<AndroidJavaObject>("createForUsage", UsageMedia);
            }
            using var builder = new AndroidJavaObject("android.media.AudioAttributes$Builder");
            using var same = builder.Call<AndroidJavaObject>("setUsage", UsageGame);
            return same.Call<AndroidJavaObject>("build");
        }
    }
}
#endif
