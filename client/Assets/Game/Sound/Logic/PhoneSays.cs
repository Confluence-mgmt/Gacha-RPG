namespace Game.Audio
{
    /// <summary>
    /// When an Android phone wants no sound. An iPhone does this by itself: Unity plays in the kind of session that the switch at the side and a call silence, as long as
    /// "Prepare iOS for Recording" and "Mute Other Audio Sources" are off (SoundTests.AMutedPhoneStaysMute). Only a real iPhone proves it.
    /// </summary>
    public static class PhoneSays
    {
        // https://developer.android.com/reference/android/media/AudioManager
        private const int RingerSilent = 0, Ringing = 1, InCall = 2, Screening = 4;

        /// <param name="ringer">AudioManager.getRingerMode. On vibrate the game is still heard: many keep their phone like that for ever, and the volume keys are theirs.</param>
        /// <param name="mode">AudioManager.getMode. Talking over the internet (3) is no reason: friends do that in a raid.</param>
        public static bool Hush(int ringer, int mode) => ringer == RingerSilent || mode == Ringing || mode == InCall || mode == Screening;
    }
}
