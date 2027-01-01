using System;
using System.IO;
using System.Linq;
using Game.App;
using Game.Audio;
using Game.Impact;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// tools/sounds/sounds.html, the page on which a person hears everything the game plays. It links the very files of the game, so it is never behind them. It is written anew with
    /// SOUND_PAGE=write (tools/sounds/README.md), and red here when a sound came or went.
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
            ("rest", Cue.GoldBall, "Gold ball", "It arrives at the card of a hero and feeds his Arts. Some hundred in a fight"),
            ("rest", Cue.Chest, "Chest lands", "One after the other, before they open"),
            ("rest", Cue.Grow, "Growing", "The lights run from the material to the hero"),
            ("rest", Cue.Flash, "Flash", "They arrive"),
            ("rest", Cue.Heal, "Healing", "Heroes get much health back in a fight"),
            ("rest", Cue.Strengthen, "Strengthening", "Heroes are stronger for a while"),
            ("rest", Cue.Defeat, "Defeat", "The fight is lost"),
            ("rest", Cue.SkillCalled, "Skill called", "The hero of a card goes to his Skill"),
            ("rest", Cue.ArtsReady, "Arts ready", "The bar of a hero is full"),
            ("rest", Cue.EnemyFalls, "An enemy falls", ""),
            ("rest", Cue.HeroFalls, "A hero falls", ""),
            ("rest", Cue.Swipe, "Swipe", "An Arts is called by a swipe"),
            ("rest", Cue.Roar, "Roar", "The giant, as his fight begins"),
        };

        [Test]
        public void ThePageHasEverySoundAsItIsNow()
        {
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(Cue)), Cues.Select(c => c.Cue));
            Assert.AreEqual(10, Cues.Count(c => c.Group == "first"));
            var all = Cues.Select(c => (c.Group, Name: c.Cue.ToString(), c.Title, c.When, Files: Enumerable.Range(0, CueFiles.Most).Select(v => "Sound/Resources/" + CueFiles.Of(c.Cue, v) + ".wav").Where(Exists).ToArray()))
                .Concat(BlowSounds.Families.Select(f => (Group: "blows", Name: f, Title: f.Replace('_', ' '), When: "", Files: Enumerable.Range(0, BlowSounds.CountOf(f)).Select(v => "Impact/Resources/" + BlowSounds.FileOf(f, v) + ".wav").ToArray())))
                .Concat(((Track[])Enum.GetValues(typeof(Track))).Select(t => (Group: "music", Name: "Music" + t, Title: t.ToString(), When: "", Files: new[] { "Sound/Resources/" + MusicMix.FileOf(t) + ".ogg" }.Where(Exists).ToArray())))
                .Where(s => s.Files.Length > 0).Select(s => $"{{ group: '{s.Group}', name: '{s.Name}', title: '{s.Title}', when: '{s.When}', files: ['{string.Join("', '", s.Files)}'] }},").ToArray();
            var page = Path.Combine(Folder, "sounds.html");
            var wanted = File.ReadAllText(Path.Combine(Folder, "template.html")).Replace("\r", "").Replace("/*SOUNDS*/", string.Join("\n", all));
            if (Environment.GetEnvironmentVariable("SOUND_PAGE") == "write") File.WriteAllText(page, wanted);
            Assert.AreEqual(wanted, File.ReadAllText(page).Replace("\r", ""), "write the page anew: SOUND_PAGE=write");
        }

        private static bool Exists(string file) => File.Exists(Path.Combine(ClientFolder.Path, "Assets", "Game", file));
    }
}
