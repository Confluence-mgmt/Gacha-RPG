using System.Collections;
using System.Linq;
using Game.App;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Audio.Tests
{
    /// <summary>Needs Unity: play mode. Nobody hears the machine that runs it, so it looks at what plays.</summary>
    public sealed class SoundInUnityTests
    {
        [UnityTest]
        public IEnumerator ACueReachesASpeaker()
        {
            var keeper = Object.FindAnyObjectByType<SoundKeeper>();
            Assert.IsNotNull(keeper, "it is there from the start of the app");
            Assert.IsNotNull(keeper.GetComponent<AudioListener>());
            bool Has() => keeper.GetComponents<AudioSource>().Any(s => s.clip != null && s.clip.name == "Cue Claim");
            var end = Time.realtimeSinceStartup + 20;
            while (!Has() && Time.realtimeSinceStartup < end)
            {
                Cues.Say(Cue.Claim); // the first ones are said before the sounds are made
                yield return null;
            }
            Assert.IsTrue(Has());
        }

        /// <summary>No file of the twelve is there: nothing plays, and nothing is written into the log, which would make this red.</summary>
        [UnityTest]
        public IEnumerator MusicWithoutAFile()
        {
            Cues.Play(Track.Summon);
            for (var i = 0; i < 30; i++) yield return null;
            Cues.Play(Track.Home);
            for (var i = 0; i < 30; i++) yield return null;
        }
    }
}
