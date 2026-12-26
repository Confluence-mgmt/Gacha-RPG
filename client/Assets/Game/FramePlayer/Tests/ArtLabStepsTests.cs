using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.FramePlayer.ArtLab;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.FramePlayer.Tests
{
    /// <summary>
    /// Needs Unity: play mode. The parts of ArtLabSceneTests.ClearWhileFiguresLive, each alone, from the harmless to the suspicious. Each says
    /// its steps. ci/unity-tests.sh runs the others again without one that hangs, so one run tells of all of them.
    /// </summary>
    public sealed class ArtLabStepsTests
    {
        private GameObject? _stage;

        [SetUp]
        public void DrawnUnitsOnly() => UnitLibrary.Use(new DrawnSource());

        [TearDown]
        public void RealUnitsAgain()
        {
            if (_stage != null) UnityEngine.Object.Destroy(_stage);
            UnitLibrary.Use(null);
        }

        [UnityTest, Order(1)]
        public IEnumerator TheLabStands()
        {
            yield return OpenLab();
            var frame = Frame();
            var menu = frame.Menu;
            Debug.Log(FormattableString.Invariant($"screen {Screen.width} x {Screen.height}, camera {frame.Camera.pixelWidth} x {frame.Camera.pixelHeight}, aspect {frame.Camera.aspect}, size {frame.Camera.orthographicSize}, menu {menu.layout}"));
            Assert.That(frame.Camera.orthographicSize, Is.GreaterThan(1f).And.LessThan(1000f));
            yield return Frames(3);
        }

        [UnityTest, Order(2)]
        public IEnumerator NextWithoutClear()
        {
            yield return OpenLab();
            for (var i = 0; i < 3; i++)
            {
                PressNext();
                yield return Frames(1);
            }
        }

        [UnityTest, Order(3)]
        public IEnumerator ClearWithoutAFigure()
        {
            var view = Figure();
            yield return Frames(2);
            UnityEngine.Object.Destroy(view.gameObject);
            yield return Frames(1);
            Clear();
            yield return Frames(3);
        }

        [UnityTest, Order(4)]
        public IEnumerator ClearWithAFigureThatLives()
        {
            var view = Figure();
            yield return Frames(2);
            Clear();
            yield return Frames(1);
            view.Advance(1 / 12.0);
            yield return Frames(3);
            Assert.IsTrue(view != null);
        }

        [UnityTest, Order(5)]
        public IEnumerator ClearInTheLab()
        {
            yield return OpenLab();
            Clear();
            yield return Frames(3);
        }

        [UnityTest, Order(6)]
        public IEnumerator ClearInTheLabThenNext()
        {
            yield return OpenLab();
            Clear();
            PressNext();
            yield return Frames(3);
        }

        private static IEnumerator OpenLab()
        {
            Debug.Log("step: opens the scene");
            yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
            Debug.Log("step: the scene is loaded");
            yield return Frames(1);
            Assert.AreEqual(DrawnUnits.Boss, Frame().GetComponent<ArtLabScreen>().State.Unit);
        }

        /// <summary>The boss in a scene with a camera and nothing else of ours.</summary>
        private FigureView Figure()
        {
            _stage = new GameObject("Stage");
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(_stage.transform, false);
            camera.transform.localPosition = new Vector3(0, 0, -10);
            camera.orthographic = true;
            var view = FigureView.Create(UnitLibrary.Load(DrawnUnits.Boss)!, _stage.transform);
            view.Player.Play("basic_1");
            view.Advance(0);
            Assert.IsTrue(view.GetComponentsInChildren<SpriteRenderer>().All(r => r.sprite != null));
            Debug.Log("step: the figure stands");
            return view;
        }

        private static void Clear()
        {
            Debug.Log("step: clears");
            UnitLibrary.Clear();
            Debug.Log("step: cleared");
        }

        private static void PressNext()
        {
            Debug.Log("step: presses next");
            var button = Frame().Menu.Q<Button>("next");
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
            Debug.Log("step: pressed next");
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 1; i <= count; i++)
            {
                yield return null;
                Debug.Log($"step: frame {i} of {count}");
            }
        }

        private static SceneFrame Frame() => UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();
    }
}
