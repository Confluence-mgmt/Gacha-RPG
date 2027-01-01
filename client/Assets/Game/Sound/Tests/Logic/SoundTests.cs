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

        /// <summary>The first version of it, as most tests look at it.</summary>
        private static float[] Of(Cue cue) => Meter.Of(cue)[0].Left;
        private static float Peak(IEnumerable<float> wave) => wave.Max(Math.Abs);

        [Test]
        public void EveryMomentHasOne()
        {
            foreach (var cue in All)
            {
                Assert.IsNotEmpty(Meter.Of(cue), cue + " is silent");
                foreach (var wave in Meter.Of(cue).Select(w => w.Left))
                {
                    Assert.Greater(Peak(wave), .01f, cue + " is silent");
                    Assert.Less(Peak(wave), .7f, cue + " leaves no room for a second one");
                    Assert.Less(Math.Abs(wave.Average()), .002f, cue + " pushes the speaker to one side");
                }
            }
        }

        /// <summary>Rulings R74 and R112: what our own code made, with its bells, is not in the game any more, and no switch brings it back. Every sound is a file with its maker in docs/BORROWED.md.</summary>
        [Test]
        public void NoSoundIsMadeByCode()
        {
            var game = Path.Combine(PaperMenu.Repo, "client", "Assets", "Game");
            var makes = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/Tests/") && File.ReadAllText(f).Contains("AudioClip.Create")).Select(Path.GetFileName);
            CollectionAssert.AreEqual(new[] { "RobotRunner.cs" }, makes); // the robot's own beep, which is in no phone (T-254)
        }

        /// <summary>Ruling R74: no bells and no chimes, in no version of any cue. What was in the game at first rang, and a file that rings would be red here whoever puts it there.</summary>
        [Test]
        public void NothingRings()
        {
            const double most = .22; // a beast's voice has .2, the softest bell of the test below .25
            foreach (var cue in All)
                for (var i = 0; i < Meter.Of(cue).Length; i++)
                    Assert.Less(Meter.Rings(Meter.Of(cue)[i].Left), most, $"{cue} {i + 1} rings like a bell");

            // That it would be found: bells with the heights of a real one, and a chime, high and low, short and long.
            foreach (var note in new[] { 660, 880, 1320, 2640 })
                foreach (var seconds in new[] { .6, 1, 2 })
                    foreach (var parts in new[] { new[] { (1, 1), (2.01, .6), (2.4, .5), (3.02, .4), (4.1, .3) }, new[] { (1, 1), (2.76, .4) } })
                    {
                        var bell = Enumerable.Range(0, (int)(1.2 * Wave.Rate)).Select(i => (float)(.2 * parts.Sum(p => p.Item2 * Math.Sin(2 * Math.PI * note * p.Item1 * i / Wave.Rate)) * Math.Pow(10, -3 * i / (seconds * Wave.Rate)))).ToArray();
                        Assert.Greater(Meter.Rings(bell), most, $"a bell at {note} Hz, {seconds} s");
                        // And hidden in a real cue, as loud as it.
                        foreach (var cue in new[] { Cue.Claim, Cue.ArtsReady })
                        {
                            var with = Of(cue).ToArray();
                            var loud = (float)Math.Pow(10, (Meter.Momentary(with, with) - Meter.Momentary(bell, bell)) / 20);
                            for (var i = 0; i < Math.Min(with.Length, bell.Length); i++) with[i] += loud * bell[i];
                            if (seconds >= 1) Assert.Greater(Meter.Rings(with), most, $"a bell at {note} Hz, {seconds} s, under {cue}");
                        }
                    }
        }

        /// <summary>A person who makes a better one puts it there under the same name, and it is heard.</summary>
        [Test]
        public void ARealFileTakesThePlace()
        {
            var files = All.SelectMany(c => Enumerable.Range(0, CueFiles.Most).Select(v => CueFiles.Of(c, v))).ToArray();
            CollectionAssert.AllItemsAreUnique(files);
            CollectionAssert.IsSubsetOf(new[] { "Cues/tap", "Cues/tap_2", "Cues/chest_open", "Cues/level_up" }, files);

            // A file with another name would never be heard, and nobody would know.
            var folder = Path.Combine(PaperMenu.Repo, "client", "Assets", "Game", "Sound", "Resources", "Cues");
            CollectionAssert.IsSubsetOf(Directory.GetFiles(folder).Where(f => !f.EndsWith(".meta", StringComparison.Ordinal)).Select(f => "Cues/" + Path.GetFileNameWithoutExtension(f)), files);

            // Were only the tap there: what is silent does not swallow it.
            var board = new SoundBoard(() => 1, cue => cue == Cue.Tap);
            board.Say(Cue.Tap);
            board.Say(Cue.Page);
            Assert.IsTrue(board.Take(16, out var sound));
            Assert.AreEqual(Cue.Tap, sound.Cue);
            board.Say(Cue.Page);
            Assert.IsFalse(board.Take(16, out _));
        }

        /// <summary>
        /// A click is a jump. It begins and ends in silence. The third line of before, that no step is over .75 of the loudest, held for soft sines; in a recording of a coin or a latch the wave
        /// goes from top to bottom within two samples and there is no click. What would be a fault in a recording is a top that was cut off, so that is looked for now.
        /// </summary>
        [Test]
        public void NothingClicks()
        {
            foreach (var cue in All)
                foreach (var wave in Meter.Of(cue).Select(w => w.Left))
                {
                    var peak = Peak(wave);
                    Assert.Less(Math.Abs(wave[0]), .01f * peak, cue + " begins with a jump");
                    Assert.Less(Peak(wave.Take(6)), .2f * peak, cue + " is there at once");
                    Assert.Less(Peak(wave.Skip(wave.Length - 48)), .02f * peak, cue + " is cut off");
                    var flat = 0;
                    for (var i = 1; i < wave.Length; i++)
                    {
                        flat = Math.Abs(wave[i]) > .95f * peak && wave[i] == wave[i - 1] ? flat + 1 : 0;
                        Assert.Less(flat, 4, cue + " has its tops cut off");
                    }
                }
        }

        /// <summary>What comes often is short and soft, the great moments are the loud ones, and none jumps out of the row.</summary>
        [Test]
        public void OneQuietRow()
        {
            float Loud(Cue cue) => Meter.Of(cue).Average(w => Meter.Loudness(w.Left));
            float Seconds(Cue cue) => Meter.Of(cue).Max(w => w.Seconds);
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
            // Each asks the mix too, and the music of both places and layers, or nobody makes room for anybody.
            foreach (var line in new[] { "_loud[i] * Mix.Now.Loud(Bus.Menu)", "var room = Mix.Now.Loud(Bus.Music);", "_music.Loud(i) * room, _music.UpperLoud(i) * room" }) StringAssert.Contains(line, keeper);
            // The limiter is behind all voices and not in each of them: none sits beside the ear.
            StringAssert.Contains("voices.transform.SetParent(transform, false);", keeper);
            StringAssert.DoesNotContain("NewSource(gameObject", keeper);
            StringAssert.DoesNotContain("MusicPlace(gameObject", keeper);
            // What BlowDesk says is what the voices do (BlowTests): the slider, left and right, the stop before a Break.
            var speaker = File.ReadAllText(Path.Combine(game, "Impact", "Speaker.cs"));
            foreach (var line in new[] { "_desk.Begin(show, GameTime.Delta, volume);", "_desk.StopsAll; i++) _voices[i].Stop();", "(voice.pitch, voice.panStereo, voice.volume) = (ask.Pitch, ask.Side, _desk.Loud(at));", "_voices[i].volume = _desk.Loud(i);", "Swell(show.Rise, _desk.LoudOfTheRise(show));" })
                StringAssert.Contains(line, speaker);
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

        /// <summary>
        /// Of the 900 MB of a fight. It was one and a half for 18 short beeps; now there are 25 kinds, most in four versions, in 48,000 numbers a second. Short ones lie unpacked in the memory, so that none begins
        /// late, and take there what they take here. Music, and whatever is long, is read while it plays and takes none.
        /// </summary>
        [Test]
        public void TheyAreSmall()
        {
            Assert.Less(Directory.GetFiles(Meter.Folder("Sound", "Resources", "Cues"), "*.wav").Sum(f => new FileInfo(f).Length), 7_000_000);
            var importer = File.ReadAllText(Meter.Folder("Sound", "Editor", "SoundFiles.cs")).Replace("\r", "");
            StringAssert.Contains("settings.loadType = AudioClipLoadType.Streaming;\n                settings.compressionFormat = AudioCompressionFormat.Vorbis;\n                settings.quality = .7f;", importer);
            foreach (var meta in Directory.GetFiles(Meter.Folder("Sound", "Resources", "Music"), "*.ogg.meta").Select(File.ReadAllText))
            {
                StringAssert.Contains("loadType: 2", meta, "a track that is not streamed takes some 40 MB");
                StringAssert.Contains("compressionFormat: 1", meta);
                StringAssert.Contains("quality: 0.7", meta, "as the importer has it, or the same file sounds otherwise on the next machine");
            }
            foreach (var wav in new[] { Meter.Folder("Sound", "Resources", "Cues"), Meter.Folder("Impact", "Resources", "Blows") }.SelectMany(f => Directory.GetFiles(f, "*.wav")))
            {
                Assert.Less(Meter.Of(wav).Seconds, 5, wav + " is long: stream it");
                StringAssert.Contains("loadType: 0", File.ReadAllText(wav + ".meta"), wav);
            }
        }

        /// <summary>It acts at once and never lets anything over the ceiling, and what is soft goes through as it is.</summary>
        [Test]
        public void TheLimiterHolds()
        {
            var limiter = new Limiter();
            var loud = Enumerable.Range(0, 48_000).Select(i => 3 * (float)Math.Sin(i * .05)).ToArray();
            limiter.Run(loud, 2, 48_000);
            Assert.LessOrEqual(Peak(loud), Limiter.Ceiling + .0001f);
            Assert.Greater(Peak(loud), Limiter.Ceiling * .95f);
            var soft = Enumerable.Range(0, 480).Select(i => .3f * (float)Math.Sin(i * .05)).ToArray();
            var now = soft.ToArray();
            new Limiter().Run(now, 2, 48_000);
            CollectionAssert.AreEqual(soft, now);
        }

        private static double[] Print(float[] wave)
        {
            const int heights = 8, steps = 8;
            // The first 600 ms, where the ear decides.
            var part = (int)(.6 * Wave.Rate / steps);
            var print = new double[heights * steps];
            for (var s = 0; s < steps; s++)
                for (var h = 0; h < heights; h++)
                    for (var third = 0; third < 5; third++)
                    {
                        var note = 220 * Math.Pow(2, (h * 5 + third) / 9.0);
                        double sin = 0, cos = 0;
                        for (var i = s * part; i < Math.Min(wave.Length, (s + 1) * part); i++)
                        {
                            sin += wave[i] * Math.Sin(2 * Math.PI * note * i / Wave.Rate);
                            cos += wave[i] * Math.Cos(2 * Math.PI * note * i / Wave.Rate);
                        }
                        print[s * heights + h] += Math.Sqrt(sin * sin + cos * cos);
                    }
            var all = Math.Sqrt(print.Sum(p => p * p));
            return print.Select(p => p / all).ToArray();
        }
    }
}
