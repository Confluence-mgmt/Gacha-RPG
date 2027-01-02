using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.Units
{
    /// <summary>
    /// The lists of units and of items: five beside each other, a panel with filters over them, a search and an order. Places:
    /// README.md, "Beside the recording". A box of a thousand has about sixty cards (LongList).
    /// </summary>
    public abstract class GridPage : MenuPage
    {
        public const float Size = 168, StepRight = 204, StepDown = 184, Edge = 36;
        private const float Top = 552, UnderPanel = 936;

        private readonly LongList _closed = new LongList("Card", 5, new Box(Edge, Top, Size, Size), StepRight, StepDown);
        private readonly LongList _open = new LongList("Card", 5, new Box(Edge, UnderPanel, Size, Size), StepRight, StepDown);
        private ITyping? _typing;

        protected GridFilter Filter { get; } = new GridFilter();
        private LongList List => Filter.Open ? _open : _closed;

        /// <summary>Filter and order. A list to choose something from may have neither.</summary>
        protected virtual bool HasFilter => true;

        /// <summary>The two rows of the panel: what stands before them, and the buttons. The first one of each is All.</summary>
        protected abstract (string Name, string[] Choices)[] Rows { get; }

        /// <summary>The sign before a word in the panel, such as that of an element. Null: only the word.</summary>
        protected virtual string? Sign(int row, int choice) => null;

        /// <summary>The words of each order that the list can have.</summary>
        protected abstract string[] Orders { get; }

        /// <summary>Finds what the filter leaves, puts it in order and says how many. Asked once for each time the page is drawn.</summary>
        protected abstract int Find();

        /// <summary>One card: part, form and what it says. Its place comes from the list.</summary>
        protected abstract Element Card(int index);

        protected abstract void Chosen(int index);

        /// <summary>What lies over the list, such as a button at the foot.</summary>
        protected virtual IEnumerable<Element> Over() => Array.Empty<Element>();

        /// <summary>Why there is nothing, when no filter is on.</summary>
        protected abstract string Nothing { get; }

        /// <summary>False while something is still on its way that the list needs.</summary>
        protected virtual bool Ready => Desk.Player.Loaded;

        public sealed override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (HasFilter)
            {
                yield return Make.Part("Filter", "icon-button", "top", 796, 378, 118, 118, e => (e.Icon, e.State) = ("search", Filter.Open || Filter.Any ? State.Selected : State.Normal));
                yield return Make.Part("Order", "icon-button", "top", 924, 378, 118, 118, e => e.Icon = "sort");
                if (Filter.Open)
                    foreach (var e in Panel()) yield return e;
            }
            if (!Ready)
            {
                for (var i = 0; i < 15; i++) yield return Make.Part("Coming/" + i, "unit-card", Placing.List, Edge + StepRight * (i % 5), (Filter.Open ? UnderPanel : Top) + StepDown * (i / 5), Size, Size, e => (e.Form, e.State) = ("list", State.Loading));
                yield break;
            }
            var count = Find();
            foreach (var e in List.Parts(count, Card, Pushed)) yield return e;
            if (count > 0 && !Filter.Any)
                foreach (var e in Free(count)) yield return e;
            if (count == 0) yield return Make.Part("Nothing", "empty-state", "top", 140, Filter.Open ? 1000 : Top + Math.Max(0, (Room - 420) / 2), 800, 420, e =>
                (e.Icon, e.Text, e.Text2) = ("search", words.Text(Filter.Any ? TextIds.NoFit : TextIds.NoneYet), Filter.Any ? words.Text(TextIds.NoFitMore) : Nothing));
            foreach (var e in Over()) yield return e;
        }

        /// <summary>From the first row down to Back, on this glass.</summary>
        private float Room => MenuFrame.AboveBack - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow - Desk.GlassHigh) - Top;

        /// <summary>Places that wait for somebody, in a list so short that the page would end in nothing (T-280). They only show: no finger does anything with them.</summary>
        private IEnumerable<Element> Free(int count)
        {
            var first = Filter.Open ? UnderPanel : Top;
            var rows = (count + 4) / 5;
            bool Leads(int r) => LeadsTo != null && MenuFrame.LeadPlace(Desk, LeadsTo) != null && MenuFrame.HasRoomForLead(Desk, first, first + StepDown * (r - 1) + Size);
            // Where a banner leads on they end above it. Without one they go down to the foot.
            if (Leads(rows))
                while (Leads(rows + 1)) rows++;
            else rows = (int)((Room - (first - Top) + StepDown - Size) / StepDown);
            for (var i = count; i < 5 * rows; i++)
                yield return Make.Part("Free/" + i, "art", Placing.List, Edge + StepRight * (i % 5), (Filter.Open ? UnderPanel : Top) + StepDown * (i / 5), Size, Size, e => (e.Art, e.Tint) = ("card", "free"));
        }

        public override void Tapped(string id)
        {
            if (List.IndexOf(id) is { } index)
            {
                Chosen(index);
                return;
            }
            var step = id.Split('/');
            switch (step[0])
            {
                case "Filter":
                case "Shut":
                    Filter.Open = !Filter.Open;
                    StopTyping();
                    Show();
                    break;
                case "Order":
                    Desk.Open(new ChoicePopUp(TextIds.Order, Orders, Filter.Order, i =>
                    {
                        Filter.Order = i;
                        Anew();
                    }));
                    break;
                case "First":
                    Filter.First = int.Parse(step[1]);
                    Anew();
                    break;
                case "Second":
                    Filter.Second = int.Parse(step[1]);
                    Anew();
                    break;
                case "Favourites":
                    Filter.Favourites = !Filter.Favourites;
                    Anew();
                    break;
                case "Search":
                    _typing?.Close();
                    _typing = Typing.Start(Filter.Search);
                    break;
            }
        }

        public override void Tick(float milliseconds)
        {
            var walked = List.Walked(Pushed);
            for (var i = 0; i < walked.Count; i++) Change(walked[i]);
            if (_typing == null) return;
            var text = _typing.Text;
            if (!_typing.Open) _typing = null;
            if (text == Filter.Search) return;
            Filter.Search = text;
            Anew();
        }

        public override void Covered() => StopTyping();

        /// <summary>Another list now: it begins at its top.</summary>
        protected void Anew()
        {
            Desk.ToTop(this);
            Show();
        }

        private void StopTyping()
        {
            _typing?.Close();
            _typing = null;
        }

        private IEnumerable<Element> Panel()
        {
            for (var row = 0; row < 2; row++)
            {
                var (name, choices) = Rows[row];
                var (y, on, key) = (561 + 126 * row, row == 0 ? Filter.First : Filter.Second, row == 0 ? "First/" : "Second/");
                yield return Make.Text(key + "Name", "top", 12, y, 186, 78, name, "label");
                for (var i = 0; i < choices.Length; i++)
                {
                    var (chosen, word) = (on == i, choices[i]);
                    var (x, sign) = (203 + 146.6f * i, Sign(row, i));
                    var stars = sign == null && word.Length > 1 && word[0] >= '1' && word[0] <= '5' && word[1] == ' ' ? word[0] - '0' : 0; // "3 stars": as many as it says
                    yield return Make.Part(key + i, "tab", "top", x, y, 132, 78, e => (e.Means, e.Text, e.Role, e.State) = (word, sign == null && stars == 0 ? word : null, "small", chosen ? State.Selected : State.Normal));
                    if (stars > 0) yield return Make.Part(key + i + "/Stars", "star-row", "top", x + 4, y + 21, 124, 36, e => e.Count = e.Max = stars);
                    if (sign == null) continue;
                    yield return Make.Part(key + i + "/Sign", "element-badge", "top", x + 3, y + 18, 42, 42, e => e.Icon = sign);
                    yield return Make.Text(key + i + "/Word", "top", x + 46, y + 14, 84, 50, word, "small");
                }
            }
            yield return Make.Part("Shut", "second-button", "top", 12, 813, 176, 78, e => e.Text = Desk.Words.Text(TextIds.Shut));
            yield return Make.Part("Search", "second-button", "top", 202, 813, 275, 78, e =>
            {
                e.Icon = "search";
                // What is typed is longer than the field: its end is what one looks at.
                e.Text = Filter.Search == "" ? Desk.Words.Text(TextIds.Search) : Filter.Search.Length > 10 ? Filter.Search.Substring(Filter.Search.Length - 10) : Filter.Search;
                e.Role = "small";
                e.Tint = Filter.Search != "" ? "button" : "tab";
            });
            yield return Make.Part("Favourites", "tab", "top", 788, 813, 276, 78, e => (e.Text, e.State) = (Desk.Words.Text(TextIds.Favourites), Filter.Favourites ? State.Selected : State.Normal));
        }
    }
}
