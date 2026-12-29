using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Game.UiKit.Tests;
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
            var painted = _it.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Card 1" && t.GetComponent<CanvasGroup>() != null); // a picture in the group has the same name
            var corners = new Vector3[4];
            painted.GetWorldCorners(corners);
            var from = _it.GetComponentsInChildren<Touchpad>().Single().From.InverseTransformPoint(corners[1]);
            Assert.AreEqual(card.Box.X + card.X, from.x, .5f);
            Assert.AreEqual(card.Box.Y + card.Y, -from.y, .5f);

            fight.SkipMoment();
            var wasAuto = _overlay.IsAuto;
            Tap(Middle("Auto"));
            yield return Until(() => _overlay.IsAuto != wasAuto);
            yield return Until(() => fight.Inputs.Count > 0); // the button shows it at once, the sim gets it with the next tick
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

        /// <summary>The health leans and other words do not, and the small pieces of the gauge lie in one sheet, which comes back when the app does.</summary>
        [UnityTest]
        public IEnumerator TheCardsAreDrawnAsTheyShould()
        {
            yield return At(o => OverlayPictures.Lit(o).Length > 0); // a fight begins with empty gauges, and a piece has no picture before it is shown
            TextMeshProUGUI Word(string id) => _it.GetComponentsInChildren<TextMeshProUGUI>(true).Single(t => t.name == id);
            Assert.AreEqual(FontStyles.Italic, Word("Card 1/Health").fontStyle & FontStyles.Italic);
            Assert.AreEqual(FontStyles.Normal, Word("Card 1/Skill").fontStyle & FontStyles.Italic);
            Image[] Pieces() => _it.GetComponentsInChildren<Image>().Where(i => i.sprite != null && GaugeFrame.Pieces.Contains(i.sprite.name)).ToArray();
            yield return Until(() => Pieces().Length > 0);
            var sheet = Pieces().Select(i => i.sprite.texture).Distinct().Single();
            // As when Android took it away: another picture lies there. After the return it is the old one again.
            var before = sheet.GetPixels32();
            Assert.IsTrue(before.Any(p => p.a > 0));
            var gone = new Color32[before.Length];
            sheet.SetPixels32(gone);
            sheet.Apply(false, false);
            for (var i = 0; i <= OneSheet<Color32>.Times; i++) yield return null;
            CollectionAssert.AreEqual(gone, sheet.GetPixels32(), "somebody sends it all the time, and then this says nothing about the return");
            _it.SendMessage("OnApplicationPause", true);
            _it.SendMessage("OnApplicationPause", false);
            yield return null;
            yield return null;
            CollectionAssert.AreEqual(before, sheet.GetPixels32());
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
            var end = Time.realtimeSinceStartup + 60;
            for (var i = 0; i < 3000 && !fight.IsOver && Time.realtimeSinceStartup < end;)
            {
                fight.Pass(.1f);
                if (fight.Clock.IsHeld) yield return null; // a cut-in waits for a picture
                else i++;
            }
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

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ReadyPicture() => Captures.Of("overlay-ready", () => At(OverlayPictures.Ready), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ItemTextPicture() => Captures.Of("overlay-item-text", () => At(OverlayPictures.Begun, OverlayPictures.Read), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator DragPicture() => Captures.Of("overlay-drag", () => At(OverlayPictures.Begun, OverlayPictures.Drag), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PausePicture() => Captures.Of("overlay-pause", () => At(OverlayPictures.Ready, menu: true), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ResultsPicture() => Captures.Of("overlay-results", () => At(OverlayPictures.Ended), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator DefeatPicture() => Captures.Of("overlay-defeat", () => At(OverlayPictures.Ended, loses: true), eachAnew: true);

        [TearDown]
        public void NobodyAsks() => BattleOverlayFeature.AskToContinue = null;

        /// <summary>Opens a fight and holds it at one moment. pose: what the fingers do. menu: the pause page over it.</summary>
        private IEnumerator At(Func<Overlay, bool> there, Action<Overlay>? pose = null, bool menu = false, bool loses = false)
        {
            BattleOverlayFeature.AskToContinue = (_, _) => Task.FromResult(false); // so that a defeat has its offer
            var config = GameConfigText.LoadAsync();
            yield return Until(() => config.IsCompleted);
            var before = Find();
            Assert.IsTrue(BattleScreen.Open(OverlayPictures.Order(config.Result, loses)));
            yield return Standing(before);
            _it.Frozen = true;
            OverlayPictures.Play(_overlay, there);
            if (menu)
            {
                _it.GetComponent<BattleScreen>().Pause();
                yield return Until(() => _it.Page != null);
            }
            if (pose != null) _it.gameObject.AddComponent<Finger>().Begin(_overlay, pose);
            yield return null;
        }

        /// <summary>The picture gets its size when the scene stands already, and then every finger is forgotten. So this one comes back.</summary>
        [DefaultExecutionOrder(200)]
        private sealed class Finger : MonoBehaviour
        {
            private Overlay _overlay = null!;
            private Action<Overlay> _pose = null!;
            private Sheet? _on;

            public void Begin(Overlay overlay, Action<Overlay> pose) => (_overlay, _pose) = (overlay, pose);

            private void LateUpdate()
            {
                if (ReferenceEquals(_on, _overlay.Sheet)) return;
                _on = _overlay.Sheet;
                _pose(_overlay);
            }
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
            yield return Standing(before);
        }

        private IEnumerator Standing(OverlayScreen? before)
        {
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
