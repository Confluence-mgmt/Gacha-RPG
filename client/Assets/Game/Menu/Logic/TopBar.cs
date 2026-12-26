using System;
using System.Collections.Generic;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// Rank, gold, crystals and energy, as the server last said them. A number that changed runs to its new value. Energy counts down
    /// to the next point with the clock of the server.
    /// </summary>
    internal sealed class TopBar
    {
        public const string Gold = "Top/Gold", Crystals = "Top/Crystals", Emblem = "Top/Emblem";
        private const string Rank = "Top/Rank", Energy = "Top/Energy";

        private readonly MenuDesk _desk;
        private readonly Layer _frame;
        private readonly Dictionary<string, long> _shown = new Dictionary<string, long>(StringComparer.Ordinal);
        private int _onTheWay;

        public TopBar(MenuDesk desk, Layer frame)
        {
            _desk = desk;
            _frame = frame;
        }

        /// <summary>Where they stand and what they are. What they say comes with Show.</summary>
        public IEnumerable<Element> Parts()
        {
            // What they say already, they go on saying when the frame is built anew.
            Element Said(Element e) => _frame.Has(e.Id) ? _frame.Part(e.Id) : e;
            yield return Make.Part("Top", "top-bar", "roof", 0, 0, 1080, 365, e => e.Wide = true);
            // The plate for a name. The server has no names of players yet, so it stays empty.
            yield return Make.Part("Top/Name", "name-plate", "top", 30, 174, 395, 58);
            yield return Make.Part(Emblem, "art", "top", 420, 150, 232, 220, e => (e.Art, e.Tint) = ("icon_arena", "skill"));
            yield return Said(Make.Part(Gold, "currency-chip", "top", 628, 174, 262, 58, e => (e.Icon, e.State) = ("gold", State.Loading)));
            yield return Said(Make.Part(Crystals, "currency-chip", "top", 898, 174, 170, 58, e => (e.Icon, e.State) = ("crystal", State.Loading)));
            yield return Said(Make.Part(Rank, "progress-bar", "top", 8, 256, 406, 84, e => (e.Text, e.Tint, e.State) = ("", "progress", State.Loading)));
            yield return Said(Make.Part(Energy, "progress-bar", "top", 656, 256, 410, 84, e => (e.Text, e.Tint, e.State) = ("", "skill", State.Loading)));
        }

        /// <summary>While rewards fly up, the numbers wait for them.</summary>
        public void Hold() => _onTheWay++;

        public void Arrived()
        {
            _onTheWay--;
            Show();
        }

        /// <summary>After each answer of the server, and with every picture: it touches only what is new.</summary>
        public void Show()
        {
            var player = _desk.Player;
            if (!player.Loaded || !_frame.Has(Gold)) return;
            if (_onTheWay == 0)
            {
                Number(Gold, player.Count(PlayerStore.Gold));
                Number(Crystals, player.Crystals);
            }
            var rank = player.Rank;
            Bar(Rank, _desk.Words.Text(TextIds.Rank, ("rank", rank.Rank)), rank.Need > 0 ? Written.Number(Math.Max(0, rank.Need - rank.Xp)) : "", rank.Need > 0 ? Math.Min(1, (float)rank.Xp / rank.Need) : 1);
            var (points, cap, next) = player.EnergyAt(_desk.Now);
            var time = next is { } wait ? _desk.Words.Text(TextIds.EnergyIn, ("time", Written.Clock(wait))) : _desk.Words.Text(TextIds.Energy);
            Bar(Energy, time, _desk.Words.Text(TextIds.EnergyOf, ("points", points), ("cap", cap)), cap > 0 ? Math.Min(1, (float)points / cap) : 0);
        }

        private void Number(string id, long now)
        {
            var before = 0L;
            var known = _frame.Part(id).State != State.Loading && _shown.TryGetValue(id, out before);
            if (known && before == now) return;
            _shown[id] = now;
            if (known) _frame.Roll(id, before, now);
            else _frame.Change(id, e => (e.Text, e.State) = (Written.Number(now), State.Normal));
        }

        private void Bar(string id, string text, string number, float share)
        {
            var e = _frame.Part(id);
            if (e.State == State.Normal && e.Text == text && e.Text2 == number && e.Value.Equals(share)) return;
            _frame.Change(id, b => (b.Text, b.Text2, b.Value, b.State) = (text, number, share, State.Normal));
        }
    }
}
