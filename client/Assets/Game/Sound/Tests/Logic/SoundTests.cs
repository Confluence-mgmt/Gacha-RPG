using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Comfort;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.Audio.Tests
{
    /// <summary>What can be measured about the sounds. Whether they are beautiful only an ear says: tools/sounds.</summary>
    public sealed class SoundTests
    {
        private static readonly Cue[] All = (Cue[])Enum.GetValues(typeof(Cue));
        private static readonly Lazy<float[][]> Waves = new Lazy<float[][]>(CueSounds.MakeAll);

        private static float[] Of(Cue cue) => Waves.Value[(int)cue];
        private static float Peak(IEnumerable<float> wave) => wave.Max(Math.Abs);
        private static float Seconds(Cue cue) => Of(cue).Length / (float)CueSounds.Rate;

        [Test]
        public void EveryMomentHasOne()
        {
            Assert.AreEqual(All.Length, Waves.Value.Length);
            foreach (var cue in All)
            {
                var wave = Of(cue);
                Assert.IsTrue(wave.All(v => !float.IsNaN(v) && !float.IsInfinity(v)), cue + " is broken");
                Assert.Greater(Peak(wave), .01f, cue + " is silent");
                Assert.Less(Peak(wave), .7f, cue + " leaves no room for a second one");
                Assert.Less(Math.Abs(wave.Average()), .002f, cue + " pushes the speaker to one side");
                Assert.AreEqual(wave, CueSounds.Make(cue), cue + " is another one each time");
            }
        }

        /// <summary>Ruling R112: the person does not want them in the game. A sound designer makes the real ones.</summary>
        [Test]
        public void TheStandInsAreOff()
        {
            Assert.IsFalse(CueFiles.StandInsAreOn);
            Assert.IsTrue(CueFiles.StandIns(new bool[All.Length], CueFiles.StandInsAreOn).All(w => w == null));
        }

        [Test]
        public void ARealFileTakesThePlace()
        {
            var files = All.Select(CueFiles.Of).ToArray();
            CollectionAssert.AllItemsAreUnique(files);
            CollectionAssert.IsSubsetOf(new[] { "Cues/tap", "Cues/chest_open", "Cues/level_up" }, files);
            var hasFile = All.Select(c => c == Cue.Tap).ToArray();
            var made = CueFiles.StandIns(hasFile, true);
            Assert.IsNull(made[(int)Cue.Tap], "the file is heard and not the stand-in");
            Assert.AreEqual(Of(Cue.Page), made[(int)Cue.Page]);

            // A file with another name would never be heard, and nobody would know.
            var folder = Path.Combine(PaperMenu.Repo, "client", "Assets", "Game", "Sound", "Resources", "Cues");
            if (Directory.Exists(folder))
                CollectionAssert.IsSubsetOf(Directory.GetFiles(folder).Where(f => !f.EndsWith(".meta", StringComparison.Ordinal)).Select(f => "Cues/" + Path.GetFileNameWithoutExtension(f)), files);

            // Only the tap is delivered yet: what is silent does not swallow it.
            var board = new SoundBoard(() => 1, cue => hasFile[(int)cue]);
            board.Say(Cue.Tap);
            board.Say(Cue.Page);
            Assert.IsTrue(board.Take(16, out var sound));
            Assert.AreEqual(Cue.Tap, sound.Cue);
            board.Say(Cue.Page);
            Assert.IsFalse(board.Take(16, out _));
        }

        /// <summary>A click is a jump. It begins and ends in silence, and the wave never leaps.</summary>
        [Test]
        public void NothingClicks()
        {
            foreach (var cue in All)
            {
                var wave = Of(cue);
                var peak = Peak(wave);
                Assert.Less(Math.Abs(wave[0]), .01f * peak, cue + " begins with a jump");
                Assert.Less(Peak(wave.Take(6)), .2f * peak, cue + " is there at once");
                Assert.Less(Peak(wave.Skip(wave.Length - 48)), .02f * peak, cue + " is cut off");
                Assert.Less(wave.Zip(wave.Skip(1), (a, b) => Math.Abs(b - a)).Max(), .75f * peak, cue + " leaps");
            }
        }

        /// <summary>What comes often is short and soft, the great moments are the loud ones, and none jumps out of the row.</summary>
        [Test]
        public void OneQuietRow()
        {
            float Loud(Cue cue) => CueSounds.Loudness(Of(cue));
            foreach (var cue in new[] { Cue.Count, Cue.Tap }) Assert.LessOrEqual(Seconds(cue), .1f, cue.ToString());
            foreach (var cue in All.Where(c => c <= Cue.Refused)) Assert.LessOrEqual(Seconds(cue), .4f, cue.ToString());
            foreach (var cue in All) Assert.LessOrEqual(Seconds(cue), 2, cue.ToString());
            Assert.Less(Loud(Cue.Count), Loud(Cue.Tap) - 5, "a number that runs makes sixteen in a second");
            var often = All.Where(c => c > Cue.Count && c <= Cue.Refused).Select(Loud).ToArray();
            Assert.Less(often.Max() - often.Min(), 4);
            foreach (var cue in All.Where(c => c >= Cue.Claim)) Assert.Greater(Loud(cue), often.Max(), cue.ToString());
            foreach (var cue in All.Where(c => c != Cue.Warning)) Assert.Less(Loud(cue), Loud(Cue.Warning) - 2, "a warning is always heard, also beside " + cue);
        }

        /// <summary>By what a small speaker plays of them: how loud eight heights are, in eight steps of time.</summary>
        [Test]
        public void NoTwoAreTheSame()
        {
            var prints = All.Select(c => Print(Of(c))).ToArray();
            for (var a = 0; a < All.Length; a++)
                for (var b = a + 1; b < All.Length; b++)
                    Assert.Less(prints[a].Zip(prints[b], (x, y) => x * y).Sum(), .93, All[a] + " and " + All[b]);
        }

        [Test]
        public void Sliders()
        {
            var settings = new ComfortSettings(Path.Combine(Path.GetTempPath(), "sound-" + Guid.NewGuid().ToString("N"), "comfort.json"), _ => { });
            var board = new SoundBoard(() => Levels.Effects(settings));
            var music = new MusicMix(() => Levels.Music(settings));
            music.Want(Track.Home);
            music.Tick(10_000);
            float Loud()
            {
                board.Say(Cue.Claim);
                return board.Take(1000, out var sound) ? sound.Loud : 0;
            }

            Assert.AreEqual(1, Loud());
            Assert.AreEqual(MusicMix.Under, music.Loud(0), .001f);
            settings.EffectsVolume = 40;
            Assert.AreEqual(.4f, Loud(), .001f);
            Assert.AreEqual(MusicMix.Under, music.Loud(0), .001f, "each slider moves its own");
            settings.EffectsVolume = 0;
            Assert.AreEqual(0, Loud(), "zero is silent");
            settings.MusicVolume = 50;
            Assert.AreEqual(MusicMix.Under / 2, music.Loud(0), .001f, "while it plays");
            settings.MusicVolume = 0;
            Assert.AreEqual(0, music.Loud(0));
            Assert.AreEqual(0, music.UpperLoud(0));
            Assert.AreEqual(1, Levels.Voice(settings));
            settings.VoiceVolume = 25;
            Assert.AreEqual(.25f, Levels.Voice(settings));
        }

        /// <summary>Whoever plays something in Unity asks a slider: a new one that forgets it is red here.</summary>
        [Test]
        public void EverySpeakerAsksASlider()
        {
            var game = Path.Combine(PaperMenu.Repo, "client", "Assets", "Game");
            var speakers = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Tests/") && File.ReadAllText(f).Contains("AddComponent<AudioSource>"))
                .Select(f => Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(new[] { "PortalSound.cs", "RobotRunner.cs", "SoundKeeper.cs", "Speaker.cs" }, speakers, "a new one: use Cues, or let it ask Levels and write it here");
            // Not for players: the beep that proves the films of tools/robot, which has to sound when the game is mute. No phone holds any of that file.
            var robot = File.ReadAllText(Path.Combine(game, "Robot", "RobotRunner.cs")).Replace("\r", "");
            Assert.IsTrue(robot.StartsWith("#if GAME_ROBOT\n", StringComparison.Ordinal) && robot.EndsWith("\n#endif\n", StringComparison.Ordinal) && robot.Split(new[] { "#if", "#el", "#endif" }, StringSplitOptions.None).Length == 3);
            StringAssert.Contains("Settings.EffectsVolume", File.ReadAllText(Path.Combine(game, "SummonScreens", "PortalSound.cs")));
            StringAssert.Contains("_speaker!.Play(show, GameComfort.Settings.EffectsVolume", File.ReadAllText(Path.Combine(game, "Impact", "ImpactScreen.cs")));
            var keeper = File.ReadAllText(Path.Combine(game, "Sound", "SoundKeeper.cs"));
            StringAssert.Contains("Levels.Effects(GameComfort.Settings)", keeper);
            StringAssert.Contains("Levels.Music(GameComfort.Settings)", keeper);
            StringAssert.Contains("CueFiles.StandInsAreOn);\n                if (areOn) _making = Task.Run(() => CueFiles.StandIns(hasFile, areOn));", keeper.Replace("\r", ""), "the one switch");
            // SoundInUnityTests hears the same in Unity.
            StringAssert.Contains("_board.IsMute = _isAway || Phone.Hushes;", keeper);
            StringAssert.Contains("AudioListener.volume = _board.IsMute ? 0 : 1;", keeper);
        }

        [Test]
        public void AMutedPhoneStaysMute()
        {
            const int silent = 0, vibrate = 1, normal = 2, call = 2, internetCall = 3;
            Assert.IsTrue(PhoneSays.Hush(silent, 0));
            Assert.IsFalse(PhoneSays.Hush(vibrate, 0));
            Assert.IsFalse(PhoneSays.Hush(normal, 0));
            Assert.IsTrue(PhoneSays.Hush(normal, 1), "it rings");
            Assert.IsTrue(PhoneSays.Hush(normal, call));
            Assert.IsFalse(PhoneSays.Hush(normal, internetCall), "friends talk while they play");
            // The switch of an iPhone counts only without these two, and the background is silent without the third.
            var project = File.ReadAllText(Path.Combine(PaperMenu.Repo, "client", "ProjectSettings", "ProjectSettings.asset"));
            foreach (var line in new[] { "muteOtherAudioSources: 0", "Prepare IOS For Recording: 0", "runInBackground: 0" }) StringAssert.Contains(line, project);

            var board = new SoundBoard(() => 1) { IsMute = true };
            board.Say(Cue.Claim);
            Assert.IsFalse(board.Take(16, out _));
            board.IsMute = false;
            Assert.IsFalse(board.Take(16, out _), "nothing is heard later");
        }

        [Test]
        public void OnePictureOneSound()
        {
            var board = new SoundBoard(() => 1);
            foreach (var cue in new[] { Cue.Tap, Cue.Page, Cue.Back }) board.Say(cue);
            Assert.IsTrue(board.Take(16, out var sound));
            Assert.AreEqual(Cue.Page, sound.Cue);
            Assert.IsFalse(board.Take(16, out _));

            // With every picture a step: not more than sixteen in a second, and each a little higher.
            var pitches = new List<float>();
            for (var i = 0; i < 60; i++)
            {
                board.Say(Cue.Count);
                if (board.Take(1000f / 60, out sound)) pitches.Add(sound.Pitch);
            }
            Assert.That(pitches.Count, Is.InRange(12, 17));
            Assert.AreEqual(1, pitches[0]);
            Assert.That(pitches, Is.Ordered);
            board.Take(1000, out _);
            board.Say(Cue.Count);
            board.Take(16, out sound);
            Assert.AreEqual(1, sound.Pitch, "a new number begins below");
            for (var i = 0; i < 9; i++)
            {
                board.Say(Cue.LevelUp);
                Assert.IsTrue(board.Take(900, out sound));
                Assert.LessOrEqual(sound.Pitch, 5 / 3f);
            }
        }

        /// <summary>No machine gun: two in a row differ, and all stay close to how it was made.</summary>
        [Test]
        public void ATapFiveHundredTimes()
        {
            var board = new SoundBoard(() => 1);
            float before = 0;
            for (var i = 0; i < 500; i++)
            {
                board.Say(Cue.Tap);
                Assert.IsTrue(board.Take(150, out var tap));
                Assert.That(tap.Pitch, Is.InRange(.97f, 1.03f));
                Assert.That(tap.Loud, Is.InRange(.85f, 1f));
                Assert.Greater(Math.Abs(tap.Pitch - before), .01f);
                before = tap.Pitch;
            }
        }

        /// <summary>Of the 900 MB of a fight: less than one and a half, as four bytes for each number.</summary>
        [Test]
        public void TheyAreSmall() => Assert.Less(Waves.Value.Sum(w => w.Length) * 4L, 1_500_000);

        private static double[] Print(float[] wave)
        {
            const int heights = 8, steps = 8;
            // The first 600 ms, where the ear decides.
            var part = (int)(.6 * CueSounds.Rate / steps);
            var print = new double[heights * steps];
            for (var s = 0; s < steps; s++)
                for (var h = 0; h < heights; h++)
                    for (var third = 0; third < 5; third++)
                    {
                        var note = 220 * Math.Pow(2, (h * 5 + third) / 9.0);
                        double sin = 0, cos = 0;
                        for (var i = s * part; i < Math.Min(wave.Length, (s + 1) * part); i++)
                        {
                            sin += wave[i] * Math.Sin(2 * Math.PI * note * i / CueSounds.Rate);
                            cos += wave[i] * Math.Cos(2 * Math.PI * note * i / CueSounds.Rate);
                        }
                        print[s * heights + h] += Math.Sqrt(sin * sin + cos * cos);
                    }
            var all = Math.Sqrt(print.Sum(p => p * p));
            return print.Select(p => p / all).ToArray();
        }
    }
}
