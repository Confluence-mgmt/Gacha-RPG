namespace Game.Comfort
{
    /// <summary>
    /// How many samples Unity mixes at once. Each such piece has to be full before it is heard, so a smaller one comes sooner: 512 are 10.7 ms at 48,000 a second, 1,024 are 21.3.
    /// Too small for a slow phone, and it crackles. ProjectSettings/AudioManager.asset has the small one; ComfortSettings.LargeSoundBuffer is the way back.
    /// The phone may take another size than we ask for, so what it says is never asked again and again.
    /// </summary>
    public sealed class SoundDelay
    {
        public const int Small = 512;
        public const int Large = 1024;

        private int _asked = Small;

        /// <summary>What to ask the phone for now. Null: nothing, it was asked for that already.</summary>
        public int? Wanted(bool isLarge)
        {
            var wanted = isLarge ? Large : Small;
            if (wanted == _asked) return null;
            _asked = wanted;
            return wanted;
        }

        /// <summary>Headphones came or went, and Unity began anew with what the project says.</summary>
        public void AnotherDevice() => _asked = Small;
    }
}
