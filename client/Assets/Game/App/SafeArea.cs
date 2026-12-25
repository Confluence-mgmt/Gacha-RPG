using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.App
{
    /// <summary>
    /// Keeps its content clear of the notch and the home bar. The only one in the game: use it, never measure the screen
    /// yourself. On a RectTransform it moves the anchors, on a UIDocument it sets the space around the root.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SafeArea : MonoBehaviour
    {
        private Rect _area = new Rect(-1, -1, -1, -1);
        private Vector2Int _screen;

        /// <summary>Tests put another phone here. Null: the real one.</summary>
        public static Func<(Rect Area, Vector2Int Screen)>? Phone { get; set; }

        private void OnEnable() => Refresh(true);

        private void Update() => Refresh(false);

        public void Refresh(bool always)
        {
            var (area, screen) = Phone?.Invoke() ?? (Screen.safeArea, new Vector2Int(Screen.width, Screen.height));
            if (!always && area == _area && screen == _screen) return;
            _area = area;
            _screen = screen;
            var share = SafeAreaMath.Share(area.x, area.y, area.width, area.height, screen.x, screen.y);
            if (transform is RectTransform rect) Apply(rect, share);
            if (TryGetComponent<UIDocument>(out var document) && document.rootVisualElement != null) Apply(document.rootVisualElement, share);
        }

        private static void Apply(RectTransform rect, ScreenShare share)
        {
            rect.anchorMin = new Vector2(share.Left, share.Bottom);
            rect.anchorMax = new Vector2(share.Right, share.Top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Apply(VisualElement root, ScreenShare share)
        {
            // Positions, not padding: a percentage of padding is always taken from the width.
            root.style.position = Position.Absolute;
            root.style.left = Length.Percent(share.Left * 100);
            root.style.bottom = Length.Percent(share.Bottom * 100);
            root.style.right = Length.Percent((1 - share.Right) * 100);
            root.style.top = Length.Percent((1 - share.Top) * 100);
        }
    }
}
