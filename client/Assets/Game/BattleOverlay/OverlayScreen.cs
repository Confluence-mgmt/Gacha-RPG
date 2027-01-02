using System;
using System.IO;
using Game.App;
using Game.BattleView;
using Game.Boot;
using Game.Comfort;
using Game.Sim;
using Game.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace Game.BattleOverlay
{
    /// <summary>The thin part that needs Unity: it brings the overlay, its picture, the fingers and the three pages together.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // after BattleScreen has let the fight pass its time
    public sealed class OverlayScreen : MonoBehaviour
    {
        internal const string SpeedFile = "battle-speed.txt";

        private SceneFrame _frame = null!;
        private BattleScreen _screen = null!;
        private KitArt? _art;
        private SheetCanvas? _canvas;
        private Touchpad? _touchpad;
        private FieldLayout? _fitted;
        private Pages _pages = null!;
        private ScreenLayout _paused = null!, _offer = null!, _results = null!;
        private KitScreen? _page;
        private FightOrder? _order;
        private bool _wantsMenu;

        /// <summary>Null until the fight is loaded.</summary>
        public Overlay? Overlay { get; private set; }

        /// <summary>The page over the fight: paused, the offer, the results. Null: none.</summary>
        public KitScreen? Page => _page;

        /// <summary>Over the field, its numbers and names, and under every control: for whoever covers the field, as a cut-in does. As large as the canvas. Null until the fight is loaded.</summary>
        public RectTransform? OverTheField { get; private set; }

        /// <summary>For captures: what pulses stands still, so two pictures show the very same moment.</summary>
        internal bool Frozen { get; set; }

        internal async void Begin(SceneFrame frame)
        {
            try
            {
                _frame = frame;
                _screen = frame.GetComponent<BattleScreen>();
                var texts = await GameTexts.LoadAsync();
                var config = await GameConfigText.LoadAsync();
                if (this == null) return; // the scene is gone already
                _screen.WhenReady(() =>
                {
                    if (this == null) return;
                    _order = _screen.Order;
                    _art = KitArt.All.Rent(Look.Plain);
                    _art.Together(GaugeFrame.Pieces);
                    var words = new FightWords(texts, config);
                    var stage = words.NameOfStage(_order?.Stage ?? FightOrder.TestStage);
                    var overlay = new Overlay(_screen.Fight!, words, Read("fight", words), _art.Look, (text, role) => _art.Width(text, _art.Look.Role(role)), stage, _order?.Player ?? 0, BattleOverlayFeature.TallyOf?.Invoke(_screen.Fight!));
                    (_paused, _offer, _results) = (Read("paused", words), Read("offer", words), Read("results", words));
                    new FightCues(overlay.Fight, words, _order).Begin(overlay.Hands, overlay.Balls);
                    overlay.Keep(new SavedSpeed(Path.Combine(PhoneFolder.Path, SpeedFile), text => Debug.LogWarning("BattleOverlay: " + text)));
                    var isTest = _order == null;
                    _pages = new Pages(overlay, stage, isTest ? (int?)null : config.Combat.Battle.ContinueCostCrystals);
                    overlay.End.MayContinue = overlay.Hands.IsSolo && (isTest || BattleOverlayFeature.AskToContinue != null);
                    overlay.End.Changed += OnPhase;
                    overlay.MenuAsked += OnMenu;
                    Overlay = overlay;
                    _screen.HidePlainControls();
                    GameComfort.Settings.Changed += Comfort;
                    Comfort();
                    overlay.Gestures.IsSecondTap = () => _screen.IsSecondTap;
                    // Now and not with the next picture: the card in front goes right after this, and the first finger finds somebody who listens (T-270).
                    if (_screen.Layout is { } field) Fit(field);
                });
            }
            catch (Exception e) { Debug.LogException(e, this); } // the plain controls stay, so nobody is locked in
        }

        private void Update()
        {
            if (Overlay == null || _screen.Layout is not { } field) return;
            if (!ReferenceEquals(field, _fitted)) Fit(field);
            _art!.Pass();
            Overlay.Draw(Frozen ? 0 : GameTime.Delta);
            _canvas!.Paint();
            if (_page != null && Overlay.End.Phase is EndPhase.Fighting or EndPhase.Results) _pages.Pass(Frozen ? Pages.RunSeconds : GameTime.Delta, _page.Change);
            // Stopped by a call or by the button: the page says so either way.
            if (_page == null && Overlay.End.Phase == EndPhase.Fighting && (_wantsMenu || (Overlay.Fight.Clock.Holds & Hold.Player) != 0)) OpenPaused();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Overlay?.Gestures.CancelAll();
            else _art?.Returned();
        }

        private void OnDestroy()
        {
            GameComfort.Settings.Changed -= Comfort;
            Overlay?.Stop();
            _canvas?.Dispose();
            if (_art != null) KitArt.All.Return(Look.Plain); // the pictures go only after everything that shows them
        }

        private void Comfort() => (Overlay!.Calm, Overlay.IsStill) = (GameComfort.Settings.ReducedFlashes ? .25f : 1, GameComfort.Settings.ReducedShake);

        private void Fit(FieldLayout field)
        {
            _fitted = field;
            var all = _frame.Background.rect;
            var safe = _frame.Safe;
            Overlay!.Fit(new Glass(all.width, all.height, (1 - safe.anchorMax.y) * all.height, safe.anchorMin.y * all.height), field);
            // It outlives the canvas that is made anew.
            var over = OverTheField != null ? OverTheField : OverTheField = new GameObject("Over the field", typeof(RectTransform)).GetComponent<RectTransform>();
            over.SetParent(safe, false);
            _canvas?.Dispose();
            _canvas = new SheetCanvas(Overlay.Sheet, safe, (RectTransform)safe.parent, _art!);
            over.SetParent(_canvas.Root, false);
            over.SetSiblingIndex(1); // the first layer is what lies over the figures
            (over.anchorMin, over.anchorMax, over.offsetMin, over.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var pad = _canvas.Root.gameObject;
            pad.AddComponent<Image>().color = Color.clear;
            _touchpad = pad.AddComponent<Touchpad>();
            (_touchpad.From, _touchpad.Overlay) = (_canvas.Root, Overlay);
            _canvas.Root.SetAsFirstSibling(); // under a page that is open
        }

        private void OnMenu()
        {
            _wantsMenu = true;
            if (Overlay!.Hands.IsSolo) _screen.Pause(); // together the fight goes on behind the page
        }

        private void OpenPaused()
        {
            _wantsMenu = false;
            Overlay!.Gestures.CancelAll();
            var page = Open(_pages.Paused(_paused), Way.PopUp);
            page.Tapped += id =>
            {
                if (_pages.Tapped(id, page.Change)) return;
                if (id == Pages.Leave) _screen.Leave();
                else if (id == Pages.GoOn)
                {
                    // Not before the page is gone: until then it still stands for the pause.
                    page.Closed += () =>
                    {
                        if (_page == page) _page = null;
                        _screen.GoOn();
                    };
                    page.Close();
                }
            };
        }

        private void OnPhase(EndPhase phase)
        {
            var elsewhere = _order != null && phase != EndPhase.Fighting && BattleOverlayFeature.Ended?.Invoke(_order, Overlay!, phase) == true;
            if (phase == EndPhase.Standing || phase == EndPhase.Fighting) Shut();
            else if (phase == EndPhase.Offer || phase == EndPhase.Asking)
            {
                if (_page == null)
                {
                    var offer = Open(_pages.Offer(_offer), Way.PopUp);
                    offer.Tapped += id =>
                    {
                        if (id == Pages.StandUp && Overlay!.End.Ask()) AskToGoOn();
                        else if (id == Pages.GiveUp) Overlay!.End.GiveUp();
                    };
                }
                else _pages.ShowOffer(_page.Change);
            }
            else if (phase == EndPhase.Results)
            {
                Shut();
                if (elsewhere)
                {
                    _screen.Leave();
                    return;
                }
                var page = Open(_pages.Results(_results));
                page.Tapped += id =>
                {
                    if (_pages.Tapped(id, page.Change)) return;
                    if (id == Pages.Again) _screen.Again();
                    else if (id == Pages.Leave) _screen.Leave();
                };
            }
        }

        /// <summary>The fight goes on only after a yes (law 1). Without a net there is no answer, and the player may try again with the same id.</summary>
        private async void AskToGoOn()
        {
            var (id, number, may) = (Overlay!.End.RequestId, Overlay.End.Try, (bool?)null);
            try { may = _order == null || (BattleOverlayFeature.AskToContinue is { } ask && await ask(_order, id)); }
            catch (Exception e) { Debug.LogException(e, this); }
            if (this == null) return;
            if (Overlay.End.Answered(id, number, may)) Overlay.Fight.Press(BattleInput.Continue(0, Overlay.Mine[0].Unit.Setup.PlayerSlot));
        }

        private KitScreen Open(ScreenLayout page, Way way = Way.Page) => _page = KitScreen.Open(_frame, page, KitSystem.Battle, way);

        private void Shut()
        {
            if (_page != null) _page.Close();
            _page = null;
        }

        private static ScreenLayout Read(string name, FightWords words) =>
            ScreenLayout.Parse(Resources.Load<TextAsset>("BattleOverlay/" + name + ".layout").text, words.Say);
    }
}
