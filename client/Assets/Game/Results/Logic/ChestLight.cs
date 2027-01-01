using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>
    /// Every light of the chests goes through the last gate (ruling R85), the same one as in a fight: it knows the last second as it was really shown, and a fourth flash does not get by. If it says no, all
    /// lights stay as they are in this picture. So the safety does not hang on how the show is planned.
    /// </summary>
    public sealed class ChestLight
    {
        private const float Tall = 2340;

        /// <summary>How bright the lights are, of 1: a pale gold.</summary>
        private const float Bright = .85f;

        private readonly LightGate _gate = new LightGate();
        private readonly ChestSpot[] _lights;

        public ChestLight(IEnumerable<ChestSpot> spots)
        {
            _lights = spots.Where(s => s.IsLight).ToArray();
            _gate.Fit(new FieldLayout(1080, Tall + FieldLayout.ControlsHeight, 0, 1, 1)); // the whole page is its field
        }

        /// <summary>The next picture begins: what is on the glass has been seen.</summary>
        public void Pass(float milliseconds) => _gate.Pass(milliseconds / 1000);

        /// <summary>All of them as they want to be, or none.</summary>
        public void Show()
        {
            var map = _gate.Paint(LightSheet.Flash);
            foreach (var s in _lights)
            {
                if (s.WantsAlpha <= 0) continue;
                if (s.IsDark)
                {
                    map.Lay(new LightBox(s.Wants.X, s.Wants.Y, s.Wants.Right, s.Wants.Bottom), 0, s.WantsAlpha);
                    continue;
                }
                float x = s.Wants.MiddleX, y = s.Wants.MiddleY, half = s.Wants.Width / 2;
                var ((left, right), (top, bottom)) = (map.Across(x - half, x + half), map.Down(y - half, y + half));
                for (var row = top; row <= bottom; row++)
                    for (var column = left; column <= right; column++)
                    {
                        var (atX, atY) = map.MiddleOf(column, row);
                        var far = (float)Math.Sqrt((atX - x) * (atX - x) + (atY - y) * (atY - y)) / half;
                        if (far < 1) map.Lay(column, row, s.WantsAlpha * (1 - far), s.WantsAlpha * (1 - far) * Bright);
                    }
            }
            if (!_gate.Shows()) return;
            foreach (var s in _lights) s.Take();
        }
    }
}
