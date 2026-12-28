using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.SummonScreens
{
    /// <summary>
    /// The moves of one unit on the stage, one after the other and round again. A unit with art plays its own actions. The others lend a
    /// figure of the look, which draws back, hits and lights up, in the same time: so the page feels as it will.
    /// </summary>
    internal sealed class SummonMoves
    {
        private const float Frame = 1000f / 24, Away = 3000, Floor = 107;

        private int _move, _frame;
        private float _since;
        private string? _unit;
        private IStageFigure? _figure;
        private bool _plays;

        /// <summary>The move that is on now. It goes on with the next one when the page comes again, as in the recording.</summary>
        public StageMove Now(MovesPage page) => page.Moves[_move % page.Moves.Length];

        /// <summary>True when there is something new to draw.</summary>
        public bool Tick(MovesPage page, float milliseconds)
        {
            if (_unit != page.Unit.Id)
            {
                Drop();
                _unit = page.Unit.Id;
                _figure = StageFigures.Of(_unit);
                _plays = _figure?.Play(Now(page).Action) == true;
            }
            var move = Now(page);
            _since += milliseconds;
            bool over;
            if (_plays)
            {
                over = _figure!.Advance(milliseconds / 1000.0);
                _figure.Draw("Stage/Ground", move.X + 180, Floor);
            }
            else over = _since >= move.Time;
            if (over)
            {
                (_move, _since, _frame) = ((_move + 1) % page.Moves.Length, 0, 0);
                _plays = _figure?.Play(Now(page).Action) == true;
                if (!_plays) _figure?.Hide();
                return true;
            }
            var frame = (int)(_since / Frame);
            if (_plays || frame == _frame) return false;
            _frame = frame;
            return true;
        }

        /// <summary>Another page comes: what was drawn goes.</summary>
        public void Drop()
        {
            _figure?.Hide();
            (_figure, _unit, _plays, _since, _frame) = (null, null, false, 0, 0);
        }

        /// <summary>The figure and the two lights of a move. here: it stands on the stage and moves.</summary>
        public IEnumerable<Element> Parts(string slot, MovesPage? page, float aside, bool here, string? unit)
        {
            float x = Away, back = 0, light = 0, hit = 0, high = 240;
            var tint = "sign";
            var art = "clear"; // out of sight, and nobody
            if (page != null)
            {
                var move = Now(page);
                x = move.X;
                art = Things.Figure(page.Unit.Id);
                tint = "element_" + page.Unit.Element.ToString().ToLowerInvariant();
                if (here && _plays) x = Away;
                else if (here)
                {
                    // In shares of the whole move: draw back, gather light, hit, stay, go back.
                    var p = _frame * Frame / move.Time;
                    back = p < .2f ? 40 * p / .2f : p < .45f ? 40 : p < .5f ? 40 - 180 * (p - .45f) / .05f : p < .8f ? -140 : -140 * (1 - p) / .2f;
                    light = p < .15f || p > .45f ? 0 : (p - .15f) / .3f;
                    hit = p < .5f || p > .75f ? 0 : 1 - (float)Math.Pow(1 - Math.Min(1, (p - .5f) / .12f), 2) * .7f;
                    high = p < .45f ? 240 - 26 * Math.Min(1, p / .2f) : 240;
                }
            }
            var foot = 1506 - Floor;
            var size = 420 * light;
            yield return Art(slot + "Light", "tap_ring", x + back + aside, foot - 110, size, size, tint);
            yield return Art(slot + "Figure", art, x + back + aside, foot - high / 2, 200, high, "");
            yield return Art(slot + "Hit", "burst", x - 330 + aside, foot - 140, 460 * hit, 460 * hit, tint);
        }

        private static Element Art(string id, string art, float x, float y, float width, float height, string tint) =>
            width <= 0 || height <= 0 ? Make.Part(id, "art", "bottom", Away, y, 10, 10, e => (e.Art, e.Tint) = (art, tint))
            : Make.Part(id, "art", "bottom", x - width / 2, y - height / 2, width, height, e => (e.Art, e.Tint) = (art, tint));
    }
}
