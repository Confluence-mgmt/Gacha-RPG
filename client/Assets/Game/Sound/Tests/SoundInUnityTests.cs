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
            Assert.IsEmpty(keeper.GetComponents<AudioSource>(), "a voice beside the limiter has one of its own");
            bool Has() => keeper.GetComponentsInChildren<AudioSource>().Any(s => s.clip != null && s.clip.name.StartsWith("claim", System.StringComparison.Ordinal)); // one of its versions
            var end = Time.realtimeSinceStartup + 20;
            while (!Has() && Time.realtimeSinceStartup < end)
            {
                Cues.Say(Cue.Claim); // the first ones are said before the files are read
                yield return null;
            }
            Assert.IsTrue(Has());

            // In the back all of the app is silent, also what others play.
            keeper.SendMessage("OnApplicationPause", true);
            Assert.AreEqual(0, AudioListener.volume);
            keeper.SendMessage("OnApplicationPause", false);
            Assert.AreEqual(1, AudioListener.volume);
        }

        /// <summary>Story tense has no file yet: nothing plays, and nothing is written into the log, which would make this red. Home has one.</summary>
        [UnityTest]
        public IEnumerator MusicWithAndWithoutAFile()
        {
            Cues.Play(Track.StoryTense);
            for (var i = 0; i < 30; i++) yield return null;
            Cues.Play(Track.Home);
            var keeper = Object.FindAnyObjectByType<SoundKeeper>();
            var end = Time.realtimeSinceStartup + 20;
            while (!keeper.GetComponentsInChildren<AudioSource>().Any(s => s.clip != null && s.clip.name == "home") && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(keeper.GetComponentsInChildren<AudioSource>().Any(s => s.clip != null && s.clip.name == "home"));
            for (var i = 0; i < 30; i++) yield return null;
        }
    }
}
