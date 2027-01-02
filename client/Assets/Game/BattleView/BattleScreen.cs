using System;
using System.Threading.Tasks;
using Game.App;
using Game.Boot;
using Game.Strings;
using Game.UiKit;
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
        private static readonly FightDoor Door = new FightDoor();
        private static AsyncOperation? _loading;

        private readonly FightSession _session = new FightSession();

        private SceneFrame? _frame;
        private FightOrder? _order;
        private BattleStage? _stage;
        private PlainControls? _controls;
        private KitScreen? _card;
        private Func<float, System.Collections.Generic.IEnumerable<Game.UiKit.Element>>? _moves;
        private float _cardSince;
        private readonly SecondTap _second = new SecondTap();
        private Action? _whenReady;
        private bool _plain = true, _plainHits = true, _leaving;
        private (float Width, float Height, float Bottom, float Top) _size;

        /// <summary>Null until it is loaded: <see cref="WhenReady"/>.</summary>
        public Fight? Fight => _session.Fight;

        /// <summary>Where the field is, in units of the canvas. A new one whenever the size of the screen changes.</summary>
        public FieldLayout? Layout { get; private set; }

        /// <summary>What was asked for. Null: the test fight.</summary>
        public FightOrder? Order => _order;

        /// <summary>Goes to the Battle scene. False: a fight is loading already, and this one is ignored.</summary>
        public static bool Open(FightOrder order) => Load(order ?? throw new ArgumentNullException(nameof(order)));

#if UNITY_EDITOR || GAME_TEST_BUILD
        /// <summary>The same with a fight to look at: FightOrder.Test. Only the editor and a test build know it.</summary>
        public static bool OpenTest() => Load(null);
#endif

        /// <summary>A tap that comes now only repeats the one that let the card go. For whoever brings the real controls: it spends nothing.</summary>
        public bool IsSecondTap => _second.IsOn;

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

        /// <summary>For whoever draws the hits himself.</summary>
        public void HidePlainHits()
        {
            _plainHits = false;
            Apply();
        }

        /// <summary>He can no longer: a fight without any sign of a hit would be worse.</summary>
        public void ShowPlainHits()
        {
            _plainHits = true;
            Apply();
        }

        /// <summary>He draws none, or he gave up.</summary>
        public bool HasPlainHits => _plainHits;

        /// <summary>Everything in the field but the controls below it: to shake it, and to draw in it. A unit is 100 of the canvas, zero is the middle of the screen. Null until the fight is loaded.</summary>
        public Transform? Field => _stage?.Root;

        /// <summary>What this one is drawn under, by his place in Fight.Figures: for whoever lays something over his picture. Null until the fight is loaded.</summary>
        public Transform? HolderOf(int figure) => _stage?.HolderOf(figure);

        /// <summary>Also while it loads. A fight that the server runs goes on whatever a phone does, also through a call.</summary>
        public void Pause()
        {
            if (_order?.Together == null) _session.Pause();
        }

        public void GoOn() => _session.GoOn();

        public void Leave()
        {
            if (Go()) SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
        }

        /// <summary>The same fight again. The test fight gets new dice.</summary>
        public void Again()
        {
            if (Go()) Load(_order);
        }

        internal async void Begin(SceneFrame frame)
        {
            try
            {
                _frame = frame;
                var asked = Door.TryTake(out _order);
                var texts = await GameTexts.LoadAsync();
                if (this == null) return; // the scene is gone already
                _controls = new PlainControls(texts, () => Fight?.Clock.NextSpeed(), Pause, GoOn, Again, Leave);
                frame.Menu.Add(_controls.Root);
                Apply();
                Fit(true);
                if (asked) await LoadAsync(frame, texts);
                else _controls.CannotStart(); // never a fight that nobody chose
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (this == null) return;
                TakeTheCard();
                _controls?.CannotStart();
            }
        }

        private async Task LoadAsync(SceneFrame frame, StringTable texts)
        {
            var painting = PlainPictures.PaintAsync();
            var config = await GameConfigText.LoadAsync();
            if (this == null) return;
            var order = _order;
            var stage = order?.Stage ?? FightOrder.TestStage;
            _card = KitScreen.Open(frame, StageCard.Make(config, texts, stage, 0), KitSystem.Battle, Way.Fade);
            (_moves, _cardSince) = (seconds => StageCard.All(config, texts, stage, seconds, StageCard.Still()), 0);
            var tapped = new TaskCompletionSource<bool>();
            _card.Tapped += _ =>
            {
                _second.Tapped();
                tapped.TrySetResult(true);
            };
            Apply();
            // As long as somebody reads it, or until he taps.
            var read = Task.WhenAny(GameTime.Wait(StageCard.SecondsFor(order)), tapped.Task);
#if UNITY_EDITOR || GAME_TEST_BUILD
            order ??= FightOrder.Test(config, (ulong)DateTime.UtcNow.Ticks);
#endif
            var fight = await Task.Run(() => order!.Start(config));
            var painted = await painting;
            await read;
            if (this == null) return;
            _stage = new BattleStage(frame, fight, new PlainPictures(painted), Place.Of(config, stage), EnemyFigures.HasCaptain(config, stage));
            _session.Bring(fight);
            Fit(true);
            Apply();
            _whenReady?.Invoke();
            _whenReady = null;
            // This picture has had its Update, so the next one is the first that would draw the stage. Undrawn, its dark for the way to the next battle is a white sheet over the whole field,
            // and the card in front of it already fades: a pale grey flash at the start of every fight (T-264). After whoever waited: they hide the plain bars and bring the bodies.
            if (Layout != null) _stage.Draw(); // without a size there is nothing to draw it in
            TakeTheCard(); // in the same picture, and only now: the overlay wears the same look, so it is not made twice
        }

        private void TakeTheCard()
        {
            // Softly, over the field that stands behind it now, and the first finger belongs to that field already (T-270). It takes itself away.
            if (_card != null)
            {
                _card.Close(letsThrough: true);
                _second.Goes();
            }
            _card = null;
            Apply();
        }

        private void Update()
        {
            _second.Pass(GameTime.Delta);
            Fit(false);
            if (_card != null && _card.Ready && _moves != null)
            {
                _cardSince += GameTime.Delta;
                foreach (var e in _moves(_cardSince)) _card.Change(e.Id, now => (now.Numbers, now.Text, now.Count) = (e.Numbers, e.Text, e.Count));
            }
            if (Fight == null || _stage == null || Layout == null) return;
            Fight.Pass(GameTime.Delta);
            _stage.Draw();
            _controls?.Show(Fight);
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

        private void OnDestroy() => _stage?.Dispose();

        private static bool Load(FightOrder? order)
        {
            if (!Door.TryOpen(order)) return false;
            _loading = SceneManager.LoadSceneAsync(SceneNames.Battle, LoadSceneMode.Single);
            return true;
        }

        /// <summary>Another scene started. If the Battle scene came and went before its start, nobody took the fight.</summary>
        internal static void AnotherScene()
        {
            if (_loading == null || _loading.isDone) Door.Close();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Door.Close();
            _loading = null;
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
            Fight?.Gate.Fit(Layout);
            _controls?.Fit(Layout.FieldHeight - _size.Top);
        }

        private void Apply()
        {
            if (_controls != null) _controls.Root.style.display = _plain && _card == null ? DisplayStyle.Flex : DisplayStyle.None;
            if (_stage != null) (_stage.WithPlainSigns, _stage.WithPlainHits) = (_plain, _plainHits);
        }

        /// <summary>Once, however often somebody taps.</summary>
        private bool Go()
        {
            if (_leaving) return false;
            return _leaving = true;
        }
    }
}
