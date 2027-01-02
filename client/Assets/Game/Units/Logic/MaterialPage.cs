using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.Units
{
    /// <summary>One thing that can be used up: a kind with a number, or one single unit or item.</summary>
    public sealed class Material
    {
        public Material(string id, string name, Func<Element> card, long have, string group, bool single = false, string? why = null) =>
            (Id, Name, Card, Have, Group, Single, Why) = (id, name, card, have, group, single, why);

        public string Id { get; }
        public string Name { get; }

        /// <summary>Its part, form and picture. What it says here comes from this page.</summary>
        public Func<Element> Card { get; }
        public long Have { get; }

        /// <summary>Only things of one group go together. Another one takes the place of what was chosen.</summary>
        public string Group { get; }

        /// <summary>There is one of it, and its card says what it is.</summary>
        public bool Single { get; }

        /// <summary>Why it cannot be taken: it is locked, worn, or in a team. Null: it can.</summary>
        public string? Why { get; }

        /// <summary>Why none of these can be used up, as a text id: there is nothing, or all of it is locked, worn or in a team. Null: something can.</summary>
        public static string? WhyNone(IEnumerable<Material> things)
        {
            var there = things.Where(t => t.Have > 0).ToArray();
            return there.Length == 0 ? TextIds.NoMaterial : there.All(t => t.Why != null) ? TextIds.MaterialKept : null;
        }

        /// <summary>A kind of material as a card.</summary>
        public static Material Kind(MenuDesk desk, string item, long have, string group) =>
            new Material(item, Things.Name(desk.Words, item), () => new Element { Part = "item-card", Means = item, Icon = Things.Icon(item), Tint = CardTint(item) }, have, group);

        /// <summary>The ground of a card. "sign" is for pictures and would be white.</summary>
        public static string CardTint(string item) => Things.Card(item) is var tint && tint.StartsWith("element_", StringComparison.Ordinal) ? tint : "edge";
    }

    /// <summary>
    /// What is used up, chosen out of a grid: a tap takes one, the bar at the foot takes more. Nothing happens before Set, and after it only the
    /// places of the page behind are filled.
    /// </summary>
    public sealed class MaterialPage : MenuPage
    {
        private readonly string _title, _nothing;
        private readonly Material[] _things;
        private readonly int _places;
        private readonly long _most;
        private readonly Dictionary<string, long> _chosen;
        private readonly Action<Dictionary<string, long>> _set;
        private readonly LongList _list = new LongList("Card", 5, new Box(GridPage.Edge, 552, GridPage.Size, GridPage.Size), GridPage.StepRight, GridPage.StepDown);
        private readonly bool _began;
        private Material? _last;

        /// <summary>What was tapped last, also when it was put back or cannot be taken. Before that it is the first thing there is.</summary>
        private Material? _seen;

        /// <param name="places">So many kinds or single things go in at once.</param>
        /// <param name="most">So many of one kind.</param>
        public MaterialPage(string title, string nothing, IEnumerable<Material> things, int places, long most, IReadOnlyDictionary<string, long> chosen, Action<Dictionary<string, long>> set)
        {
            (_title, _nothing, _places, _most, _set) = (title, nothing, places, most, set);
            _things = things.Where(t => t.Have > 0).ToArray();
            _chosen = chosen.Where(c => _things.Any(t => t.Id == c.Key && t.Why == null)).ToDictionary(c => c.Key, c => c.Value);
            _began = _chosen.Count > 0;
            _last = _things.FirstOrDefault(t => !t.Single && _chosen.ContainsKey(t.Id));
            _seen = _last ?? _things.FirstOrDefault(t => _chosen.ContainsKey(t.Id)) ?? _things.FirstOrDefault(t => t.Why == null) ?? _things.FirstOrDefault();
        }

        public override string? Title => _title;

        /// <summary>Whoever has nothing is led to where one gets it.</summary>
        public override string? LeadsTo => _things.Length == 0 ? MenuFrame.LeadOr(Desk, "Missions") : null;

        /// <summary>How many there are of the kind that is chosen, or could be.</summary>
        public override string? TitleCount => (_last ?? _things.FirstOrDefault(t => !t.Single)) is { } kind ? Desk.Words.Text(TextIds.Held, ("count", Written.Number(kind.Have))) : null;
        public override string? Main => _chosen.Count == 0 ? Desk.Words.Text(TextIds.Set) : Desk.Words.Text(TextIds.SetCount, ("count", Written.Number(_chosen.Values.Sum())));

        /// <summary>To take everything out again is a choice too.</summary>
        public override bool MainReady => _chosen.Count > 0 || _began;

        public override IEnumerable<Element> Parts()
        {
            if (_things.Length == 0) yield return Make.Part("Nothing", "empty-state", Placing.List, 140, 640, 800, 420, e => (e.Icon, e.Text, e.Text2) = ("chest", Desk.Words.Text(TextIds.NoneYet), _nothing));
            foreach (var e in _list.Parts(_things.Length, Card, Pushed)) yield return e;
            var counts = _last is { } kind && _chosen.ContainsKey(kind.Id);
            foreach (var e in About(counts ? 1684 : MenuFrame.AboveBack - 20)) yield return e;
            if (!(_last is { } last) || !_chosen.TryGetValue(last.Id, out var count)) yield break;
            // The list ends above it: nothing under the bar takes a tap.
            yield return Make.Part("Amount", "panel", "bottom", 16, 1700, 1048, 160);
            yield return Make.Text("Amount/Name", "bottom", 44, 1712, 360, 60, last.Name, "label");
            yield return Make.Text("Amount/Count", "bottom", 44, 1776, 360, 60, count + " / " + Written.Number(last.Have), "number");
            yield return Make.Part("Less", "icon-button", "bottom", 424, 1718, 124, 124, e => e.Icon = "minus");
            yield return Make.Part("More", "icon-button", "bottom", 566, 1718, 124, 124, e => e.Icon = "plus");
            yield return Make.Part("Ten", "second-button", "bottom", 708, 1718, 150, 124, e => e.Text = "+10");
            yield return Make.Part("Most", "second-button", "bottom", 876, 1718, 164, 124, e => e.Text = Desk.Words.Text(TextIds.Most));
        }

        private const float LeastAbout = 230, MostAbout = 960, TallAbout = 640;

        /// <summary>Few cards leave half of the page free (T-280). There stands what was tapped last: its picture, its name, and what it is for or why it cannot be taken. foot: where it ends, as drawn.</summary>
        private IEnumerable<Element> About(float foot)
        {
            if (_seen == null) yield break;
            var rows = (_things.Length + 4) / 5;
            var cards = 552 + GridPage.StepDown * (rows - 1) + GridPage.Size; // they hang at the top, and this stands at the foot: a shorter glass brings them together
            var high = Math.Min(MostAbout, foot - cards - 24 - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow - Desk.GlassHigh));
            if (high < LeastAbout) yield break;
            var (top, tall) = (foot - high, high >= TallAbout);
            var size = tall ? Math.Min(520, high - 290) : Math.Min(340, high - 48);
            var (x, y) = tall ? (540 - size / 2, top + 30) : (44f, top + (high - size) / 2);
            yield return Make.Part("About", "panel", "bottom", 16, top, 1048, high);
            yield return Make.Part("About/Picture", "art", "bottom", x, y, size, size, e => (e.Art, e.Tint) = Picture(_seen));
            var words = _seen.Why ?? (_seen.Single ? Desk.Words.Text(TextIds.CopyAbout) : Things.About(Desk.Words, Desk.Config, _seen.Id));
            var left = tall ? 60 : x + size + 32;
            var (name, lines) = tall ? (y + size + 14, 150f) : (top + Math.Max(16, high / 2 - 110), 150f);
            yield return Make.Text("About/Name", "bottom", left, name, 1040 - left - (tall ? 20 : 0), 64, _seen.Name, "section", tall ? "center" : "left");
            yield return Make.Text("About/Words", "bottom", left, name + 68, 1040 - left - (tall ? 20 : 0), lines, words, "body", tall ? "center" : "left", true);
        }

        private static (string, string?) Picture(Material thing)
        {
            if (!thing.Single) return Things.Picture(thing.Id);
            var card = thing.Card();
            return card.Art is { } art ? (art, (string?)null) : ("icon_" + card.Icon, "sign");
        }

        public override void Tick(float milliseconds)
        {
            var walked = _list.Walked(Pushed);
            for (var i = 0; i < walked.Count; i++) Change(walked[i]);
        }

        public override void Tapped(string id)
        {
            if (_list.IndexOf(id) is { } index)
            {
                Take(_things[index]);
                Show();
                return;
            }
            switch (id)
            {
                case "Less":
                    More(-1);
                    break;
                case "More":
                    More(1);
                    break;
                case "Ten":
                    More(10);
                    break;
                case "Most":
                    More(long.MaxValue / 2);
                    break;
                case MenuFrame.Main:
                    if (!MainReady)
                    {
                        Desk.Open(new MessagePopUp(_title, _things.Length == 0 ? _nothing : Desk.Words.Text(Material.WhyNone(_things) ?? TextIds.SetFirst), Desk.Words.Text(TextIds.Shut)));
                        return;
                    }
                    if (Desk.Back()) _set(new Dictionary<string, long>(_chosen));
                    break;
            }
        }

        private Element Card(int index)
        {
            var thing = _things[index];
            var card = thing.Card();
            var chosen = _chosen.TryGetValue(thing.Id, out var count);
            if (!thing.Single) card.Text = chosen ? count + "/" + Written.Number(thing.Have) : Written.Number(thing.Have);
            if (chosen) (card.State, card.Text3) = (State.Selected, Desk.Words.Text(TextIds.Selected));
            else if (thing.Why != null || _places > 1 && _chosen.Count >= _places && SameGroup(thing)) card.Tint = "off"; // it still says why
            return card;
        }

        private bool SameGroup(Material thing) => _things.First(t => _chosen.ContainsKey(t.Id)).Group == thing.Group;

        private void Take(Material thing)
        {
            _seen = thing;
            if (thing.Why != null)
            {
                Desk.Open(new MessagePopUp(thing.Name, thing.Why, Desk.Words.Text(TextIds.Shut)));
                return;
            }
            if (thing.Single && _chosen.Remove(thing.Id)) return;
            if (_chosen.Count > 0 && (!SameGroup(thing) || _places == 1 && !_chosen.ContainsKey(thing.Id))) _chosen.Clear();
            if (_chosen.Count >= _places && !_chosen.ContainsKey(thing.Id))
            {
                Desk.Open(new MessagePopUp(_title, Desk.Words.Text(TextIds.PlacesFull, ("count", _places)), Desk.Words.Text(TextIds.Shut)));
                return;
            }
            _last = thing.Single ? null : thing;
            _chosen[thing.Id] = Math.Min(Limit(thing), (_chosen.TryGetValue(thing.Id, out var count) ? count : 0) + 1);
        }

        private long Limit(Material thing) => Math.Min(_most, thing.Have);

        private void More(long by)
        {
            if (!(_last is { } last) || !_chosen.TryGetValue(last.Id, out var count)) return;
            count = Math.Min(Limit(last), count + by);
            if (count > 0) _chosen[last.Id] = count;
            else _chosen.Remove(last.Id);
            Show();
        }
    }
}
