using System;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
using Game.Strings;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Game.BattleView
{
    /// <summary>
    /// The Battle scene: loads a fight, lets it run and draws it. Controls and overlay (T-021) build on it: README.md beside this file.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleScreen : MonoBehaviour
    {
        private const int PicturesPerSecond = 60;

        private static FightOrder? _next;

        private SceneFrame? _frame;
        private FightOrder? _order;
        private BattleStage? _stage;
        private PlainControls? _controls;
        private Action? _whenReady;
        private bool _plain = true, _leaving;
        private int _rateBefore;
        private (float Width, float Height, float Bottom, float Top) _size;

        /// <summary>Null until it is loaded: <see cref="WhenReady"/>.</summary>
        public Fight? Fight { get; private set; }

        /// <summary>Where the field is, in units of the canvas. A new one whenever the size of the screen changes.</summary>
        public FieldLayout? Layout { get; private set; }

        /// <summary>Goes to the Battle scene. Null: a fight to look at.</summary>
        public static void Open(FightOrder? order = null)
        {
            _next = order;
            SceneManager.LoadSceneAsync(SceneNames.Battle, LoadSceneMode.Single);
        }

        /// <summary>At once, if it is loaded already. Never, if the fight cannot start.</summary>
        public void WhenReady(Action then)
        {
            if (Fight != null) then();
            else _whenReady += then;
        }

        /// <summary>For whoever brings the real ones: takes away the buttons, the box at the end, the bars over the figures and the line between two battles.</summary>
        public void HidePlainControls()
        {
            _plain = false;
            Apply();
        }

        public void Pause()
        {
            if (Fight != null && !Fight.IsOver) Fight.Clock.Set(Hold.Player, true);
        }

        public void GoOn() => Fight?.Clock.Set(Hold.Player, false);

        public void Leave()
        {
            if (Go()) SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
        }

        /// <summary>The same fight again. The test fight gets new dice.</summary>
        public void Again()
        {
            if (Go()) Open(_order);
        }

        internal async void Begin(SceneFrame frame)
        {
            try
            {
                _frame = frame;
                (_order, _next) = (_next, null);
                _rateBefore = Application.targetFrameRate;
                Application.targetFrameRate = PicturesPerSecond; // phones do 30 when nobody asks
                var texts = await GameTexts.LoadAsync();
                if (this == null) return; // the scene is gone already
                _controls = new PlainControls(texts, () => Fight?.Clock.NextSpeed(), Pause, Leave);
                frame.Menu.Add(_controls.Root);
                Apply();
                Fit(true);
                await LoadAsync(frame);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (this != null) _controls?.CannotStart();
            }
        }

        private async Task LoadAsync(SceneFrame frame)
        {
            var painting = PlainPictures.PaintAsync();
            var config = await GameConfigText.LoadAsync();
            var order = _order;
            var dice = (ulong)DateTime.UtcNow.Ticks;
            var fight = await Task.Run(() => (order ?? FightOrder.Test(config, dice)).Start(config));
            var painted = await painting;
            if (this == null) return;
            _stage = new BattleStage(frame, fight, new PlainPictures(painted));
            Fight = fight;
            Fit(true);
            Apply();
            _whenReady?.Invoke();
            _whenReady = null;
        }

        private void Update()
        {
            Fit(false);
            if (Fight == null || _stage == null || Layout == null) return;
            Fight.Pass(Time.unscaledDeltaTime);
            _stage.Draw();
            _controls?.Show(Fight, Again, GoOn);
        }

        /// <summary>A call, the home button, the app switcher. It stays paused, so nobody comes back into a fight that runs.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused) Pause();
        }

        /// <summary>On iOS a call that rings over the app takes only the focus. On a computer a click beside the window does too, so not there.</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && Application.isMobilePlatform) Pause();
        }

        private void OnDestroy()
        {
            _stage?.Dispose();
            Application.targetFrameRate = _rateBefore;
        }

        /// <summary>Asks the canvas and its SafeArea, never the screen: they are the ones that measure it.</summary>
        private void Fit(bool always)
        {
            if (_frame == null) return;
            var all = _frame.Background.rect;
            var size = (all.width, all.height, _frame.Safe.anchorMin.y * all.height, (1 - _frame.Safe.anchorMax.y) * all.height);
            if ((!always && size == _size) || !(all.width > 0) || !(all.height > 0)) return;
            _size = size;
            var rules = Fight?.Rules.Movement;
            Layout = new FieldLayout(all.width, all.height, _size.Bottom, rules?.FieldWidthMilli ?? 1, rules?.FieldDepthMilli ?? 1);
            _stage?.Fit(Layout);
            _controls?.Fit(Layout.FieldHeight - _size.Top);
        }

        private void Apply()
        {
            if (_controls != null) _controls.Root.style.display = _plain ? DisplayStyle.Flex : DisplayStyle.None;
            if (_stage != null) _stage.WithPlainSigns = _plain;
        }

        /// <summary>Once, however often somebody taps.</summary>
        private bool Go()
        {
            if (_leaving) return false;
            return _leaving = true;
        }
    }
}
