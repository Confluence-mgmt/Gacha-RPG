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
            CueFiles.StandInsAreOn = true;
            keeper.Fill();
            bool Has() => keeper.GetComponents<AudioSource>().Any(s => s.clip != null && (s.clip.name == "Cue Claim" || s.clip.name == "claim")); // the stand-in, or the real file
            var end = Time.realtimeSinceStartup + 20;
            while (!Has() && Time.realtimeSinceStartup < end)
            {
                Cues.Say(Cue.Claim); // the first ones are said before the sounds are made
                yield return null;
            }
            Assert.IsTrue(Has());

            // In the back all of the app is silent, also what others play.
            keeper.SendMessage("OnApplicationPause", true);
            Assert.AreEqual(0, AudioListener.volume);
            keeper.SendMessage("OnApplicationPause", false);
            Assert.AreEqual(1, AudioListener.volume);
        }

        /// <summary>As the app is: no file is there, the stand-ins are off, nothing plays and nothing is written into the log.</summary>
        [UnityTest]
        public IEnumerator WithoutFilesItIsSilent()
        {
            var keeper = Object.FindAnyObjectByType<SoundKeeper>();
            CueFiles.StandInsAreOn = false;
            keeper.Fill();
            for (var i = 0; i < 60; i++)
            {
                Cues.Say(Cue.Count);
                yield return null;
            }
            Assert.IsFalse(keeper.GetComponents<AudioSource>().Any(s => s.clip != null && s.clip.name == "Cue Count"));
        }

        [TearDown]
        public void AsInTheApp()
        {
            CueFiles.StandInsAreOn = false;
            Object.FindAnyObjectByType<SoundKeeper>().Fill();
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
