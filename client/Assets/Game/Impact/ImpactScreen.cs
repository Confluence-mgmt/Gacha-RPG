using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Boot;
using Game.Comfort;
using Game.Effects;
using Game.FramePlayer;
using Game.Motion;
using Game.UiKit;
using UnityEngine;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>The thin part that needs Unity: it puts what <see cref="ImpactShow"/> says on the glass and into the speaker.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)] // after BattleScreen has drawn the figures, before the overlay
    public sealed class ImpactScreen : MonoBehaviour
    {
        private SceneFrame _frame = null!;
        private BattleScreen _screen = null!;
        private OverlayScreen? _overlay;
        private Overlay? _tapped;
        private KitArt? _art;
        private FightWords _words = null!;
        private static readonly ActionSlot[] Levels = { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts };
        private string[][] _names = null!; // of each figure, in the order of Levels
        private Dictionary<string, Color> _colors = null!;
        private ImpactPictures? _pictures;
        private ShowcasePictures? _paintings;
        private FieldPainter? _field;
        private EffectPainter? _effects;
        private StruckPainter? _struck;
        private MotionScreen? _motion;
        private bool _hasSheets;
        private CutInPainter? _cutIn;
        private Speaker? _speaker;
        private FieldLayout? _fitted;
        private Beside _beside = null!;
        private Action _step = null!; // kept, for each picture would make a new one

        /// <summary>Null until the fight is loaded.</summary>
        internal ImpactShow? Show { get; private set; }

        /// <summary>For captures: no time passes, so two pictures show the very same moment.</summary>
        internal bool Frozen { get; set; }

        internal FightWords Words => _words;

        /// <summary>What the band says for this figure, in the order Arts, trueArts, superArts.</summary>
        internal string[] NamesOf(int figure) => _names[figure];

        /// <summary>For the test of a start that fails.</summary>
        internal static Action? Making { get; set; }

        /// <summary>For the test of one that fails in the middle of a fight.</summary>
        internal Action? Stepping { get; set; }

        private static Task<(byte[][] Pictures, float[][] Waves, byte[] Atlas)>? _made;

        /// <summary>
        /// The shapes and the sounds, worked out beside the main thread. They are the same in every fight and take a second of a processor, so they are made for the first one and kept, a few MB.
        /// Nobody writes into them.
        /// </summary>
        internal static Task<(byte[][] Pictures, float[][] Waves, byte[] Atlas)> MakeAsync() =>
            _made == null || _made.IsFaulted ? _made = Task.Run(() => (ImpactPictures.PaintAll(), Speaker.MakeAll(), EffectAtlas.Paint())) : _made;

        internal async void Begin(SceneFrame frame)
        {
            try
            {
                _frame = frame;
                _screen = frame.GetComponent<BattleScreen>();
                _step = Step;
                _beside = new Beside(Say, StopShow, DropPainters, DropPictures, PlainAgain);
                var making = MakeAsync();
                var texts = await GameTexts.LoadAsync();
                var config = await GameConfigText.LoadAsync();
                var made = await making;
                if (this == null || config.Impact is not { } rules) return; // the scene is gone already, or the plain hits stay
                _screen.WhenReady(() =>
                {
                    // BattleScreen calls this in the middle of its own start, and the overlay after it: nothing may come out of here.
                    if (this != null) _beside.Try(Make);
                });

                void Make()
                {
                    _art = KitArt.All.Rent(Look.Plain);
                    _words = new FightWords(texts, config);
                    _pictures = new ImpactPictures(made.Pictures);
                    var fight = _screen.Fight!;
                    var effects = new EffectShow(fight, new EffectBook(fight, id => BattleLooks.Art == null ? null : UnitLibrary.Load(id)?.Figure, EffectPainter.StandIn, text => Debug.LogWarning("Effects: " + text, this)));
                    Show = new ImpactShow(fight, rules, config.Combat.CutIn, ImpactFeature.CutIns, _screen.Order?.Player ?? 0, effects);
                    _paintings = new ShowcasePictures(fight, _screen.Order?.Player ?? 0, Show, text => Debug.LogWarning("Impact: " + text, this));
                    // One list for each figure: its three abilities. An enemy has no cut-in.
                    _names = fight.Figures.Select(f => f.IsEnemy ? new[] { "", "", "" } : Levels.Select(level => CutInNames.Of(f, level, config, texts)).ToArray()).ToArray();
                    _colors = ImpactRows.Tints.ToDictionary(tint => tint, _art.Color);
                    _field = new FieldPainter(_screen.Field!, _pictures, _colors, Show.Field);
                    _effects = new EffectPainter(_screen.Field!, made.Atlas, element => _art.Color(ImpactRows.TintOf(element)), effects);
                    _struck = new StruckPainter(_screen, _pictures);
                    _speaker = new Speaker(frame, made.Waves);
                    Making?.Invoke();
                    _screen.HidePlainHits();
                }
            }
            catch (Exception e) { Say(e); } // the fight goes on without it
        }

        private void Update()
        {
            if (Show != null && _screen.Layout != null) _beside.Try(_step);
        }

        private void Step()
        {
            var (show, layout) = (Show!, _screen.Layout!);
            if (!ReferenceEquals(layout, _fitted)) show.Fit(_fitted = layout);
            FindSheets(show);
            (show.ReducedFlashes, show.ReducedShake) = (GameComfort.Settings.ReducedFlashes, GameComfort.Settings.ReducedShake);
            show.Draw(Frozen ? 0 : Time.unscaledDeltaTime);
            _field!.Paint(show, layout);
            _effects!.Paint(layout);
            _struck!.Paint(show, layout);
            _speaker!.Play(show, GameComfort.Settings.EffectsVolume / (float)ComfortSettings.LoudestVolume);
            Stepping?.Invoke();
            if (_cutIn == null)
            {
                if (_overlay == null) _overlay = _frame.GetComponent<OverlayScreen>();
                if (_overlay == null || _overlay.OverTheField == null) return;
                if (_overlay.Overlay is { } overlay)
                {
                    overlay.FieldTapped += EndCutIn;
                    overlay.Hands.Called += Swiped;
                    overlay.Hands.Dropped += Dropped;
                    _tapped = overlay;
                }
                _cutIn = new CutInPainter(_overlay.OverTheField, _pictures!, _paintings!.Of, _art!, _colors, _names.SelectMany(n => n), _words.Arts, show.Over);
            }
            var cutIn = show.CutIn;
            _cutIn.Paint(show.Over, show.CutInBottom, show.Name, show.LevelWord, cutIn.IsOn ? (_names[cutIn.Unit][cutIn.Level - ActionSlot.Arts], _words.Arts[cutIn.Level - ActionSlot.Arts]) : ((string, string)?)null);
        }

        /// <summary>A finger on a card, in the moment when it counts. The units of this player are the first ones of the fight, or those with his number.</summary>
        private void Swiped(int column, Game.Sim.ActionSlot level, bool isSoon) => Show?.Swipe(_tapped!.Hands.UnitOf(column), level, isSoon);
        private void Dropped(int column) => Show?.Drop(_tapped!.Hands.UnitOf(column));

        /// <summary>A finger on the field.</summary>
        private void EndCutIn() => Show?.EndCutIn();

        /// <summary>The score sheets are read beside the fight, and may be there later than this. Nobody has drawings: they never come.</summary>
        private void FindSheets(ImpactShow show)
        {
            if (_hasSheets) return;
            if (_motion == null) _motion = _frame.GetComponent<MotionScreen>();
            if (_motion == null || _motion.Show is not { } sheets || _motion.Bodies is not { } bodies) return;
            show.Follow(sheets, bodies);
            _hasSheets = true;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && Show != null) Show.Seen.Save();
        }

        private void OnDestroy() => _beside?.End();

        // Taken back one after the other, also when only half of it is there.

        private void StopShow()
        {
            var show = Show;
            Show = null;
            show?.Stop(); // it lets go of the clock
            show?.Seen.Save();
        }

        /// <summary>What shows a picture goes before the picture.</summary>
        private void DropPainters()
        {
            _field?.Dispose();
            _effects?.Dispose();
            _struck?.Dispose();
            if (_tapped != null)
            {
                _tapped.FieldTapped -= EndCutIn;
                _tapped.Hands.Called -= Swiped;
                _tapped.Hands.Dropped -= Dropped;
            }
            _tapped = null;
            _cutIn?.Dispose();
            _speaker?.Dispose();
            (_field, _effects, _struck, _cutIn, _speaker) = (null, null, null, null, null);
        }

        private void DropPictures()
        {
            _pictures?.Dispose();
            _paintings?.Dispose();
            if (_art != null) KitArt.All.Return(Look.Plain);
            (_pictures, _paintings, _art) = (null, null, null);
        }

        private void PlainAgain()
        {
            if (_screen != null) _screen.ShowPlainHits();
        }

        private void Say(Exception e) => Debug.LogException(e, this);
    }
}
