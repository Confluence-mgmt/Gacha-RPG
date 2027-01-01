using Game.BattleView;
using Game.Config;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact
{
    /// <summary>
    /// One cut-in without a fight, for pages that show what a hero can do. It says for each moment what is where. Whoever shows it has nothing else that flashes beside it, and lets
    /// <see cref="RestMs"/> pass before the next one: the last gate of light belongs to a fight and is not here (ruling R85, HeroCutInTests.AReelIsSafeByItself).
    /// </summary>
    public sealed class CutInReel
    {
        /// <summary>So long nothing large may change after the end: flashes are counted within one second (WCAG 2.3.1).</summary>
        public const float RestMs = 1000;

        private readonly Piece[] _over = new Piece[CutInShow.Pieces];
        private readonly Showcase? _painting;
        private readonly CutInSteps _steps;
        private readonly FieldLayout _layout;
        private readonly string _tint;
        private WordPlace _name, _levelWord;

        /// <param name="book">Of this hero. Null, or a step that is not in it: the cut-in that everybody has.</param>
        /// <param name="layout">The place it fills: width, and FieldHeight from its top to its foot.</param>
        public CutInReel(ShowcaseBook? book, Element element, ActionSlot level, ImpactRules rules, CutInRules lengths, FieldLayout layout)
        {
            (_painting, _steps, _layout, _tint) = (book?.Of(level), rules.CutIns.Of(level), layout, ImpactRows.TintOf(element));
            (Level, LengthMs) = (level, lengths.Of(level));
        }

        public ActionSlot Level { get; }
        public float LengthMs { get; }
        public bool HasPainting => _painting != null;

        /// <summary>The lowest one first. The same list each time.</summary>
        public Piece[] Over => _over;
        public WordPlace Name => _name;
        public WordPlace LevelWord => _levelWord;

        /// <param name="ms">Since it began. From <see cref="LengthMs"/> on nothing is there.</param>
        /// <param name="isCalm">The player wants fewer flashes: a dark field.</param>
        public void At(float ms, bool isCalm = false)
        {
            var panel = isCalm ? CutInShow.Dark : _tint;
            if (_painting != null) ShowcaseShow.Draw(_over, ref _name, ref _levelWord, ms, LengthMs, Level, _steps, _painting, _tint, panel, true, true, false, false, false, 1, null, _layout);
            else CutInShow.Draw(_over, ref _name, ref _levelWord, ms, LengthMs, Level, _steps, _tint, panel, true, true, false, false, false, true, _layout);
        }
    }
}
