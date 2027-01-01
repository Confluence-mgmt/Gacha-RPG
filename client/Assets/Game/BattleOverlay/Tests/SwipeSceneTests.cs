using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Game.BattleOverlay.Tests
{
    /// <summary>
    /// Needs Unity: play mode and the real Battle scene. Swipes come as they do on a phone, as events of a touch screen and of a mouse, through the input system and the event system down to the hands (T-258).
    /// Every shape of the same fifty plays without Unity in SwipeTests.
    /// </summary>
    public sealed class SwipeSceneTests
    {
        private InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editor;
#endif
        private readonly List<InputDevice> _devices = new List<InputDevice>();
        private bool _isPressed;

        [SetUp]
        public void NobodyLooksAtThisWindow()
        {
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        }

        [TearDown]
        public void AsItWas()
        {
            foreach (var device in _devices) InputSystem.RemoveDevice(device);
            _devices.Clear();
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editor;
#endif
        }

        [UnityTest]
        public IEnumerator FiftyOfFiftyByRealEvents([Values(false, true)] bool isMouse)
        {
            OverlayScreen? before = Find();
            Assert.IsTrue(BattleScreen.OpenTest());
            yield return Until(() => Find() != null && Find() != before && Find()!.Overlay != null);
            var it = Find()!;
            var overlay = it.Overlay!;
            yield return Until(() => it.GetComponentsInChildren<Touchpad>().Length == 1);
            var from = it.GetComponentsInChildren<Touchpad>().Single().From;
            var canvas = from.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            overlay.Fight.SkipMoment();

            InputDevice device = isMouse ? (InputDevice)InputSystem.AddDevice<Mouse>() : InputSystem.AddDevice<Touchscreen>();
            _devices.Add(device);
            var card = overlay.Sheet.Groups.Single(g => g.Id == "Card 2").Box;
            var unit = overlay.Fight.State.Units[overlay.Hands.UnitOf(1)];
            // With nothing in the gauge every flick that is understood is answered with that, and nobody performs: so fifty of them take no five minutes.
            var (understood, withTheFingerDown) = (0, 0);
            overlay.Hands.Refused += (place, _) =>
            {
                if (!place.Equals(new TouchPlace(PlaceKind.Card, 1))) return;
                understood++;
                if (_isPressed) withTheFingerDown++;
            };
            var lost = new List<string>();
            for (var i = 0; i < 50 && !overlay.Fight.IsOver; i++)
            {
                var (kind, far, aside, pictures) = (i % 5) switch
                {
                    0 => ("short", 74f + i, i - 20f, 3),
                    1 => ("long", 420f + (6 * i), i - 20f, 6),
                    2 => ("slow", 130f + i, 20f - i, 30),
                    3 => ("slanted", 120f + (4 * i), (120f + (4 * i)) * (i % 2 == 0 ? .7f : -.7f), 5),
                    _ => ("quick", 180f, 10f, 1),
                };
                unit.Gauge.Milli = 0;
                var was = understood;
                Send(device, 1 + i, TouchPhase.Began, At(0));
                yield return null;
                for (var k = 1; k <= pictures; k++)
                {
                    unit.Gauge.Milli = 0;
                    Send(device, 1 + i, TouchPhase.Moved, At(k / (float)pictures));
                    yield return null;
                }
                Send(device, 1 + i, TouchPhase.Ended, At(1));
                yield return null;
                yield return null;
                if (understood != was + 1) lost.Add($"{kind} {i}: {understood - was}");

                Vector2 At(float share)
                {
                    var world = from.TransformPoint(new Vector3(card.MiddleX + (aside * share), -(card.MiddleY - (far * share)), 0));
                    return RectTransformUtility.WorldToScreenPoint(camera, world);
                }
            }
            CollectionAssert.IsEmpty(lost);
            Assert.AreEqual(50, understood);
            Assert.AreEqual(50, withTheFingerDown, "it counts at a distance, and not when the finger lifts");
        }

        private void Send(InputDevice device, int finger, TouchPhase phase, Vector2 at)
        {
            _isPressed = phase != TouchPhase.Ended;
            if (device is Mouse mouse) InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, _isPressed));
            else InputSystem.QueueStateEvent((Touchscreen)device, new TouchState { touchId = finger, phase = phase, position = at, pressure = 1 });
        }

        private static OverlayScreen? Find() => UnityEngine.Object.FindObjectsByType<OverlayScreen>(FindObjectsSortMode.None).FirstOrDefault();

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 30;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("waited 30 seconds");
                yield return null;
            }
        }
    }
}
