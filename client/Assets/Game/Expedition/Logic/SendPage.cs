using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Game.Units;

namespace Game.Expedition
{
    /// <summary>Who goes: the strongest free heroes are chosen already, so that one tap is enough. Below the list stand those who go and what they bring back.</summary>
    public sealed class SendPage : GridPage
    {
        private readonly ExpeditionPlaceInfo _place;
        private readonly ExpeditionInfo _all;
        private readonly Action<ExpeditionInfo> _sent;
        private readonly List<long> _chosen = new List<long>();
        private UnitInfo[] _units = Array.Empty<UnitInfo>();
        private bool _proposed;

        /// <param name="sent">Gets the new map.</param>
        public SendPage(ExpeditionPlaceInfo place, ExpeditionInfo all, Action<ExpeditionInfo> sent) => (_place, _all, _sent) = (place, all, sent);

        public override string? Title => Desk.Words.Text(TextIds.Choose);
        public override string? TitleCount
        {
            get
            {
                Find(); // the plate is asked before the list
                return Desk.Words.Text(TextIds.Chosen, ("count", _chosen.Count), ("all", _place.Heroes));
            }
        }
        public override string? Main => Desk.Words.Text(TextIds.Go);
        public override bool MainReady => _chosen.Count == _place.Heroes;

        /// <summary>The sky of the map goes on here.</summary>
        public override string? Ground => "sea";

        protected override bool HasFilter => false;
        protected override (string Name, string[] Choices)[] Rows => Array.Empty<(string, string[])>();
        protected override string[] Orders => Array.Empty<string>();
        protected override string Nothing => Desk.Words.Text(TextIds.None);

        private bool IsAway(long unit)
        {
            var now = Desk.Now.ToUnixTimeMilliseconds();
            return _all.Places.Any(p => p.Journey != null && !ExpeditionPlaces.IsBack(p.Journey, now) && p.Journey.UnitIds.Contains(unit));
        }

        protected override int Find()
        {
            // Those who are free first, and among them the strongest.
            _units = UnitCards.Strongest(Desk.Player.Units).OrderBy(u => IsAway(u.Id)).ToArray();
            _chosen.RemoveAll(id => Desk.Player.Unit(id) == null || IsAway(id));
            if (!_proposed && _units.Length > 0)
            {
                _proposed = true;
                var free = _units.Where(u => !IsAway(u.Id)).ToArray();
                // Three times the same hero would look odd. Only if there is nobody else.
                _chosen.AddRange(free.GroupBy(u => u.Unit).Select(g => g.First()).Concat(free).Distinct().Take(_place.Heroes).Select(u => u.Id));
            }
            return _units.Length;
        }

        protected override Element Card(int index)
        {
            var unit = _units[index];
            var away = IsAway(unit.Id);
            var card = UnitCards.Small(Desk, unit, away ? Desk.Words.Text(TextIds.Away) : null);
            if (away) card.Tint = "off"; // a tap says why
            else if (_chosen.Contains(unit.Id)) card.State = State.Selected;
            return card;
        }

        protected override void Chosen(int index)
        {
            var unit = _units[index];
            if (IsAway(unit.Id))
            {
                Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.BusyTitle), Desk.Words.Text(TextIds.Busy, ("name", UnitCards.Name(Desk, unit))), Desk.Words.Text(Menu.TextIds.Close)));
                return;
            }
            if (!_chosen.Remove(unit.Id))
            {
                // Full: the new one takes the place of whoever was chosen first.
                if (_chosen.Count == _place.Heroes) _chosen.RemoveAt(0);
                _chosen.Add(unit.Id);
            }
            Show();
        }

        protected override IEnumerable<Element> Over()
        {
            var words = Desk.Words;
            const float y = 1440;
            var index = Array.FindIndex(_all.Places, p => p.Id == _place.Id);
            yield return Make.Part("Group", "panel", "bottom", 16, y, 1048, 430);
            yield return Make.Part("Group/Land", "art", "bottom", 30, y + 70, 430, 309, e => e.Art = ExpeditionPlaces.Land(_place.Id, index));
            yield return Make.Text("Group/Place", "bottom", 44, y + 16, 600, 54, ExpeditionPlaces.Name(Desk, _place.Id), "section");
            yield return Make.Text("Group/Time", "bottom", 560, y + 18, 476, 52, words.Text(TextIds.AwayFor, ("time", ExpeditionPlaces.Time(Desk, _place.AwayMs))), "label", "right");
            for (var i = 0; i < _place.Heroes; i++)
            {
                var unit = i < _chosen.Count ? Desk.Player.Unit(_chosen[i]) : null;
                yield return Make.Part("Group/" + i, "art", "bottom", 540 + 168 * i, y + 84, 156, 156, e => e.Art = unit == null ? "head_nobody" : Things.Head(unit.Unit));
            }
            yield return Make.Text("Group/Note", "bottom", 44, y + 374, 1000, 46, words.Text(TextIds.CanFight), "quiet");
            yield return Make.Text("Group/Brings", "bottom", 540, y + 254, 496, 46, words.Text(TextIds.Brings), "label");
            for (var k = 0; k < Math.Min(3, _place.Chest.Length); k++)
            {
                var thing = _place.Chest[k];
                yield return Make.Part("Brings/" + k, "art", "bottom", 540 + ExpeditionPage.Columns[k], y + 306, 54, 54, e => (e.Art, e.Tint) = ("icon_" + Things.Icon(thing.Item), Things.Tint(thing.Item)));
                yield return Make.Text("Brings/" + k + "/Count", "bottom", 600 + ExpeditionPage.Columns[k], y + 310, k == 0 ? 104 : 72, 48, Written.Number(thing.Count, 10_000), "number");
            }
        }

        public override void Tapped(string id)
        {
            if (id != MenuFrame.Main) base.Tapped(id);
            else if (!MainReady) Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Choose), Desk.Words.Text(TextIds.TooFew, ("count", _place.Heroes)), Desk.Words.Text(Menu.TextIds.Close)));
            else if (!Desk.Busy) Send();
        }

        private void Send() => _ = Desk.ChangeAsync(new SendHeroesRequest { RequestId = Guid.NewGuid(), Place = _place.Id, UnitIds = _chosen.ToArray() },
            (server, request) => server.Service<IExpeditionService>().SendHeroes(request),
            info =>
            {
                _sent(info);
                if (Stands) Desk.Back();
            },
            _ =>
            {
                // The map was old. It asks anew when it comes up, and the words of the refusal come all the same.
                if (Stands) Desk.Back();
                return false;
            });
    }
}
