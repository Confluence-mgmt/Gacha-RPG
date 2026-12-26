using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// arena.json, section 12.1. No default value may stand here either, see Economy.cs. Only the validator holds the numbers against each other.
namespace Game.Config
{
    /// <summary>
    /// The whole of arena.json, one row, because most lists have an order. The rank that opens the Arena is in the unlocks of
    /// stages.json, the hour at which a day and a season begin in missions.json.
    /// </summary>
    [MemoryTable("arena"), MessagePackObject(true)]
    public sealed record ArenaContent
    {
        public const string OnlyId = "arena";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public ArenaNumbers Rules { get; init; } = new ArenaNumbers();
        /// <summary>The lowest first, H to SS.</summary>
        public IReadOnlyList<ArenaRank> Ranks { get; init; } = new ArenaRank[0];
        public ArenaWins Wins { get; init; } = new ArenaWins();
        /// <summary>Once in the life of an account.</summary>
        public IReadOnlyList<Cost> FirstMaster { get; init; } = new Cost[0];
        /// <summary>At the end of a season, for who is still a Beginner.</summary>
        public IReadOnlyList<Cost> BeginnerSeason { get; init; } = new Cost[0];
        /// <summary>At the end of a season, for Masters. The first line that fits counts.</summary>
        public IReadOnlyList<ArenaPlace> Places { get; init; } = new ArenaPlace[0];
        /// <summary>How often the better one wins. The first line is for equals.</summary>
        public IReadOnlyList<ArenaExpected> Expected { get; init; } = new ArenaExpected[0];
        /// <summary>Teams of ours, from weak ones up to the strongest players.</summary>
        public IReadOnlyList<HouseTeam> House { get; init; } = new HouseTeam[0];
    }

    [MessagePackObject(true)]
    public sealed record ArenaNumbers
    {
        public int TeamSize { get; init; }
        public int StoredTries { get; init; }
        public int TryRegenMs { get; init; }
        /// <summary>A fight that is not reported by then is lost.</summary>
        public int FightMs { get; init; }
        public int BeginnerWins { get; init; }
        /// <summary>What is left of all damage in a fight, and of all healing.</summary>
        public int DamageBp { get; init; }
        public int HealingBp { get; init; }
        public int StartRating { get; init; }
        public int LowestRating { get; init; }
        /// <summary>The K of Elo: how much one fight can move.</summary>
        public int RatingStep { get; init; }
        public int ListSize { get; init; }
        /// <summary>A list can be asked for anew after this time, or after a fight.</summary>
        public int ListRestMs { get; init; }
        public long SameOpponentRestMs { get; init; }
        /// <summary>Who was not here for so long is not offered.</summary>
        public int MostIdleDays { get; init; }
        /// <summary>After so many lost defenses a player rests.</summary>
        public int MostLostDefenses { get; init; }
        public int LostDefenseRestMs { get; init; }
        /// <summary>A fair opponent, by the power of the player who asks.</summary>
        public int LowestPowerBp { get; init; }
        public int HighestPowerBp { get; init; }
        /// <summary>A fair opponent among Masters: ratings that lie this far apart or less.</summary>
        public int RatingRange { get; init; }
        /// <summary>With fewer wins in a season there is no reward for it.</summary>
        public int SeasonMinWins { get; init; }
        /// <summary>How many ranks a Fighter goes down at the end of a season. With 0 the badges stay too.</summary>
        public int RanksLostPerSeason { get; init; }
        /// <summary>How much of the distance to the start rating is left in a new season.</summary>
        public int RatingKeptBp { get; init; }
        public PowerWeights Power { get; init; } = new PowerWeights();
    }

    /// <summary>What one point of a stat adds to the power of a team, in 1/10,000.</summary>
    [MessagePackObject(true)]
    public sealed record PowerWeights
    {
        public int HpBp { get; init; }
        public int AtkBp { get; init; }
        public int DefBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record ArenaRank
    {
        public string Id { get; init; } = "";
        /// <summary>So many lead to the next rank.</summary>
        public int Badges { get; init; }
        /// <summary>Once in the life of an account.</summary>
        public IReadOnlyList<Cost> First { get; init; } = new Cost[0];
        /// <summary>At the end of a season.</summary>
        public IReadOnlyList<Cost> Season { get; init; } = new Cost[0];
    }

    /// <summary>For one win, by the class of who wins. The last two are for wins over teams of ours, in every class.</summary>
    [MessagePackObject(true)]
    public sealed record ArenaWins
    {
        public IReadOnlyList<Cost> Beginner { get; init; } = new Cost[0];
        public IReadOnlyList<Cost> Fighter { get; init; } = new Cost[0];
        public IReadOnlyList<Cost> Master { get; init; } = new Cost[0];
        public IReadOnlyList<Cost> House { get; init; } = new Cost[0];
        /// <summary>For one that is too weak to be fair.</summary>
        public IReadOnlyList<Cost> Weak { get; init; } = new Cost[0];
    }

    [MessagePackObject(true)]
    public sealed record ArenaPlace
    {
        /// <summary>Null: everybody.</summary>
        public int? UpTo { get; init; }
        /// <summary>So that the first of three players does not get what the first of thousands gets.</summary>
        public int MinRating { get; init; }
        public IReadOnlyList<Cost> Gives { get; init; } = new Cost[0];
    }

    [MessagePackObject(true)]
    public sealed record ArenaExpected
    {
        /// <summary>From this difference of the ratings on.</summary>
        public int From { get; init; }
        public int WinsBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record HouseTeam
    {
        public string Id { get; init; } = "";
        public IReadOnlyList<HouseUnit> Units { get; init; } = new HouseUnit[0];
    }

    /// <summary>Grown like a unit of a player. Its numbers are worked out from that.</summary>
    [MessagePackObject(true)]
    public sealed record HouseUnit
    {
        public string Unit { get; init; } = "";
        public Tier Tier { get; init; }
        public int Level { get; init; }
        public int Breaks { get; init; }
        /// <summary>One for each slot, or null.</summary>
        public IReadOnlyList<HouseItem?> Items { get; init; } = new HouseItem?[0];
    }

    [MessagePackObject(true)]
    public sealed record HouseItem
    {
        public string Id { get; init; } = "";
        public int Level { get; init; }
        public int Breaks { get; init; }
    }
}
