using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.Contracts;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.FirstSession.Tests
{
    /// <summary>Needs Unity: play mode. The first fight with its lessons, in the real Battle scene.</summary>
    public sealed class FirstFightSceneTests : NewPlayerScene
    {
        /// <summary>From the start of the app into the first fight by itself, through its lessons with the real cards, and back to the next step.</summary>
        [UnityTest]
        public IEnumerator TheFirstFight()
        {
            yield return Lesson();
            var coach = Coach()!;
            var overlay = coach.GetComponent<OverlayScreen>().Overlay!;
            var fight = overlay.Fight;
            foreach (var lesson in new[] { FirstSession.Lesson.Skill, FirstSession.Lesson.Arts, FirstSession.Lesson.Break })
            {
                yield return Until(() => coach.Lessons!.Waits && coach.Lessons.Now == lesson, lesson.ToString());
                var tick = fight.State.Tick;
                yield return null;
                yield return null;
                Assert.AreEqual(tick, fight.State.Tick);
                Assert.IsNotNull(Finger.Part("Say"));
                if (lesson == FirstSession.Lesson.Arts) overlay.Hands.Flicked(coach.Lessons!.Column);
                else overlay.Hands.Tapped(new TouchPlace(PlaceKind.Card, coach.Lessons!.Column));
            }
            yield return Until(() => coach.Lessons!.Now == FirstSession.Lesson.Free && Finger.Part("Dark/All") == null, "he is free");
            var end = Time.realtimeSinceStartup + 60;
            for (var i = 0; i < 4000 && !fight.IsOver && Time.realtimeSinceStartup < end;)
            {
                fight.Pass(.1f);
                coach.Lessons!.Pass(.1f);
                if (fight.Clock.IsHeld) yield return null; // a cut-in waits for a picture
                else i++;
            }
            Assert.AreEqual(Sim.BattleOutcome.Victory, fight.State.Outcome);
            yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Home && Server!.Info.Step == SessionStep.StoryScene, "back, and the step is over");
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>The fight stands still and one card is bright: the first lesson. A fight is opened for each size, here by the whole way from Home. Its places are measured without Unity (PlacesTests).</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator LessonPicture() => Captures.Of("first-lesson", Lesson, eachAnew: true, isMeasured: false);

        private static CoachScreen? Coach() => UnityEngine.Object.FindObjectsByType<CoachScreen>(FindObjectsSortMode.None).SingleOrDefault(c => c.Lessons != null);

        /// <summary>To the first lesson, from the start.</summary>
        private IEnumerator Lesson()
        {
            SessionPlaces.Memory = new SessionMemory(Path.Combine(Folder, Guid.NewGuid().ToString("N")), () => SignIn.Player, Debug.LogWarning);
            yield return Begin(SessionStep.OpeningFight);
            yield return Until(() => SceneManager.GetActiveScene().name == SceneNames.Battle && Coach()?.Lessons?.Waits == true && Finger.Part("Say") != null, "the first lesson");
        }
    }
}
