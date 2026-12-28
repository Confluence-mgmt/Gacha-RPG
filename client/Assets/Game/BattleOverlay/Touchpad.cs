using Game.UiKit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace Game.BattleOverlay
{
    /// <summary>One clear picture over the whole glass that catches every finger and tells the gestures. The parts themselves catch none.</summary>
    [DisallowMultipleComponent]
    internal sealed class Touchpad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        /// <summary>Its top left corner is our zero.</summary>
        public RectTransform From { get; set; } = null!;
        public Overlay Overlay { get; set; } = null!;

        public void OnPointerDown(PointerEventData data)
        {
            var at = At(data);
            Overlay.Gestures.Down(data.pointerId, at.x, at.y);
            Overlay.TapAnywhere(at.x, at.y);
        }

        public void OnPointerUp(PointerEventData data)
        {
            var at = At(data);
            if (IsTakenAway(data)) Overlay.Gestures.Cancel(data.pointerId);
            else Overlay.Gestures.Up(data.pointerId, at.x, at.y);
        }

        /// <summary>
        /// A call, or a gesture of the phone itself, cancels a touch. The input system tells that as a finger that went up, with a click even
        /// (TouchPressControl reads Canceled as not pressed, InputSystemUIInputModule.ProcessPointerButton): the touch itself still knows.
        /// </summary>
        private static bool IsTakenAway(PointerEventData data)
        {
            if (!(data is ExtendedPointerEventData { pointerType: UIPointerType.Touch } finger) || !(finger.device is Touchscreen screen)) return false;
            foreach (var touch in screen.touches)
                if (touch.touchId.ReadValue() == finger.touchId) return touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled;
            return false;
        }

        /// <summary>From the first unit on: the gestures know themselves how far a finger may slip.</summary>
        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnDrag(PointerEventData data)
        {
            var at = At(data);
            Overlay.Gestures.Move(data.pointerId, at.x, at.y);
        }

        private Vector2 At(PointerEventData data)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(From, data.position, data.pressEventCamera, out var at);
            return new Vector2(at.x, -at.y);
        }
    }
}
