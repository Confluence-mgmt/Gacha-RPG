using System;
using System.Linq;
using Game.App;

namespace Game.Audio
{
    /// <summary>
    /// What each cue sounds like. All of it is a stand-in (law 8), worked out by <see cref="Synth"/>: no file, nothing bought, nothing sampled. Notes are of one
    /// scale of five (D, E, F sharp, A, B), so that whatever follows whatever never clashes. To hear them: tools/sounds.
    /// </summary>
    public static class CueSounds
    {
        public const int Rate = Synth.Rate;

        private const float A3 = 220, B3 = 246.9f, D4 = 293.7f, E4 = 329.6f, Fis4 = 370, A4 = 440, B4 = 493.9f, D5 = 587.3f, E5 = 659.3f, Fis5 = 740, A5 = 880, B5 = 987.8f, D6 = 1174.7f;

        /// <summary>Slow, so beside the main thread. By the number of the cue.</summary>
        public static float[][] MakeAll() => ((Cue[])Enum.GetValues(typeof(Cue))).Select(Make).ToArray();

        public static float Loudness(float[] wave) => Synth.Loudness(wave);

        /// <summary>Mono, <see cref="Rate"/> numbers for a second.</summary>
        public static float[] Make(Cue cue)
        {
            Synth Of(float seconds) => new Synth(seconds, (uint)cue + 1);
            switch (cue)
            {
                case Cue.Count: return Of(.05f).Wood(0, A5, 1, 95, .15f).Done(-38);
                case Cue.Tap: return Of(.1f).Wood(0, B4, 1, 48).Wood(.004f, A3, .5f, 40, .1f).Done(-30);
                case Cue.Back: return Of(.16f).Wood(0, A4, .8f, 50).Wood(.055f, D4, 1, 40).Done(-29);
                case Cue.Open: return Of(.36f).Wood(0, D4, .7f, 45).Tongue(.02f, A4, .7f, 15).Tongue(.075f, D5, .8f, 13).Breath(0, .2f, .35f, 700, 2200).Room(.3f).Done(-28);
                case Cue.Page: return Of(.26f).Breath(0, .23f, 1, 450, 1900).Wood(.03f, Fis4, .5f, 42).Done(-30);
                case Cue.Refused: return Of(.24f).Wood(0, D4, 1, 30, .3f).Wood(.095f, D4 * .94f, .9f, 26, .3f).Done(-27);
                case Cue.Coin: return Of(.42f).Tongue(0, B5, .8f, 16).Tongue(.045f, D6, 1, 12).Wood(0, E5, .3f, 70).Room(.25f).Done(-27);
                case Cue.Chest: return Of(.2f).Wood(0, E4 * .75f, 1, 32, .45f).Wood(.018f, B3 * 1.5f, .35f, 55).Breath(0, .05f, .5f, 900, 300).Done(-28);
                case Cue.Claim: return Of(.85f).Tongue(0, D5, .8f, 8).Tongue(.07f, Fis5, .85f, 7.5f).Tongue(.14f, A5, 1, 6.5f).Wood(0, D4, .4f).Room(.35f).Done(-24);
                case Cue.ChestOpen:
                    return Of(1.1f).Rope(0, .13f, .3f).Wood(.13f, A3 * 1.5f, .8f, 34).Breath(.13f, .45f, .45f, 900, 4200)
                    .Tongue(.2f, A4, .6f, 7).Tongue(.26f, D5, .7f, 6.5f).Tongue(.32f, Fis5, .75f, 6).Tongue(.38f, D6, .7f, 6).Room(.4f).Done(-23);
                case Cue.Heal: return Of(.95f).Swells(0, .8f, .6f, A4, A4, .35f).Swells(.12f, .75f, .55f, E5, E5, .4f).Tongue(.16f, A5, .4f, 7).Breath(0, .6f, .12f, 1500, 3500).Room(.4f).Done(-26);
                case Cue.Strengthen:
                    return Of(.75f).Wood(0, D4, .8f, 26).Tongue(.01f, D4, .6f, 9).Wood(.09f, A4, .8f, 28).Tongue(.1f, A4, .7f, 9).Tongue(.18f, E5, .9f, 7)
                    .Swells(0, .4f, .3f, D4, A4, .7f).Room(.3f).Done(-25);
                case Cue.Grow: return Grow(Of(1.05f)).Room(.35f).Done(-26);
                case Cue.Flash: return Of(.8f).Breath(0, .5f, 1, 1900, 400).Wood(0, B3 * .75f, 1, 14, .25f).Swells(0, .6f, .3f, D5, A5, .2f).Room(.35f).Done(-23);
                case Cue.GrowWord: return Of(1.5f).Wood(0, D4, .7f, 22).Tongue(0, D4, .9f, 3.6f).Tongue(.012f, A4, .8f, 3.8f).Tongue(.024f, Fis5, .8f, 4).Tongue(.05f, E5 * 2, .35f, 5).Room(.45f).Done(-22);
                case Cue.LevelUp: return Of(.8f).Tongue(0, A4, .7f, 9).Tongue(.08f, D5, 1, 6).Tongue(.085f, A5, .45f, 7).Wood(.08f, D4, .4f, 30).Room(.35f).Done(-23);
                case Cue.Defeat: return Of(1.9f).Wood(0, A3, .7f, 16).Tongue(0, D5, .8f, 4).Tongue(.32f, B4, .8f, 3.6f).Tongue(.68f, Fis4, 1, 2.8f).Tongue(.7f, B3, .8f, 2.6f).Room(.5f).Done(-24);
                case Cue.Warning:
                    return Of(1.15f).Swells(0, .5f, 1, D4, D4 * 1.06f, .75f).Swells(0, .5f, .7f, D4 * 1.5f, D4 * 1.62f, .75f).Wood(0, B3, 1, 16, .5f)
                    .Swells(.5f, .55f, 1, D4 * 1.06f, D4 * 1.19f, .6f).Swells(.5f, .55f, .7f, D4 * 1.62f, D4 * 1.8f, .6f).Wood(.5f, B3 * 1.1f, 1, 16, .5f).Room(.25f).Done(-19);
                default: throw new ArgumentOutOfRangeException(nameof(cue));
            }
        }

        /// <summary>Lights that run together: small notes that climb and come closer and closer, over a rising breath. It ends right where the flash begins.</summary>
        private static Synth Grow(Synth of)
        {
            of.Breath(0, .95f, .4f, 500, 3000).Swells(0, .95f, .3f, D4, D5, .85f);
            var notes = new[] { D4, E4, Fis4, A4, B4, D5, E5, Fis5, A5, B5 };
            var (at, gap) = (.03f, .13f);
            foreach (var note in notes)
            {
                of.Tongue(at, note, .35f + .4f * at, 11);
                at += gap;
                gap *= .92f;
            }
            return of;
        }
    }
}
