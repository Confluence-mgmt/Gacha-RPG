using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Game.Units;

namespace Game.RoomScreens
{
    /// <summary>Other units, without leaving the room. The number on a card says how much the player likes it: the first ones come along.</summary>
    public sealed class UnitsPopUp : MenuPopUp
    {
        private readonly LongList _list = new LongList("Unit", 5, new Box(68, 684, 168, 168), 194, 184);
        private readonly List<long> _chosen;
        private readonly int _brings, _most;
        private readonly Action<long[]> _take;
        private UnitInfo[] _units = Array.Empty<UnitInfo>();

        public UnitsPopUp(IEnumerable<long> chosen, int brings, int most, Action<long[]> take) => (_chosen, _brings, _most, _take) = (chosen.ToList(), brings, most, take);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            _units = UnitCards.Strongest(Desk.Player.Units).ToArray();
            _chosen.RemoveAll(id => Desk.Player.Unit(id) == null);
            yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537, e => e.Text = words.Text(TextIds.Units));
            yield return Make.Text("About", "top", 56, 588, 968, 56, words.Text(TextIds.UnitsAbout, ("most", _most), ("count", _brings)), "label");
            foreach (var e in _list.Parts(_units.Length, Card, Pushed)) yield return e;
            yield return Make.Room("Foot", "bottom", 1862);
            yield return Make.Part("Close", "second-button", "bottom", 110, 1880, 410, 124, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Take", "main-button", "bottom", 560, 1880, 410, 124, e =>
            {
                e.Text = words.Text(TextIds.UnitsDone);
                if (!IsEnough) e.State = State.Disabled;
            });
        }

        private bool IsEnough => _chosen.Count >= _brings;

        private Element Card(int index)
        {
            var place = _chosen.IndexOf(_units[index].Id);
            var card = UnitCards.Small(Desk, _units[index], place < 0 ? null : (place + 1).ToString());
            if (place >= 0) (card.State, card.FlagTint) = (State.Selected, place < _brings ? "support" : "off");
            return card;
        }

        public override void Tick(float milliseconds)
        {
            foreach (var e in _list.Walked(Pushed)) Change(e);
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "Take" && IsEnough)
            {
                Desk.Close(this);
                _take(_chosen.ToArray());
            }
            else if (_list.IndexOf(id) is { } index)
            {
                var unit = _units[index];
                if (_chosen.Remove(unit.Id)) { }
                else
                {
                    // The same one twice cannot fight, so the new one takes its place.
                    var same = _chosen.FindIndex(u => Desk.Player.Unit(u)?.Unit == unit.Unit);
                    if (same >= 0) _chosen[same] = unit.Id;
                    else if (_chosen.Count < _most) _chosen.Add(unit.Id);
                    else _chosen[_most - 1] = unit.Id;
                }
                Show();
            }
        }
    }
}
