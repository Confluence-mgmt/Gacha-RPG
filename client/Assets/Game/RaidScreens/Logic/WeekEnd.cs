using System;
using Game.Contracts;
using Game.Menu;

namespace Game.RaidScreens
{
    /// <summary>
    /// When a page that stands open asks for the next boss. Not all phones in the same second: some time within the minute after the week, as the
    /// menus do it with a new day. And again as long as the answer still has the old week.
    /// </summary>
    internal sealed class WeekEnd
    {
        public const int AgainMs = 120_000;

        private readonly int _late = 1000 + new Random(Guid.NewGuid().GetHashCode()).Next(MenuDesk.DaySpread - 1000);
        private long _next = long.MaxValue;

        /// <summary>The server has answered.</summary>
        public void Heard(WeeklyRaidInfo info, DateTimeOffset now)
        {
            var at = now.ToUnixTimeMilliseconds();
            _next = info.EndsAtMs <= 0 ? long.MaxValue : info.EndsAtMs > at ? info.EndsAtMs + _late : at + AgainMs;
        }

        /// <summary>Once for each answer: when none comes the desk has said so.</summary>
        public bool IsDue(DateTimeOffset now)
        {
            if (now.ToUnixTimeMilliseconds() < _next) return false;
            _next = long.MaxValue;
            return true;
        }
    }
}
