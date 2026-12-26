using System.Collections.Generic;
using MasterMemory;
using MessagePack;

namespace Game.Config
{
    /// <summary>What a player needs for the next rank (ruling R56): player_ranks.json.</summary>
    [MemoryTable("player_ranks"), MessagePackObject(true)]
    public sealed record PlayerRankRules
    {
        public const string OnlyId = "player_ranks";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>For each point of energy that counts.</summary>
        public int XpPerEnergy { get; init; }
        /// <summary>From rank 1 to the last one, each beginning where the one before it ends.</summary>
        public IReadOnlyList<RankStretch> Stretches { get; init; } = new RankStretch[0];

        /// <summary>
        /// The XP for each step: the first is from rank 1 to 2, so there is one less than there are ranks. Only when there are no
        /// <see cref="Problems"/>.
        /// </summary>
        public IReadOnlyList<long> Needs()
        {
            var needs = new List<long>();
            foreach (var stretch in Stretches)
                for (var step = 0; step < stretch.To - stretch.From; step++) needs.Add(stretch.First + (long)stretch.More * step);
            return needs;
        }

        /// <summary>Why nobody can go up by this table. Empty: it is good.</summary>
        public IReadOnlyList<string> Problems()
        {
            var problems = new List<string>();
            if (XpPerEnergy < 1) problems.Add("xpPerEnergy is " + XpPerEnergy + ", so nobody would ever get XP");
            if (Stretches.Count == 0) problems.Add("there is no stretch, so there is no rank above 1");
            var at = 1;
            foreach (var stretch in Stretches)
            {
                if (stretch.From > at) problems.Add("there is a hole: nothing says what rank " + at + " needs to become rank " + (at + 1));
                if (stretch.From < at) problems.Add("the stretch from rank " + stretch.From + " begins before rank " + at + ", where the one before it ends");
                if (stretch.To <= stretch.From) problems.Add("the stretch from rank " + stretch.From + " to rank " + stretch.To + " leads nowhere");
                at = stretch.To;
            }
            if (problems.Count > 0) return problems; // the steps below would have the wrong numbers

            var before = 0L;
            var rank = 1;
            foreach (var need in Needs())
            {
                if (need < 1) problems.Add("rank " + rank + " needs " + need + " XP for the next one");
                if (need < before) problems.Add("rank " + rank + " needs " + need + " XP for the next one, less than the " + before + " of the rank before it");
                before = need;
                rank++;
            }
            return problems;
        }
    }

    /// <summary>The way from one rank to a later one.</summary>
    [MessagePackObject(true)]
    public sealed record RankStretch
    {
        public int From { get; init; }
        public int To { get; init; }
        /// <summary>The XP from rank From to the next one.</summary>
        public int First { get; init; }
        /// <summary>So much more for each step after that.</summary>
        public int More { get; init; }
    }
}
