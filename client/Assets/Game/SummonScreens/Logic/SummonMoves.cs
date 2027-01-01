using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.SummonScreens
{
    /// <summary>
    /// The moves of one unit on the stage, one after the other and round again. Who has score sheets plays them in a small fight (StageFight), each after its cut-in, if somebody
    /// brings one. Who has none stands there as a painting, which breathes before a light of the element, in the same time: nothing pretends to be a move.
    /// </summary>
    internal sealed class SummonMoves
    {
        private const float Frame = 1000f / 24, Away = 3000;

        /// <summary>The painting, as drawn on the glass of the pages. Middle and feet.</summary>
        public const float Middle = 540, Feet = 1478, High = 930, Wide = High * 1050 / 1694;

        private int _move, _frame;
        private float _since;
        private string? _unit;
        private IStageFigure? _figure;
        private IStageCutIn? _cutIn;
        private bool _plays, _tried;

        /// <summary>The move that is on now. It goes on with the next one when the page comes again, as in the recording.</summary>
        public StageMove Now(MovesPage page) => page.Moves[_move % page.Moves.Length];

        public bool IsNow(MovesPage page, int move) => _move % page.Moves.Length == move;

        /// <summary>He plays, or will as soon as his pictures are there: no painting then.</summary>
        private bool IsLive(string unit) => StageFigures.Has(unit) && !(_tried && _unit == unit && _figure == null);

        /// <summary>True when there is something new to draw.</summary>
        public bool Tick(MovesPage page, float milliseconds)
        {
            if (_unit != page.Unit.Id)
            {
                Drop();
                _unit = page.Unit.Id;
                if (StageFigures.Has(_unit))
                {
                    (_figure, _tried) = (StageFigures.Of(_unit), true);
                    if (_figure == null) return true; // the painting after all
                }
            }
            if (_figure != null && !StageFigures.Has(_unit))
            {
                // His pictures could not be read: the painting after all.
                _figure.Hide();
                _figure = null;
                return true;
            }
            if (_figure != null)
            {
                if (!_figure.IsReady) return false;
                if (!_plays) return !Begin(page) && Next(page);
                if (_cutIn != null)
                {
                    var isOver = _cutIn.Advance(milliseconds / 1000.0);
                    _cutIn.Draw("Stage/Ground");
                    if (!isOver) return false;
                    _cutIn.Hide();
                    _cutIn = null;
                }
                var over = _figure.Advance(milliseconds / 1000.0);
                _figure.Draw("Stage/Ground");
                return over && Next(page);
            }
            _since += milliseconds;
            if (_since >= Now(page).Time) return Next(page);
            var frame = (int)(_since / Frame);
            if (frame == _frame) return false;
            _frame = frame;
            return true;
        }

        /// <summary>False: he has no such move.</summary>
        private bool Begin(MovesPage page)
        {
            var action = Now(page).Action;
            _plays = _figure!.Play(action);
            if (_plays && StageFigures.CutIn is { } cutIn && cutIn.Begin(page.Unit.Id, action)) _cutIn = cutIn;
            return _plays;
        }

        private bool Next(MovesPage page)
        {
            (_move, _since, _frame, _plays) = ((_move + 1) % page.Moves.Length, 0, 0, false);
            if (_figure != null) Begin(page);
            return true;
        }

        /// <summary>Another page comes: what was drawn goes.</summary>
        public void Drop()
        {
            _cutIn?.Hide();
            _figure?.Hide();
            (_figure, _cutIn, _unit, _plays, _tried, _since, _frame) = (null, null, null, false, false, 0, 0);
        }

        /// <summary>The painting and the light behind it. here: it stands on the stage and not beside it.</summary>
        public IEnumerable<Element> Parts(string slot, MovesPage? page, float aside, bool here)
        {
            var (art, tint, light, turn, breath) = ("clear", "sign", 0f, 0f, 0f);
            var box = (X: Away, Y: Feet - High * HeroArt.FootLine, Width: Wide, Height: High);
            if (page != null && !IsLive(page.Unit.Id))
            {
                var unit = page.Unit.Id;
                art = Things.Figure(unit);
                tint = "element_" + page.Unit.Element.ToString().ToLowerInvariant();
                var seconds = here ? _frame * Frame / 1000 : 0;
                // The light opens softly, turns slowly and closes before the next move: nothing of it is a flash (R85).
                float opens = Math.Min(1, seconds / .5f), closes = Math.Min(1, Math.Max(0, Now(page).Time / 1000 - seconds) / .35f), share = Math.Min(opens, closes);
                light = here ? Now(page).Light * share * share * (3 - 2 * share) : 0;
                turn = seconds * 9;
                breath = here ? 9 * (float)Math.Sin(seconds * 2 * Math.PI / 2.7) : 0;
                box = HeroArt.Stand(unit, Middle - Wide / 2, Feet - High * HeroArt.FootLine - breath, Wide, High);
            }
            yield return Art(slot + "Light", "burst", Middle + aside, Feet - High * .58f, light, tint, turn);
            yield return Make.Part(slot + "Figure", "art", "between", box.X + aside, box.Y, box.Width, box.Height, e => e.Art = art);
        }

        private static Element Art(string id, string art, float x, float y, float size, string tint, float turn) =>
            Make.Part(id, "art", "between", size <= 0 ? Away : x - size / 2, y - size / 2, Math.Max(10, size), Math.Max(10, size), e => (e.Art, e.Tint, e.Turn) = (art, tint, turn));
    }
}
