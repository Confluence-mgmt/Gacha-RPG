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
        private bool _isOpening;
        private FirstFightHints? _hints;
        private (int, bool) _hinted;
        private StringTable? _words;
        private KitScreen? _screen;
        private Sheet? _faces;
        private (Lesson, bool, bool, bool) _shown;

        /// <summary>Null: another fight, or not loaded yet.</summary>
        public OpeningLessons? Lessons { get; private set; }

        internal async void Begin(SceneFrame frame)
        {
            try
            {
                _frame = frame;
                _overlay = frame.GetComponent<OverlayScreen>();
                var order = frame.GetComponent<BattleScreen>().Order;
                _isOpening = Opening.Now is { } now && ReferenceEquals(order, now.Order);
                if (!_isOpening)
                {
                    var rules = order == null ? null : (await GameConfigText.LoadAsync()).Story?.FirstSession;
                    if (rules == null || !FirstFightHints.IsFor(order!, SessionPlaces.Memory.Mine(), rules.FirstStages.Concat(rules.LaterStages)))
                    {
                        if (this != null) enabled = false;
                        return;
                    }
                }
                _words = await Words.LoadAsync();
            }
            catch (Exception e) { Debug.LogException(e, this); } // the fight goes on without lessons
        }

        private void Update()
        {
            if (_words == null || _overlay == null || !(_overlay.Overlay is { Sheet: { } sheet } overlay)) return;
            if (!_isOpening)
            {
                Hint(overlay);
                return;
            }
            Lessons ??= new OpeningLessons(overlay, Opening.Now!.Value.File, _words) { Still = GameComfort.Settings.ReducedShake };
            if (!ReferenceEquals(sheet, _faces))
            {
                _faces = sheet; // another one after the glass changed
            }
            Lessons.Pass(GameTime.Delta);
            var now = Lessons.Shown;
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

        /// <summary>The same light in the next three fights, for whoever does not know what to do.</summary>
        private void Hint(Overlay overlay)
        {
            _hints ??= new FirstFightHints(overlay, _words!) { Still = GameComfort.Settings.ReducedShake };
            _hints.Pass(GameTime.Delta);
            var layout = _hints.Layout();
            if (layout == null || _screen == null || _hints.Shown != _hinted)
            {
                if (_screen != null) Destroy(_screen.gameObject);
                _screen = layout == null ? null : KitScreen.Open(_frame, layout, KitSystem.Battle, Way.PopUp);
                _hinted = _hints.Shown;
                return;
            }
            if (!_screen.Ready) return;
            foreach (var light in _hints.Lights()) _screen.Change(light.Id, e => (e.Numbers, e.Tint) = (light.Numbers, light.Tint));
        }
    }
}
