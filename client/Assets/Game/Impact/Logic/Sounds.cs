using System;

namespace Game.Impact
{
    /// <summary>Stand-ins (law 8): struck metal, wood and rope, made by the code below and by nothing else.</summary>
    public enum Sound
    {
        None, Basic, Skill, Critical, Arts, Break, Victory,
        /// <summary>The one note that begins a cut-in.</summary>
        Bell,
        Rush, Tear,
        /// <summary>The portal of the summon opens. No bell in it: a deep rush, then a clear high note.</summary>
        Portal,
        /// <summary>The same in short, for a portal that opens after another one or is skipped to.</summary>
        PortalShort,
    }

    /// <summary>One sound to be played now.</summary>
    public readonly struct SoundAsk
    {
        public SoundAsk(Sound sound, float pitch, float loud)
        {
            Sound = sound;
            Pitch = pitch;
            Loud = loud;
        }

        public Sound Sound { get; }

        /// <summary>1: as it was made.</summary>
        public float Pitch { get; }

        /// <summary>0 to 1.</summary>
        public float Loud { get; }
    }

    /// <summary>Works a sound out, number by number. Slow, so beside the main thread.</summary>
    public static class Sounds
    {
        public const int Rate = 24_000;

        private const float Peak = 0.5f, Fade = 0.012f, Swell = 0.0015f, HighNote = .42f;

        /// <summary>It swells for long, so with the same peak it would be louder than a Break.</summary>
        private const float PortalPeak = .38f;

        public static float[] Make(Sound sound)
        {
            var wave = new float[(int)(Seconds(sound) * Rate)];
            var dice = new Dice(0x9E3779B9u + (uint)sound);
            switch (sound)
            {
                case Sound.Basic:
                    Wood(wave, 0, 310, 1);
                    Noise(wave, 0, .02f, .3f, .6f, ref dice);
                    break;
                case Sound.Skill:
                    Wood(wave, 0, 240, .8f);
                    Bell(wave, 0, 740, .5f, 6);
                    break;
                case Sound.Critical:
                    Wood(wave, 0, 190, .7f);
                    Bell(wave, 0, 560, .9f, 5);
                    Bell(wave, 0, 847, .3f, 7);
                    break;
                case Sound.Arts:
                    Wood(wave, 0, 120, 1);
                    Bell(wave, 0, 262, 1, 3);
                    Noise(wave, 0, .25f, .35f, .25f, ref dice);
                    break;
                case Sound.Break:
                    // Its partials carry it: a phone cannot play the lowest ones.
                    Bell(wave, 0, 131, 1, 1.6f);
                    Bell(wave, .004f, 132.2f, .6f, 1.4f);
                    Noise(wave, 0, .05f, .4f, .5f, ref dice);
                    break;
                case Sound.Victory:
                    Bell(wave, 0, 392, .8f, 3);
                    Bell(wave, .16f, 523, .8f, 3);
                    Bell(wave, .34f, 784, 1, 2);
                    break;
                case Sound.Bell:
                    Bell(wave, 0, 523, 1, 4);
                    break;
                case Sound.Rush:
                    Rope(wave, .05f, ref dice);
                    Noise(wave, 0, .22f, 1, .3f, ref dice);
                    break;
                case Sound.Tear:
                    Rope(wave, .02f, ref dice);
                    Noise(wave, 0, .14f, .8f, .7f, ref dice);
                    break;
                case Sound.Portal:
                    Noise(wave, 0, .5f, 1.8f, .02f, ref dice);
                    Rise(wave, 90, 300, .5f, .6f);
                    Rise(wave, 60, 200, .5f, .5f);
                    // Whole multiples, so it is glass or air and not metal. It begins with the rings of light.
                    Partial(wave, HighNote, 1320, .5f, 3.2f);
                    Partial(wave, HighNote, 2640, .16f, 4.5f);
                    Partial(wave, HighNote, 3960, .05f, 7);
                    break;
                case Sound.PortalShort:
                    Rise(wave, 90, 260, .22f, .6f);
                    Partial(wave, .12f, 1320, .5f, 7);
                    Partial(wave, .12f, 2640, .16f, 9);
                    break;
            }
            return Quiet(wave, sound == Sound.Portal ? PortalPeak : Peak);
        }

        private static float Seconds(Sound sound) => sound switch
        {
            Sound.Basic => .14f,
            Sound.Skill => .4f,
            Sound.Critical => .6f,
            Sound.Arts => 1.1f,
            Sound.Break => 2.2f,
            Sound.Victory => 2,
            Sound.Bell => .8f,
            Sound.Rush => .28f,
            Sound.Tear => .2f,
            Sound.Portal => 1.8f,
            Sound.PortalShort => .6f,
            _ => 0,
        };

        /// <summary>
        /// The partials that give a bell of the west its sound: hum, prime, minor third, fifth and nominal, at 0.5, 1, 1.2, 1.5 and 2 of the
        /// strike note, and two above them. The high ones die first. Source: README.md, "Sounds".
        /// </summary>
        private static void Bell(float[] wave, float at, float note, float loud, float dying)
        {
            Partial(wave, at, note * .5f, loud * .25f, dying * .5f);
            Partial(wave, at, note, loud * .5f, dying * .9f);
            Partial(wave, at, note * 1.2f, loud * .4f, dying);
            Partial(wave, at, note * 1.5f, loud * .15f, dying * 1.4f);
            Partial(wave, at, note * 2, loud * .5f, dying * 1.7f);
            Partial(wave, at, note * 3, loud * .2f, dying * 3);
            Partial(wave, at, note * 4.2f, loud * .12f, dying * 5);
        }

        /// <summary>A block: its partials are no harmony, and all are gone at once.</summary>
        private static void Wood(float[] wave, float at, float note, float loud)
        {
            Partial(wave, at, note, loud, 38);
            Partial(wave, at, note * 2.76f, loud * .5f, 60); // a free bar: 1, 2.76, 5.40
            Partial(wave, at, note * 5.4f, loud * .25f, 95);
        }

        private static void Partial(float[] wave, float at, float note, float loud, float dying)
        {
            if (note * 2.2f > Rate) return;
            var step = 2 * Math.PI * note / Rate;
            var first = (int)(at * Rate);
            for (var i = first; i < wave.Length; i++)
            {
                var t = (i - first) / (float)Rate;
                wave[i] += loud * Math.Min(1, t / Swell) * (float)(Math.Sin(step * (i - first)) * Math.Exp(-dying * t));
            }
        }

        /// <param name="bright">0 to 1: how much of the high tones stays.</param>
        private static void Noise(float[] wave, float at, float seconds, float loud, float bright, ref Dice dice)
        {
            float low = 0;
            var first = (int)(at * Rate);
            var count = (int)(seconds * Rate);
            for (var i = 0; i < count && first + i < wave.Length; i++)
            {
                low += bright * (dice.Between(-1, 1) - low);
                var swell = (float)Math.Sin(Math.PI * Math.Sqrt(i / (float)count));
                wave[first + i] += loud * low * swell;
            }
        }

        /// <summary>One tone that climbs and swells, and is gone at the end.</summary>
        private static void Rise(float[] wave, float from, float to, float seconds, float loud)
        {
            var count = (int)(seconds * Rate);
            double turn = 0;
            for (var i = 0; i < count && i < wave.Length; i++)
            {
                var share = i / (float)count;
                turn += 2 * Math.PI * (from + (to - from) * share * share) / Rate;
                wave[i] += loud * (float)(Math.Sin(turn) * Math.Sin(Math.PI * share));
            }
        }

        /// <summary>It creaks: many small jerks, closer and closer.</summary>
        private static void Rope(float[] wave, float at, ref Dice dice)
        {
            var gap = .024f;
            for (var t = at; t < wave.Length / (float)Rate; t += gap, gap *= .86f)
            {
                if (gap < .003f) gap = .003f;
                Partial(wave, t, dice.Between(420, 900), .22f, 160);
            }
        }

        private static float[] Quiet(float[] wave, float peak)
        {
            float most = 1e-6f;
            foreach (var value in wave) most = Math.Max(most, Math.Abs(value));
            var fade = (int)(Fade * Rate);
            for (var i = 0; i < wave.Length; i++) wave[i] *= peak / most * Math.Min(1, (wave.Length - 1 - i) / (float)fade);
            return wave;
        }
    }
}
