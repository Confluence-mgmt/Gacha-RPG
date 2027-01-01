using System;
using Game.Comfort;

namespace Game.Haptics
{
    /// <summary>What shakes this phone. One for Android is there; one for the iPhone (UIImpactFeedbackGenerator, in a .mm beside it) needs only its own class and its line in TouchKeeper.</summary>
    public interface IMotor
    {
        void Shake(Feel feel);
    }

    /// <summary>
    /// The choices for Android, without Android. Only the effects that come with the phone, which its maker has tuned, and never a plain buzz of so many milliseconds:
    /// https://developer.android.com/reference/android/os/VibrationEffect#createPredefined(int), on every phone that we support.
    /// </summary>
    public static class PhoneMotor
    {
        /// <summary>Vibrator.areAllEffectsSupported, from Android 11 on.</summary>
        public const int Unknown = 0, Yes = 1, No = 2;

        private const int Click = 0, DoubleClick = 1, HeavyClick = 5;

        /// <summary>A phone without these effects plays something coarse instead. So it must have them, or if it does not say, at least a motor with more than on and off.</summary>
        public static bool CanFeel(bool hasMotor, bool hasStrengths, int support) => hasMotor && (support == Yes || (support == Unknown && hasStrengths));

        public static int EffectOf(Feel feel) => feel switch
        {
            Feel.ArtsReady => Click,
            Feel.HeavyHit => HeavyClick,
            Feel.RareReward => DoubleClick,
            _ => throw new ArgumentOutOfRangeException(nameof(feel)),
        };
    }
}
