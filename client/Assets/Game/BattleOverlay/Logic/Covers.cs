using System;
using System.Linq;
using Game.BattleView;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>
    /// What the overlay lays over the whole width of the field, for the last gate of light (ruling R85): when that says no, all of these stay as they
    /// were in the picture before. The first mark of each group is the one that covers.
    /// </summary>
    internal sealed class Covers
    {
        private readonly LightGate _gate;
        private readonly LightSheet _sheet;
        private readonly Group[] _groups;
        private readonly (float Light, float Alpha)[] _colors;
        private readonly (bool On, float Alpha)[] _shown;

        /// <param name="before">On the glass that had another size. What is held stays so on the new one.</param>
        public Covers(LightGate gate, LightSheet sheet, Look look, Covers? before, params Group[] groups)
        {
            (_gate, _sheet, _groups) = (gate, sheet, groups);
            _colors = groups.Select(g => look.Color(g.Marks[0].Tint)).Select(c => ((.2126f * Linear(c.R)) + (.7152f * Linear(c.G)) + (.0722f * Linear(c.B)), c.A)).ToArray();
            _shown = before?._shown ?? new (bool, float)[groups.Length];
        }

        /// <summary>Once for each picture, when all of them are as they want to be.</summary>
        public void GoThroughTheGate()
        {
            var map = _gate.Paint(_sheet);
            for (var i = 0; i < _groups.Length; i++)
            {
                var mark = _groups[i].Marks[0];
                if (_groups[i].On) map.Lay(new LightBox(mark.Box.X, mark.Box.Y, mark.Box.Right, mark.Box.Bottom), _colors[i].Light, _groups[i].Alpha * mark.Alpha * _colors[i].Alpha);
            }
            var shows = _gate.Shows();
            for (var i = 0; i < _groups.Length; i++)
            {
                if (shows) _shown[i] = (_groups[i].On, _groups[i].Alpha);
                else (_groups[i].On, _groups[i].Alpha) = _shown[i];
            }
        }

        private static float Linear(float value) => value <= .04045f ? value / 12.92f : (float)Math.Pow((value + .055f) / 1.055f, 2.4);
    }
}
