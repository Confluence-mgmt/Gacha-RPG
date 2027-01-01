using System;
using System.Linq;
using System.Threading.Tasks;
using Game.BattleView;
using Game.Config;
using Game.Strings;
using Game.UiKit;
using UnityEngine;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact
{
    /// <summary>
    /// The cut-ins of one hero on any page, without a fight (for the banner, T-220): make it, <see cref="Play"/>, and <see cref="Step"/> once for each picture. What it shows and when:
    /// <see cref="CutInReel"/>. It does not sound, and it takes no finger.
    /// </summary>
    public sealed class CutInStage : IDisposable
    {
        private static readonly ActionSlot[] Levels = { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts };

        private readonly ImpactPictures _pictures;
        private readonly ShowcasePictures _paintings = new ShowcasePictures();
        private readonly CutInPainter _painter;
        private readonly CutInReel[] _reels;
        private readonly string[] _names, _levels;
        private readonly float _foot;
        private CutInReel? _now;
        private float _ms;

        private CutInStage(RectTransform over, byte[][] painted, string unit, GameConfig config, StringTable texts, KitArt art, FieldLayout layout)
        {
            var hero = config.Tables.UnitTable.All.First(u => u.Id == unit);
            _pictures = new ImpactPictures(painted);
            var book = _paintings.Load(unit, text => Debug.LogWarning("Impact: " + text));
            _reels = Levels.Select(level => new CutInReel(book, (Element)Enum.Parse(typeof(Element), hero.Element.ToString()), level, config.Impact!, config.Combat.CutIn, layout)).ToArray();
            _names = new[] { hero.Arts, hero.TrueArts, hero.SuperArts }.Select((skill, i) => CutInNames.Of(skill, Levels[i], texts)).ToArray();
            _levels = Levels.Select(level => CutInNames.OfStep(level, texts)).ToArray();
            _foot = layout.FieldHeight;
            _painter = new CutInPainter(over, _pictures, _paintings.Of, art, ImpactRows.Tints.ToDictionary(tint => tint, art.Color), _names, _levels, _reels[0].Over);
        }

        /// <param name="over">It is filled from its upper edge, as wide as it is. Nothing is shown below the field of the layout.</param>
        /// <returns>Null: the config has no cut-ins, or the page has gone meanwhile.</returns>
        public static async Task<CutInStage?> MakeAsync(RectTransform over, string unit, GameConfig config, StringTable texts, KitArt art, FieldLayout layout)
        {
            var made = await ImpactScreen.MakeAsync();
            return over == null || config.Impact == null ? null : new CutInStage(over, made.Pictures, unit, config, texts, art, layout);
        }

        public bool IsPlaying => _now != null;

        /// <summary>From its first picture on, whatever runs. Leave CutInReel.RestMs between two of them.</summary>
        public void Play(ActionSlot level) => (_now, _ms) = (_reels[Array.IndexOf(Levels, level)], 0);

        /// <param name="seconds">Since the last picture, on a real clock.</param>
        /// <param name="isCalm">The player wants fewer flashes.</param>
        public void Step(float seconds, bool isCalm = false)
        {
            if (_now == null) return;
            _ms += seconds * 1000;
            _now.At(_ms, isCalm);
            var at = (int)(_now.Level - ActionSlot.Arts);
            _painter.Paint(_now.Over, _foot, _now.Name, _now.LevelWord, (_names[at], _levels[at]));
            if (_ms >= _now.LengthMs) _now = null;
        }

        public void Dispose()
        {
            _painter.Dispose();
            _pictures.Dispose();
            _paintings.Dispose();
        }
    }
}
