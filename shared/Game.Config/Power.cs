using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// power.json: how strong a hero may be (docs/POWER_PLAN.md, ruling R82). No fight reads it. What a point is: config/README.md.
namespace Game.Config
{
    /// <summary>What a hero does in a team. Role in units.json is for his stats, this one for his budget.</summary>
    public enum PowerRole { Fighter, Breaker, Supporter, Healer, Tank, Debuffer }

    /// <summary>The list of part 4 of the plan: where a hero is best, and where poor.</summary>
    public enum FightKind { Short, Long, Waves, NoBreakBar, OnlyWhileBroken, HardHits, Wall, NoHealer, OneElement, OneDamageType, Ailments, Arena, Raid }

    /// <summary>What an entry in "over" may be about.</summary>
    public enum PowerLimit
    {
        Sum, Damage, Break, Gauge, Support, Survival, Price,
        KitEffects, SkillEffects, ArtsEffects, TrueArtsEffects, SuperArtsEffects,
        ArtsPower, TrueArtsPower, SuperArtsPower, Layers,
    }

    [MemoryTable("budget_rules"), MessagePackObject(true)]
    public sealed record BudgetRules
    {
        public const string OnlyId = "power";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>UTC. The worldwide launch, where year 0 begins. Null: it is not known yet, so all is year 0.</summary>
        public string? LaunchedAt { get; init; }
        public PowerCount Count { get; init; } = new PowerCount();
        /// <summary>A hero is held to the one he was made with, so a new one never turns an old hero red.</summary>
        public IReadOnlyList<PowerBudget> Budgets { get; init; } = new PowerBudget[0];
    }

    /// <summary>What one point of damage and break is, and what it is counted with.</summary>
    [MessagePackObject(true)]
    public sealed record PowerCount
    {
        public int GaugeMilliPerSecond { get; init; }
        /// <summary>One point is a share of what this attack does, along the curve of the damage formula. One for all, or a weak attack would count as much as a strong one.</summary>
        public int StandardAttack { get; init; }
        /// <summary>Of the enemy, for what ignores defense.</summary>
        public int StandardDefense { get; init; }
        /// <summary>So much of the standard attack a second is one point.</summary>
        public int DamagePointBp { get; init; }
        /// <summary>On top, when every button hits all enemies.</summary>
        public int WidePoints { get; init; }
        /// <summary>So much break a second is one point.</summary>
        public int BreakPoint { get; init; }
        /// <summary>1/1,000 of a point for each percent that a boss arrives with less.</summary>
        public int BarCutPointMilli { get; init; }
        /// <summary>What a bonus counts that is there only partly: in a state, against one race, or growing with lost health.</summary>
        public int PartlyBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record PowerBudget
    {
        public int Version { get; init; }
        /// <summary>The highest tier that players could reach when it was written.</summary>
        public Tier Era { get; init; }
        public IntRange Sum { get; init; } = new IntRange();
        public IntRange Star4Sum { get; init; } = new IntRange();
        /// <summary>The columns of a hero with 4 stars, as a share of those of his role.</summary>
        public int Star4ColumnBp { get; init; }
        /// <summary>The most of every column that the role does not name.</summary>
        public int OtherColumns { get; init; }
        /// <summary>The least of the column price. A drawback pays for strength only so far.</summary>
        public int LeastPrice { get; init; }
        public IReadOnlyList<PowerRoleLimits> Roles { get; init; } = new PowerRoleLimits[0];
        /// <summary>Sum and columns rise by this share of year 0 each year.</summary>
        public int YearBp { get; init; }
        public int KitEffects { get; init; }
        public int KitEffectsYear { get; init; }
        public int KitEffectsMost { get; init; }
        public int ButtonEffects { get; init; }
        /// <summary>So often a bonus of one row may add to itself.</summary>
        public int Layers { get; init; }
        public PowerTops TopsBp { get; init; } = new PowerTops();
    }

    /// <summary>The line of the launch in the span of combat.json. What lies above belongs to later years.</summary>
    [MessagePackObject(true)]
    public sealed record PowerTops
    {
        public int Arts { get; init; }
        public int TrueArts { get; init; }
        public int SuperArts { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record PowerRoleLimits
    {
        public PowerRole Role { get; init; }
        /// <summary>The roles of units.json that may have it.</summary>
        public IReadOnlyList<Role> Of { get; init; } = new Role[0];
        /// <summary>Null: the one for all others.</summary>
        public int? Damage { get; init; }
        public int? Break { get; init; }
        public int? Gauge { get; init; }
        public int? Support { get; init; }
        public int? Survival { get; init; }
        public int? Price { get; init; }
    }

    /// <summary>One line for each hero, with the id of units.json.</summary>
    [MemoryTable("hero_power"), MessagePackObject(true)]
    public sealed record HeroPower
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public PowerRole Role { get; init; }
        public PowerPoints Points { get; init; } = new PowerPoints();
        public Tier ReleaseEra { get; init; }
        public int BudgetVersion { get; init; }
        /// <summary>UTC. Null: with the launch, or without a day yet.</summary>
        public string? ReleasedAt { get; init; }
        public FightKind Best { get; init; }
        public FightKind Poor { get; init; }
        /// <summary>UTC. The last time that he was made stronger, up to the line of that year.</summary>
        public string? RaisedAt { get; init; }
        /// <summary>The older hero of his role in whose place he mostly stands. Null: nobody.</summary>
        public string? Replaces { get; init; }
        /// <summary>The fingerprint of the kit that the columns by hand were written for. Another kit needs another look.</summary>
        public string Kit { get; init; } = "";
        public IReadOnlyList<PowerOver> Over { get; init; } = new PowerOver[0];
    }

    [MessagePackObject(true)]
    public sealed record PowerPoints
    {
        /// <summary>Counted from the kit by the validator, as Break.</summary>
        public int Damage { get; init; }
        public int Break { get; init; }
        public int Gauge { get; init; }
        public int Support { get; init; }
        public int Survival { get; init; }
        /// <summary>Below 0: he pays, needs time or a condition. Above 0: he works without any thought.</summary>
        public int Price { get; init; }
    }

    /// <summary>A limit that this hero does not keep, on purpose.</summary>
    [MessagePackObject(true)]
    public sealed record PowerOver
    {
        public PowerLimit What { get; init; }
        /// <summary>The one row of skills.json or effects.json it excuses. Null where the limit is for the whole hero.</summary>
        public string? Row { get; init; }
        /// <summary>What he has now. Another value needs another look.</summary>
        public int Value { get; init; }
        /// <summary>From when on he has it.</summary>
        public Tier Era { get; init; }
        public string Reason { get; init; } = "";
    }
}
