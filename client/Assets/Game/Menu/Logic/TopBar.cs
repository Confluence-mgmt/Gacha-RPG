using System;
using System.Collections.Generic;
using Game.UiKit;
using KitMotion = Game.UiKit.Motion;

namespace Game.Menu
{
    /// <summary>
    /// The name, rank, gold, crystals and energy, as the server last said them. A number that changed runs to its new value, and so do the two bars. Energy counts
    /// down to the next point with the clock of the server.
    /// </summary>
    internal sealed class TopBar
    {
        public const string Gold = "Top/Gold", Crystals = "Top/Crystals", MoreSign = "Top/More", Emblem = "Top/Emblem";
        private const string Name = "Top/Name", Rank = "Top/Rank", Energy = "Top/Energy";

        /// <summary>From here on a number would lie over its picture, so it is written in short.</summary>
        private const long MostGold = 100_000_000, MostCrystals = 100_000;

        private readonly MenuDesk _desk;
        private readonly Layer _frame;
        private readonly Dictionary<string, long> _shown = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, Running> _runs = new Dictionary<string, Running>(StringComparer.Ordinal);
        private readonly KitMotion _motion;
        private int _onTheWay;
        private (int Points, long Second) _energy;

        public TopBar(MenuDesk desk, Layer frame)
        {
            _desk = desk;
            _frame = frame;
            _motion = new KitMotion(desk.Look);
        }

        /// <summary>Where more crystals come from. Null: nowhere for this player, and then the counter only counts.</summary>
        public static MenuPlace? More(PlayerStore player) => player.Loaded ? MenuPlaces.FindThere("Crystals") : null;

        /// <summary>Where they stand and what they are. What they say comes with Show.</summary>
        public IEnumerable<Element> Parts()
        {
            // What they say already, they go on saying when the frame is built anew.
            Element Said(Element e) => _frame.Has(e.Id) ? _frame.Part(e.Id) : e;
            // Two lines are painted into it, so it is as high everywhere and moves with the words. What lies above it on a phone with a notch is its topmost row, drawn upwards.
            yield return Make.Part("Top/Above", "art", "roof", 0, 0, 1080, 300, e => (e.Wide, e.Art) = (true, "bar_above"));
            yield return Make.Part("Top", "top-bar", "top", 0, 0, 1080, 365, e => e.Wide = true);
            yield return Said(Make.Part(Name, "name-plate", "top", 30, 174, 395, 58, e => (e.Text, e.State) = ("", State.Loading)));
            yield return Make.Part(Emblem, "art", "top", 420, 150, 232, 220, e => (e.Art, e.Tint) = ("icon_arena", "skill"));
            yield return Said(Make.Part(Gold, "currency-chip", "top", 628, 174, 262, 58, e => (e.Icon, e.State) = ("gold", State.Loading)));
            yield return Said(Make.Part(Crystals, "currency-chip", "top", 898, 174, 170, 58, e => (e.Icon, e.State) = ("crystal", State.Loading)));
            // The chip has no room for a sign of its own beside its number, so it sits at its corner, on a disc that joins the two. The finger has the whole chip.
            if (More(_desk.Player) != null)
            {
                yield return Make.Part(MoreSign + "/Ground", "art", "top", 1036, 139, 40, 40, e => (e.Art, e.Tint) = ("mark", "chosen"));
                yield return Make.Part(MoreSign, "art", "top", 1043, 146, 26, 26, e => (e.Art, e.Tint, e.HitNumbers) = ("icon_plus", "night", new float[] { 896, 141, 176, 114 }));
            }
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

        /// <summary>With every picture. While neither the energy nor its second is another one, there is nothing to do, not even to write words.</summary>
        public void Tick(float milliseconds)
        {
            Run(Rank, milliseconds);
            Run(Energy, milliseconds);
            if (Clock(_desk.Player.EnergyAt(_desk.Now)) != _energy) Show();
        }

        private void Run(string id, float milliseconds)
        {
            if (_runs.TryGetValue(id, out var bar) && bar.IsOn) Move(id, bar, milliseconds);
        }

        private void Move(string id, Running bar, float milliseconds)
        {
            bar.Since += milliseconds;
            var share = bar.Share(_motion);
            if (_frame.Has(id) && _frame.Part(id).State == State.Normal) _frame.Change(id, b => b.Value = share);
        }

        /// <summary>After each answer of the server: it touches only what is new.</summary>
        public void Show()
        {
            var player = _desk.Player;
            if (!player.Loaded || !_frame.Has(Gold)) return;
            if (_onTheWay == 0)
            {
                Number(Gold, player.Count(PlayerStore.Gold), MostGold);
                Number(Crystals, player.Crystals, MostCrystals);
            }
            var name = PlayerNames.Short(_desk.Words, player.Name.Name, player.Name.Tag);
            if (_frame.Part(Name) is var plate && (plate.State != State.Normal || plate.Text != name))
                _frame.Change(Name, e => (e.Text, e.Role, e.State) = (name, PlayerNames.Role(_desk.Look, name, 383, "number", "label"), State.Normal));
            var rank = player.Rank;
            Bar(Rank, _desk.Words.Text(TextIds.Rank, ("rank", rank.Rank)), rank.Need > 0 ? Written.Number(Math.Max(0, rank.Need - rank.Xp)) : "", rank.Need > 0 ? Math.Min(1, (float)rank.Xp / rank.Need) : 1, rank.Rank);
            var energy = player.EnergyAt(_desk.Now);
            _energy = Clock(energy);
            var (points, cap, next) = energy;
            var time = next is { } wait ? _desk.Words.Text(TextIds.EnergyIn, ("time", Written.Clock(wait))) : _desk.Words.Text(TextIds.Energy);
            Bar(Energy, time, _desk.Words.Text(TextIds.EnergyOf, ("points", points), ("cap", cap)), cap > 0 ? Math.Min(1, (float)points / cap) : 0);
        }

        /// <summary>What of the energy can be seen to change: the points and the second. -1: none is on its way.</summary>
        private static (int, long) Clock((int Points, int Cap, TimeSpan? Next) energy) => (energy.Points, energy.Next is { } next ? Written.Seconds(next) : -1);

        private void Number(string id, long now, long most)
        {
            var before = 0L;
            var known = _frame.Part(id).State != State.Loading && _shown.TryGetValue(id, out before);
            if (known && before == now) return;
            _shown[id] = now;
            if (known && Math.Max(before, now) < most) _frame.Roll(id, before, now);
            else _frame.Change(id, e => (e.Text, e.State) = (Written.Number(now, most), State.Normal));
        }

        /// <param name="round">Which time it fills: the rank. One more, and the bar runs over its end and on from 0.</param>
        private void Bar(string id, string text, string number, float share, int round = 0)
        {
            var e = _frame.Part(id);
            if (!_runs.TryGetValue(id, out var run) || e.State != State.Normal || MenuDesk.Still?.Invoke() == true) _runs[id] = run = new Running(round, share);
            else if (run.Round != round || !run.To.Equals(share)) _runs[id] = run = new Running(round, share, round > run.Round ? e.Value - 1 : round < run.Round ? share : e.Value);
            var now = run.Share(_motion);
            if (e.State == State.Normal && e.Text == text && e.Text2 == number && e.Value.Equals(now)) return;
            _frame.Change(id, b => (b.Text, b.Text2, b.Value, b.State) = (text, number, now, State.Normal));
        }

        /// <summary>A bar on its way, in the time that a number takes for as many steps of a hundredth. From is below 0 when it has to go over the end first.</summary>
        private sealed class Running
        {
            private readonly float _from;

            public Running(int round, float to, float? from = null)
            {
                (Round, To, _from) = (round, to, from ?? to);
                IsOn = !_from.Equals(to);
            }

            public int Round { get; }
            public float To { get; }
            public float Since { get; set; }
            public bool IsOn { get; private set; }

            public float Share(KitMotion motion)
            {
                if (!IsOn) return To;
                var (share, over) = motion.Ran(_from, To, Since);
                if (over) IsOn = false;
                return over ? To : share < 0 ? share + 1 : share;
            }
        }
    }
}
