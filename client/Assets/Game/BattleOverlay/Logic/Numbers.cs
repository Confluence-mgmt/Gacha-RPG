using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;

namespace Game.BattleOverlay
{
    public enum NumberKind
    {
        /// <summary>What an enemy lost.</summary>
        Dealt,
        /// <summary>What one of the party lost.</summary>
        Taken,
        Healed,
        Missed,
        /// <summary>All that one Arts did, once at its end.</summary>
        Total,
    }

    /// <summary>
    /// The numbers over the field: never more than eight. Hits on one target within 0.3 s join into one number that grows. What a hit was is
    /// said by size, signs and words, not by color alone. All times are those of the fight, so they stand still with it.
    /// </summary>
    public sealed class Numbers
    {
        public const int Most = 8;
        public const float JoinTicks = 0.3f * SimInfo.TicksPerSecond;

        /// <summary>A number that grew for so long is done, and the next hit begins a new one. Otherwise a boss would have one for the whole fight.</summary>
        public const float LongestTicks = 30;

        private const float StaysTicks = 26, TotalTicks = 42, PopTicks = 5, GoesTicks = 4, Rises = 1.6f, Falls = 0.7f;
        private const float Wide = 460, High = 150, SignSize = 44, RowHigh = 118, MeetsAcross = 170, MeetsAcrossBig = 260, MeetsDown = 100;
        private static readonly int[] Rows = { 0, 1, -1 };

        private readonly Number[] _all = new Number[Most];
        private readonly Dictionary<int, long> _arts = new Dictionary<int, long>();
        private readonly Fight _fight;
        private readonly string _miss, _weak, _resisted, _noEffect;
        private readonly Func<string, string, float> _width;
        private FieldLayout? _layout;
        private int _born;
        private bool _isFitted;

        internal Numbers(Fight fight, FightWords words, Func<string, string, float> width)
        {
            _fight = fight;
            _width = width;
            (_miss, _weak, _resisted, _noEffect) = (words[TextIds.Miss], words[TextIds.Weak], words[TextIds.Resisted], words[TextIds.NoEffect]);
            for (var i = 0; i < Most; i++) _all[i] = new Number();
        }

        /// <summary>Puts them on this sheet, also those that stand there already. Until the first one they are only counted.</summary>
        internal void Fit(Sheet sheet)
        {
            for (var i = 0; i < Most; i++)
            {
                _all[i].Fit(sheet.Add("Hits/" + (i + 1), new Box(0, 0, Wide, High)));
                if (_all[i].IsOn) Paint(_all[i]);
            }
            _isFitted = true;
        }

        /// <summary>For tests: what stands there now, from the oldest on.</summary>
        public IEnumerable<(NumberKind Kind, int Target, long Sum, HitFlags Flags, Group Group)> Shown
        {
            get
            {
                var list = new List<Number>(_all);
                list.Sort((a, b) => a.Order.CompareTo(b.Order));
                foreach (var n in list)
                    if (n.IsOn) yield return (n.Kind, n.Target, n.Sum, n.Flags, n.Group);
            }
        }

        /// <summary>After each tick of the sim.</summary>
        internal void Read(double now)
        {
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Type)
                {
                    case BattleEventType.ActionStarted:
                        if (e.Source >= 0 && !_fight.Figures[e.Source].IsEnemy && e.Kind >= (int)ActionSlot.Arts && e.Kind <= (int)ActionSlot.SuperArts) _arts[e.ActionSerial] = 0;
                        break;
                    case BattleEventType.ActionFinished:
                    case BattleEventType.ActionCancelled:
                        if (!_arts.TryGetValue(e.ActionSerial, out var total)) break;
                        _arts.Remove(e.ActionSerial);
                        if (total > 0) Show(NumberKind.Total, e.Target >= 0 ? e.Target : e.Source, total, HitFlags.None, now);
                        break;
                    case BattleEventType.Hit when e.Target >= 0:
                        if ((e.Flags & HitFlags.Missed) != 0) Show(NumberKind.Missed, e.Target, 0, HitFlags.Missed, now);
                        else if (e.Amount > 0 || (e.Flags & HitFlags.Immune) != 0) Show(KindOn(e.Target), e.Target, e.Amount, e.Flags, now);
                        if (_arts.TryGetValue(e.ActionSerial, out var sum)) _arts[e.ActionSerial] = sum + e.Amount;
                        break;
                    case BattleEventType.DamageOverTime when e.Target >= 0 && e.Amount > 0:
                        Show(KindOn(e.Target), e.Target, e.Amount, HitFlags.None, now);
                        break;
                    case BattleEventType.Healed when e.Target >= 0 && e.Amount > 0:
                        Show(NumberKind.Healed, e.Target, e.Amount, HitFlags.None, now);
                        break;
                }
            }
        }

        /// <summary>For the overlay, and for tests that look at one number alone.</summary>
        /// <param name="taken">Where no number may lie now: the Arts Chain. Null: it is not there.</param>
        /// <param name="ring">The same for the ring that warns of the next great blow.</param>
        public void Draw(FieldLayout layout, double now, Box? taken = null, Box? ring = null)
        {
            _layout = layout;
            foreach (var n in _all)
            {
                if (!n.IsOn) continue;
                var age = (float)(now - n.Last);
                var stays = n.Kind == NumberKind.Total ? TotalTicks : StaysTicks;
                if (age >= stays)
                {
                    n.IsOn = n.Group.On = false;
                    continue;
                }
                var life = (float)(now - n.Born);
                var figure = _fight.Figures[n.Target];
                var place = _fight.PlaceOnGlass(layout, figure);
                // Healing rises, damage falls.
                var way = n.Kind == NumberKind.Healed ? -Rises * life : n.Kind == NumberKind.Total ? 0 : Falls * life;
                var y = place.HeadY + (figure.IsGiant ? place.Height * .3f : 0) - High * .55f + Rows[n.Aside] * RowHigh + way;
                n.Group.X = Math.Min(layout.Width - Wide + 90, Math.Max(-90, place.X - Wide / 2 + (n.Aside > 0 ? 46 : 0)));
                n.Group.Y = Math.Min(layout.BandBottom - High, Math.Max(90, n.Kind == NumberKind.Total ? layout.BandTop - High * 1.1f : y));
                var pop = age < PopTicks ? 1 - age / PopTicks : 0;
                // It goes by growing small and only a little thinner: the dark rim must hold as long as there is anything to read.
                var there = Math.Min(1, (stays - age) / GoesTicks);
                n.Group.Scale = (n.Kind == NumberKind.Total ? 1.3f : 1) * (1 + .35f * pop * pop) * (.55f + .45f * there);
                n.Group.Alpha = .75f + .25f * there;
                StayBelow(n.Group, taken, ring);
            }
            // In a crowd two can still meet, for figures walk: then the one that matters more, or is newer, can be read.
            foreach (var n in _all)
                foreach (var other in _all)
                {
                    if (!n.IsOn || !other.IsOn || !IsBefore(other, n)) continue;
                    if (Math.Abs(n.Group.X - other.Group.X) < (n.Big.On || other.Big.On ? MeetsAcrossBig : MeetsAcross) && Math.Abs(n.Group.Y - other.Group.Y) < MeetsDown) n.Group.Alpha = 0;
                }
        }

        /// <summary>Whatever would lie on one of these two goes right under it, and if that is the other one, under that too.</summary>
        internal static void StayBelow(Group group, Box? one, Box? other)
        {
            if (one is { } a) StayBelow(group, a);
            if (other is { } b) StayBelow(group, b);
            if (one is { } again) StayBelow(group, again);
        }

        private static void StayBelow(Group group, Box place)
        {
            float middle = group.Box.MiddleX + group.X, wide = group.Box.Width * group.Scale / 2, more = group.Box.Height * (group.Scale - 1) / 2;
            float top = group.Box.Y + group.Y - more, bottom = group.Box.Bottom + group.Y + more;
            if (middle + wide > place.X && middle - wide < place.Right && bottom > place.Y && top < place.Bottom) group.Y += place.Bottom - top;
        }

        private static bool IsBefore(Number a, Number b)
        {
            var (x, y) = (Weight(a.Kind, a.Flags), Weight(b.Kind, b.Flags));
            return x != y ? x > y : a.Order > b.Order;
        }

        private NumberKind KindOn(int target) => _fight.Figures[target].IsEnemy ? NumberKind.Dealt : NumberKind.Taken;

        /// <summary>A new number, or more on one that is there. For Read, and for tests that need a case the dice seldom give.</summary>
        public void Show(NumberKind kind, int target, long amount, HitFlags flags, double now)
        {
            Number? n = null;
            if (kind != NumberKind.Total)
                foreach (var old in _all)
                    if (old.IsOn && old.Kind == kind && old.Target == target && now - old.Last <= JoinTicks && now - old.Born < LongestTicks) n = old;
            if (n == null)
            {
                n = Free(Weight(kind, flags));
                if (n == null) return;
                var aside = kind == NumberKind.Total ? 0 : Row(n, target, _layout != null) is var free && free >= 0 ? free : Row(n, target, false);
                (n.IsOn, n.Kind, n.Target, n.Sum, n.Flags, n.Born, n.Order, n.Aside) = (true, kind, target, 0, HitFlags.None, now, ++_born, aside);
            }
            n.Sum += amount;
            n.Flags |= flags;
            n.Last = now;
            if (_isFitted) Paint(n);
        }

        /// <summary>
        /// A row of its own, so that no two numbers of one target lie on each other, and if there is one also none of a neighbor. All taken at
        /// the target: the oldest there has been read, and goes.
        /// </summary>
        private int Row(Number mine, int target, bool withNeighbors)
        {
            Number? oldest = null;
            for (var row = 0; row < Rows.Length; row++)
            {
                Number? there = null;
                foreach (var n in _all)
                    if (n.IsOn && n != mine && n.Kind != NumberKind.Total && (n.Target == target ? n.Aside == row : withNeighbors && LieTogether(target, row, n))) there = n;
                if (there == null) return row;
                if (oldest == null || there.Order < oldest.Order) oldest = there;
            }
            if (withNeighbors) return -1;
            oldest!.IsOn = false;
            if (_isFitted) oldest.Group.On = false;
            return oldest.Aside;
        }

        private bool LieTogether(int target, int row, Number other)
        {
            var (a, b) = (_fight.PlaceOnGlass(_layout!, _fight.Figures[target]), _fight.PlaceOnGlass(_layout!, _fight.Figures[other.Target]));
            return Math.Abs(a.X - b.X) < 200 && Math.Abs(a.HeadY + Rows[row] * RowHigh - b.HeadY - Rows[other.Aside] * RowHigh) < RowHigh * .8f;
        }

        /// <summary>A free one, or the least important that is no more important than the new one. Null: there is no room for it.</summary>
        private Number? Free(int weight)
        {
            Number? least = null;
            foreach (var n in _all)
            {
                if (!n.IsOn) return n;
                if (Weight(n.Kind, n.Flags) > weight) continue;
                if (least == null || Weight(n.Kind, n.Flags) < Weight(least.Kind, least.Flags) || (Weight(n.Kind, n.Flags) == Weight(least.Kind, least.Flags) && n.Order < least.Order)) least = n;
            }
            return least;
        }

        private static int Weight(NumberKind kind, HitFlags flags) =>
            kind == NumberKind.Total ? 3 : (flags & (HitFlags.SuperCritical | HitFlags.Critical)) != 0 ? 2 : kind == NumberKind.Missed ? 0 : 1;

        private void Paint(Number n)
        {
            var stars = (n.Flags & HitFlags.SuperCritical) != 0 ? 2 : (n.Flags & HitFlags.Critical) != 0 ? 1 : 0; // a super critical has both flags
            var isWeak = (n.Flags & HitFlags.ElementStrong) != 0;
            var isResisted = !isWeak && (n.Flags & HitFlags.ElementWeak) != 0;
            var word = n.Kind == NumberKind.Missed ? _miss : n.Sum == 0 ? _noEffect : isWeak ? _weak : isResisted ? _resisted : "";
            var isBig = n.Kind == NumberKind.Total || stars > 0;
            n.Group.On = true;
            n.Big.On = n.Sum > 0 && isBig;
            n.Small.On = n.Sum > 0 && !isBig && n.Kind != NumberKind.Healed;
            n.Green.On = n.Sum > 0 && n.Kind == NumberKind.Healed;
            if (n.Big.On) n.Big.Say(n.Sum, n.Kind == NumberKind.Taken ? "-" : "", stars == 2 ? "!!" : stars == 1 ? "!" : "");
            if (n.Small.On) n.Small.Say(n.Sum, n.Kind == NumberKind.Taken ? "-" : "");
            if (n.Green.On) n.Green.Say(n.Sum, "+");
            n.Small.WordColor = n.Big.WordColor = n.Kind == NumberKind.Taken ? "low" : "";
            n.Word.On = word.Length > 0;
            if (n.Word.On) n.Word.Say(word);

            // The signs and the word stand in the middle over the number.
            var signs = stars + (isWeak || isResisted ? 1 : 0);
            var wide = signs * SignSize + (word.Length > 0 ? _width(word, "label") + 8 : 0);
            var x = (Wide - wide) / 2;
            for (var i = 0; i < n.Signs.Length; i++)
            {
                n.Signs[i].On = i < signs;
                if (i >= signs) continue;
                n.Signs[i].Box = new Box(x + i * SignSize, 4, SignSize, SignSize);
                (n.Signs[i].Picture, n.Signs[i].Tint) = i < stars ? ("icon_star", "star") : isWeak ? ("icon_up", "sign_up") : ("icon_down", "sign_down");
            }
            if (n.Word.On) n.Word.Box = new Box(x + signs * SignSize + (signs > 0 ? 6 : 0), 4, _width(word, "label") + 4, SignSize);
        }

        private sealed class Number
        {
            public void Fit(Group group)
            {
                Group = group;
                group.On = false;
                for (var i = 0; i < Signs.Length; i++) Signs[i] = group.Picture("/Sign " + (i + 1), new Box(0, 0, SignSize, SignSize), "icon_star", "star", "box");
                Word = group.Word("/Word", new Box(0, 0, Wide, SignSize), "label", "left");
                var at = new Box(0, SignSize, Wide, High - SignSize);
                Big = group.Word("/Big", at, "hit");
                Small = group.Word("/Small", at, "hitSmall");
                Green = group.Word("/Healed", at, "healed");
            }

            public Group Group { get; private set; } = null!;
            public Mark[] Signs { get; } = new Mark[3];
            public Mark Word { get; private set; } = null!;
            public Mark Big { get; private set; } = null!;
            public Mark Small { get; private set; } = null!;
            public Mark Green { get; private set; } = null!;
            public bool IsOn;
            public NumberKind Kind;
            public int Target, Order, Aside;
            public long Sum;
            public HitFlags Flags;
            public double Born, Last;
        }
    }
}
