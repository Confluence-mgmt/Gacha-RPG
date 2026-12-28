using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Game.App;
using Game.Audio;
using Game.Impact;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// tools/sounds/sounds.html, the page on which a person hears what the menus play. It is written anew with SOUND_PAGE=write (tools/sounds/README.md), and red here
    /// when a sound has changed and the page has not.
    /// </summary>
    public sealed class SoundPageTests
    {
        private static readonly string Folder = Path.Combine(ClientFolder.Path, "..", "tools", "sounds");

        /// <summary>The first ten are those a player hears most or remembers longest.</summary>
        private static readonly (string Group, Cue Cue, string Title, string When)[] Cues =
        {
            ("first", Cue.Tap, "Tap", "Every button. The one that is heard five hundred times"),
            ("first", Cue.Page, "Page", "Another page comes"),
            ("first", Cue.Open, "Open", "A box opens over the page"),
            ("first", Cue.Refused, "Refused", "It does not go now"),
            ("first", Cue.Claim, "Claim", "A reward is taken"),
            ("first", Cue.Coin, "Coin", "It arrives at its counter"),
            ("first", Cue.ChestOpen, "Chest opens", "What dropped in a fight"),
            ("first", Cue.GrowWord, "The word of growing", "Stronger! over the values"),
            ("first", Cue.LevelUp, "Level up", "Each level, step or rank. It climbs from one to the next"),
            ("first", Cue.Warning, "Warning", "The boss raises his fist"),
            ("rest", Cue.Back, "Back", "One page back, or a box closes"),
            ("rest", Cue.Count, "Counting up", "One step of a number that runs, sixteen in a second at most"),
            ("rest", Cue.Chest, "Chest lands", "One after the other, before they open"),
            ("rest", Cue.Grow, "Growing", "The lights run from the material to the hero"),
            ("rest", Cue.Flash, "Flash", "They arrive"),
            ("rest", Cue.Heal, "Healing", "Heroes get much health back in a fight"),
            ("rest", Cue.Strengthen, "Strengthening", "Heroes are stronger for a while"),
            ("rest", Cue.Defeat, "Defeat", "The fight is lost"),
        };

        [Test]
        public void ThePageHasEverySoundAsItIsNow()
        {
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(Cue)), Cues.Select(c => c.Cue));
            Assert.AreEqual(10, Cues.Count(c => c.Group == "first"));
            var all = Cues.Select(c => (c.Group, Name: c.Cue.ToString(), c.Title, c.When, Wave: CueSounds.Make(c.Cue))).Concat(new[]
            {
                Old(Sound.Basic, "A plain blow", .6f), Old(Sound.Critical, "A critical blow", .6f), Old(Sound.Portal, "The portal opens", 1),
            }).ToArray();
            var page = Path.Combine(Folder, "sounds.html");
            if (Environment.GetEnvironmentVariable("SOUND_PAGE") == "write")
                File.WriteAllText(page, File.ReadAllText(Path.Combine(Folder, "template.html")).Replace("/*SOUNDS*/", string.Join("\n", all.Select(s =>
                    FormattableString.Invariant($"{{ group: '{s.Group}', name: '{s.Name}', title: '{s.Title}', when: '{s.When}', seconds: {s.Wave.Length / (float)CueSounds.Rate:0.00}, wav: '{Convert.ToBase64String(Wav(s.Wave))}' }},")))));

            var there = Regex.Matches(File.ReadAllText(page), @"name: '(\w+)'.*?wav: '([^']+)'");
            CollectionAssert.AreEqual(all.Select(s => s.Name), there.Select(m => m.Groups[1].Value));
            foreach (var (sound, match) in all.Zip(there))
            {
                byte[] now = Wav(sound.Wave), before = Convert.FromBase64String(match.Groups[2].Value);
                Assert.AreEqual(now.Length, before.Length, sound.Name + " has another length: write the page anew");
                // Another machine may round a sine another way, but no ear hears two steps of 32,768.
                for (var i = 44; i < now.Length; i += 2)
                    if (Math.Abs(BitConverter.ToInt16(now, i) - BitConverter.ToInt16(before, i)) > 2) Assert.Fail(sound.Name + " sounds different now: write the page anew");
            }
        }

        /// <param name="loud">As loud as the game plays it.</param>
        private static (string Group, string Name, string Title, string When, float[] Wave) Old(Sound sound, string title, float loud) => ("old", sound.ToString(), title, "To compare how loud", Sounds.Make(sound).Select(v => v * loud).ToArray());

        /// <summary>One channel, 16 bits.</summary>
        private static byte[] Wav(float[] wave)
        {
            using var stream = new MemoryStream();
            using var to = new BinaryWriter(stream, Encoding.ASCII);
            to.Write(Encoding.ASCII.GetBytes("RIFF"));
            to.Write(36 + wave.Length * 2);
            to.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            to.Write(16);
            to.Write((short)1);
            to.Write((short)1);
            to.Write(CueSounds.Rate);
            to.Write(CueSounds.Rate * 2);
            to.Write((short)2);
            to.Write((short)16);
            to.Write(Encoding.ASCII.GetBytes("data"));
            to.Write(wave.Length * 2);
            foreach (var v in wave) to.Write((short)Math.Round(Math.Clamp(v, -1, 1) * 32767));
            to.Flush();
            return stream.ToArray();
        }
    }
}
