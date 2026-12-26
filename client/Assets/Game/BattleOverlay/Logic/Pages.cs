using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay
{
    /// <summary>
    /// The three pages of a fight: paused, the offer after a defeat, the results. Their places stand in the layout files, the words and the
    /// sums come from here. KitScreen shows them.
    /// </summary>
    public sealed class Pages
    {
        public const string GoOn = "Go on", Leave = "Leave", Again = "Again", StandUp = "Stand up", GiveUp = "Give up", Tab = "Tab ";

        private readonly Overlay _overlay;
        private readonly string _stage;
        private readonly int? _price;
        private readonly List<int> _order = new List<int>();

        /// <param name="price">Crystals to go on after a defeat. Null: it costs nothing, in the test fight.</param>
        public Pages(Overlay overlay, string stage, int? price) => (_overlay, _stage, _price) = (overlay, stage, price);

        /// <summary>So long the sums run up, fast at first and slower to the end.</summary>
        public const float RunSeconds = 0.9f;

        /// <summary>Once for each picture while a page with sums is open. change is KitScreen.Change.</summary>
        public void Pass(float seconds, Action<string, Action<Element>> change)
        {
            if (_run >= RunSeconds) return;
            _run += seconds;
            for (var i = 0; i < _order.Count; i++)
            {
                var row = i;
                change("Row " + (row + 1) + Bar, e => Fill(e, row));
            }
        }

        /// <summary>For a picture: the sums stand there at once.</summary>
        public bool IsStill { get; set; }

        private float _run;

        /// <summary>Which of the four sums stands on the page.</summary>
        public Count Shown { get; private set; }

        /// <summary>The page behind Menu. Together the fight goes on behind it, so there it is not called a pause.</summary>
        public ScreenLayout Paused(ScreenLayout page) => WithRows(page, e =>
        {
            if (e.Id == "Title" && !_overlay.Hands.IsSolo) e.Text = _overlay.Words[TextIds.Menu];
        });

        public ScreenLayout Results(ScreenLayout page) => WithRows(page, e =>
        {
            if (e.Id == "Title") e.Text = _overlay.Words[_overlay.End.Outcome == BattleOutcome.Victory ? TextIds.Victory : TextIds.Defeat];
            if (e.Id == "Stage") e.Text = _stage;
        });

        public ScreenLayout Offer(ScreenLayout page) => Copy(page, e =>
        {
            if (e.Id == "Box") e.Text2 = OfferText();
            if (e.Id == StandUp)
            {
                e.Text2 = _price?.ToString(CultureInfo.InvariantCulture);
                if (_price == null) e.Icon = null;
            }
        });

        /// <summary>What the offer says while the server is asked and after it refused.</summary>
        public void ShowOffer(Action<string, Action<Element>> change)
        {
            var asks = _overlay.End.Phase == EndPhase.Asking;
            change("Box", e => e.Text2 = OfferText());
            change(StandUp, e => e.State = asks ? State.Loading : State.Normal);
            change(GiveUp, e => e.State = asks ? State.Disabled : State.Normal);
        }

        /// <summary>True when this was one of the four tabs. change is KitScreen.Change.</summary>
        public bool Tapped(string id, Action<string, Action<Element>> change)
        {
            if (!id.StartsWith(Tab, StringComparison.Ordinal) || !Enum.TryParse<Count>(id.Substring(Tab.Length), out var what)) return false;
            if (what == Shown) return true;
            var before = Shown;
            Shown = what;
            change(Tab + before, e => e.State = State.Normal);
            change(id, e => e.State = State.Selected);
            _run = 0;
            Sort();
            for (var i = 0; i < _order.Count; i++)
            {
                var row = i;
                foreach (var part in RowParts)
                    if (row == 0 || part != Best) change("Row " + (row + 1) + part, e => Fill(e, row));
            }
            return true;
        }

        private const string Best = "/Best", Bar = "/Bar";
        private static readonly string[] RowParts = { "/Face", "/Element", Bar, Best };

        /// <summary>The best first. Two that did the same stand as they stand in the party.</summary>
        private void Sort()
        {
            _order.Clear();
            _order.AddRange(Enumerable.Range(0, _overlay.Mine.Count).OrderByDescending(i => _overlay.Tally.Of(_overlay.Mine[i].Unit.Index, Shown)));
        }

        private string OfferText()
        {
            var words = _overlay.Words;
            var ask = _price is { } price ? words.Table.Text(TextIds.Continue, ("count", price)) + "\n" + words[TextIds.ContinueGoals] : words[TextIds.ContinueFree];
            return (_overlay.End.Failed ? words[TextIds.ContinueFailed] : _overlay.End.IsLate ? words[TextIds.ContinueLate] : words[TextIds.FallenLine]) + "\n\n" + ask;
        }

        private ScreenLayout WithRows(ScreenLayout page, Action<Element>? change = null)
        {
            Shown = Count.Dealt;
            _run = IsStill ? RunSeconds : 0;
            Sort();
            return Copy(page, e =>
            {
                change?.Invoke(e);
                var row = RowOf(e.Id);
                if (row >= 0 && row < _overlay.Mine.Count) Fill(e, row);
            }, e => RowOf(e.Id) < _overlay.Mine.Count);
        }

        private void Fill(Element e, int row)
        {
            var column = _order[row];
            var figure = _overlay.Mine[column];
            var sum = _overlay.Tally.Of(figure.Unit.Index, Shown);
            var most = _overlay.Tally.MostOf(_overlay.Mine, Shown);
            switch (e.Id.Substring(e.Id.IndexOf('/') + 1))
            {
                case "Face":
                    e.Art = "face" + (column == 0 ? "" : (column + 1).ToString(CultureInfo.InvariantCulture));
                    break;
                case "Element":
                    e.Icon = figure.Unit.Config.Element.ToString().ToLowerInvariant();
                    break;
                case "Best":
                    e.Tint = most > 0 ? "star" : "shade"; // nobody did any
                    break;
                case "Bar":
                    e.Text = _overlay.Words.NameOf(figure.Id);
                    var left = 1 - Math.Min(1, _run / RunSeconds);
                    var part = 1 - left * left * left;
                    e.Text2 = (left > 0 ? (long)(sum * (double)part) : sum).ToString("#,0", CultureInfo.InvariantCulture);
                    e.Value = most == 0 ? 0 : (float)((double)sum / most) * part;
                    break;
            }
        }

        /// <summary>From 0, or -1 when it belongs to no unit.</summary>
        private static int RowOf(string id) => id.StartsWith("Row ", StringComparison.Ordinal) ? id[4] - '1' : -1;

        private static ScreenLayout Copy(ScreenLayout page, Action<Element> change, Func<Element, bool>? stays = null)
        {
            var elements = new List<Element>();
            foreach (var e in page.Elements.Where(e => stays == null || stays(e)))
            {
                var copy = e.Copy();
                change(copy);
                elements.Add(copy);
            }
            return new ScreenLayout(page.Name, elements);
        }
    }
}
