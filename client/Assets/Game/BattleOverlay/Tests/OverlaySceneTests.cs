using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay.Tests
{
    /// <summary>Needs Unity: play mode, the real Battle scene. That nothing waits for ever is in Until.</summary>
    public sealed class OverlaySceneTests
    {
        private OverlayScreen _it = null!;
        private Overlay _overlay = null!;

        [UnityTest]
        public IEnumerator FingersPlayTheRealScene()
        {
            yield return Ready();
            var fight = _overlay.Fight;
            var texts = _it.GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text).ToArray();
            CollectionAssert.Contains(texts, "Menu");
            CollectionAssert.Contains(texts, _overlay.Items[0]!.Facts.Name);
            Assert.IsTrue(_it.GetComponentsInChildren<TextMeshProUGUI>().All(t => t.font != null && !t.raycastTarget));
            Assert.IsTrue(_it.GetComponentsInChildren<Image>().All(i => i.sprite != null || i.GetComponent<Touchpad>() != null));

            // What the overlay says stands where it says, on this glass too.
            var card = Group("Card 1");
            var painted = _it.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Card 1");
            var corners = new Vector3[4];
            painted.GetWorldCorners(corners);
            var from = _it.GetComponentsInChildren<Touchpad>().Single().From.InverseTransformPoint(corners[1]);
            Assert.AreEqual(card.Box.X + card.X, from.x, .5f);
            Assert.AreEqual(card.Box.Y + card.Y, -from.y, .5f);

            fight.SkipMoment();
            var wasAuto = _overlay.IsAuto;
            Tap(Middle("Auto"));
            yield return Until(() => _overlay.IsAuto != wasAuto);
            yield return Until(() => _overlay.Hands.RefusalOf(0, ActionSlot.Skill) == ActionRefusal.None || fight.IsOver);
            var before = fight.Inputs.Count;
            Tap(Middle("Card 1"));
            yield return Until(() => fight.Inputs.Count > before);
            Assert.AreEqual(InputAction.Skill, fight.Inputs[before].Action);

            // The fight alone, with the same inputs, is the same one.
            var alone = Sim.Battle.Create(fight.Rules, fight.Setup, fight.Seed);
            fight.Clock.Set(Hold.Player, true);
            while (alone.State.Tick < fight.State.Tick) alone.Step(fight.Inputs.Where(i => i.Tick == alone.State.Tick + 1).ToArray());
            Assert.AreEqual(alone.StateHash(), fight.Hash);
        }

        [UnityTest]
        public IEnumerator MenuPausesAndGoesOn()
        {
            yield return Ready();
            var fight = _overlay.Fight;
            fight.SkipMoment();
            yield return Until(() => fight.State.Tick > 5);
            Tap(Middle("Menu"));
            yield return Until(() => _it.Page != null);
            var tick = fight.State.Tick;
            yield return null;
            yield return null;
            Assert.AreEqual(tick, fight.State.Tick);
            Tap(PartOnPage(Pages.Tab + Count.Taken));
            yield return Until(() => _it.Page!.Part(Pages.Tab + Count.Taken).State == State.Selected);
            Tap(PartOnPage(Pages.GoOn));
            yield return Until(() => _it.Page == null && fight.State.Tick > tick);
        }

        [UnityTest]
        public IEnumerator TheEndAndAway()
        {
            yield return Ready();
            var fight = _overlay.Fight;
            for (var i = 0; i < 3000 && !fight.IsOver; i++) fight.Pass(.1f);
            Assert.IsTrue(fight.IsOver);
            yield return Until(() => _overlay.End.Phase == EndPhase.Results || _overlay.End.Phase == EndPhase.Offer);
            Assert.IsNotNull(_it.Page);

            // Leaving takes everything along, and Unity finds nothing that still shows a picture that is gone.
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Assert.IsTrue(_it == null);
            LogAssert.NoUnexpectedReceived();
        }

        private Group Group(string id) => _overlay.Sheet.Groups.Single(g => g.Id == id);

        /// <summary>In pixels of the screen. The canvas is an overlay, so its places in the world are those pixels.</summary>
        private Vector2 Middle(string id)
        {
            var box = Group(id).Box;
            return _it.GetComponentsInChildren<Touchpad>().Single().From.TransformPoint(new Vector3(box.MiddleX, -box.MiddleY));
        }

        private Vector2 PartOnPage(string id)
        {
            var layout = new ScreenLayout("one", new List<Element> { _it.Page!.Part(id) });
            var frame = _it.GetComponent<SceneFrame>();
            var all = frame.Background.rect;
            var glass = new Glass(all.width, all.height, (1 - frame.Safe.anchorMax.y) * all.height, frame.Safe.anchorMin.y * all.height);
            var box = new Placing(glass, layout).Rect(layout.Elements[0]);
            return _it.GetComponentsInChildren<Touchpad>().Single().From.TransformPoint(new Vector3(box.MiddleX, -box.MiddleY));
        }

        /// <summary>As the input system does it: whatever lies on top at this place gets the finger.</summary>
        private static void Tap(Vector2 at)
        {
            var data = new PointerEventData(EventSystem.current) { position = at, pressPosition = at, pointerId = 7, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.IsNotEmpty(hits, "nothing at {0}", at);
            data.pointerCurrentRaycast = data.pointerPressRaycast = hits[0];
            var target = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerDownHandler);
            Assert.IsNotNull(target, "{0} takes no finger", hits[0].gameObject.name);
            data.pointerPress = target;
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
        }

        private IEnumerator Ready()
        {
            var before = Find();
            Assert.IsTrue(BattleScreen.OpenTest());
            yield return Until(() => Find() != null && Find() != before && Find()!.Overlay != null);
            _it = Find()!;
            _overlay = _it.Overlay!;
            yield return Until(() => _it.GetComponentsInChildren<Touchpad>().Length == 1);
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
