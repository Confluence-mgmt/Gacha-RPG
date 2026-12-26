using System;
using System.Threading.Tasks;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Boot;
using Game.Comfort;
using Game.UiKit;
using UnityEngine;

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
        private KitArt? _art;
        private FightWords _words = null!;
        private ImpactPictures? _pictures;
        private FieldPainter? _field;
        private CutInPainter? _cutIn;
        private Speaker? _speaker;
        private FieldLayout? _fitted;

        /// <summary>Null until the fight is loaded.</summary>
        internal ImpactShow? Show { get; private set; }

        /// <summary>For captures: no time passes, so two pictures show the very same moment.</summary>
        internal bool Frozen { get; set; }

        internal async void Begin(SceneFrame frame)
        {
            try
            {
                _frame = frame;
                _screen = frame.GetComponent<BattleScreen>();
                var making = Task.Run(() => (Pictures: ImpactPictures.PaintAll(), Waves: Speaker.MakeAll()));
                var texts = await GameTexts.LoadAsync();
                var config = await GameConfigText.LoadAsync();
                var made = await making;
                if (this == null || config.Impact == null) return; // the scene is gone already, or the plain hits stay
                _screen.WhenReady(() =>
                {
                    if (this == null) return;
                    _art = KitArt.All.Rent(Look.Plain);
                    _words = new FightWords(texts, config);
                    _pictures = new ImpactPictures(made.Pictures);
                    Show = new ImpactShow(_screen.Fight!, config.Impact, config.Combat.CutIn, ImpactFeature.CutIns);
                    _field = new FieldPainter(_screen.Field!, _pictures, _art, Show.Field);
                    _speaker = new Speaker(frame, made.Waves);
                    _screen.HidePlainHits();
                });
            }
            catch (Exception e) { Debug.LogException(e, this); } // the fight goes on without it
        }

        private void Update()
        {
            if (Show == null || _screen.Layout is not { } layout) return;
            if (!ReferenceEquals(layout, _fitted)) Show.Fit(_fitted = layout);
            (Show.ReducedFlashes, Show.ReducedShake) = (GameComfort.Settings.ReducedFlashes, GameComfort.Settings.ReducedShake);
            Show.Draw(Frozen ? 0 : Time.unscaledDeltaTime);
            _field!.Paint(Show, layout);
            _speaker!.Play(Show, GameComfort.Settings.EffectsVolume / (float)ComfortSettings.LoudestVolume);
            if (_cutIn == null)
            {
                if (_overlay == null) _overlay = _frame.GetComponent<OverlayScreen>();
                if (_overlay == null || _overlay.OverTheField == null) return;
                _cutIn = new CutInPainter(_overlay.OverTheField, _pictures!, _art!, _words, _screen.Fight!, Show.Over);
            }
            _cutIn.Paint(Show);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && Show != null) Show.Seen.Save();
        }

        private void OnDestroy()
        {
            if (Show != null)
            {
                Show.Stop();
                Show.Seen.Save();
            }
            _field?.Dispose(); // what shows a picture goes before the picture
            _cutIn?.Dispose();
            _speaker?.Dispose();
            _pictures?.Dispose();
            if (_art != null) KitArt.All.Return(Look.Plain);
        }
    }
}
