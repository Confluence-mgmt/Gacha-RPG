using System;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Comfort;
using Game.Strings;
using Game.UiKit;
using UnityEngine;

namespace Game.FirstSession
{
    /// <summary>The thin part that needs Unity: it gives the lessons of the first fight their time and shows what they say. In every other fight it does nothing.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)] // after the overlay has drawn the fight
    public sealed class CoachScreen : MonoBehaviour
    {
        private SceneFrame _frame = null!;
        private OverlayScreen _overlay = null!;
        private StringTable? _words;
        private KitScreen? _screen;
        private Sheet? _faces;
        private (Lesson, bool) _shown;

        /// <summary>Null: another fight, or not loaded yet.</summary>
        public OpeningLessons? Lessons { get; private set; }

        internal async void Begin(SceneFrame frame)
        {
            try
            {
                _frame = frame;
                _overlay = frame.GetComponent<OverlayScreen>();
                if (!(Opening.Now is { } now) || !ReferenceEquals(frame.GetComponent<BattleScreen>().Order, now.Order))
                {
                    enabled = false;
                    return;
                }
                _words = await Words.LoadAsync();
            }
            catch (Exception e) { Debug.LogException(e, this); } // the fight goes on without lessons
        }

        private void Update()
        {
            if (_words == null || _overlay == null || !(_overlay.Overlay is { Sheet: { } sheet } overlay)) return;
            Lessons ??= new OpeningLessons(overlay, Opening.Now!.Value.File, _words) { Still = GameComfort.Settings.ReducedShake };
            if (!ReferenceEquals(sheet, _faces))
            {
                _faces = sheet; // another one after the glass changed
                Lessons.Faces();
            }
            Lessons.Pass(Time.unscaledDeltaTime);
            var now = (Lessons.Now, Lessons.Waits);
            var layout = Lessons.Layout();
            if (layout == null || _screen == null || now != _shown)
            {
                if (_screen != null) Destroy(_screen.gameObject);
                _screen = layout == null ? null : KitScreen.Open(_frame, layout, KitSystem.Battle, Way.PopUp);
                _shown = now;
                return;
            }
            if (!Lessons.Waits || !_screen.Ready) return;
            foreach (var light in Lessons.Lights()) _screen.Change(light.Id, e => (e.Numbers, e.Tint) = (light.Numbers, light.Tint));
        }
    }
}
