using System;

namespace Game.Sim
{
    /// <summary>The sum a bonus is added to. Bonuses in one bucket add, buckets multiply.</summary>
    public enum DamageBucket { Atk, DamageDealt, DamageTaken }

    /// <summary>An attack of the first element is strong against a unit of the second.</summary>
    public readonly struct ElementPair
    {
        public ElementPair(Element attacker, Element target)
        {
            Attacker = attacker;
            Target = target;
        }

        public Element Attacker { get; }
        public Element Target { get; }
    }

    /// <summary>Damage numbers of the whole game: the curve, critical, element and broken factors.</summary>
    public sealed record DamageRules
    {
        /// <summary>attack = A x AttackScale / (AttackHalf + A).</summary>
        public int AttackScale { get; init; }
        public int AttackHalf { get; init; }

        /// <summary>defense = 1 - D / (DefenseHalf + D).</summary>
        public int DefenseHalf { get; init; }
        public int MinimumDamage { get; init; }

        public int CriticalBp { get; init; }
        public int SuperCriticalBp { get; init; }
        public bool CriticalIgnoresDefense { get; init; }
        public int CriticalChanceMinBp { get; init; }
        public int CriticalChanceMaxBp { get; init; }

        /// <summary>True: "critical damage up" adds to the critical value, 1.25 + 0.30. False: it multiplies, 1.25 x 1.30.</summary>
        public bool CriticalDamageUpAdds { get; init; }

        /// <summary>Does "critical damage up" work on a super critical too? Ruling R29.</summary>
        public bool CriticalDamageUpOnSuper { get; init; }

        /// <summary>The actions that "Arts damage up" makes stronger. Ruling R29.</summary>
        public ActionSlot[] ArtsDamageUpSlots { get; init; } = Array.Empty<ActionSlot>();
        public DamageBucket KillerBucket { get; init; }
        public int BrokenBp { get; init; }

        public int ElementAdvantageBp { get; init; }
        public int ElementDisadvantageBp { get; init; }
        public int ElementNeutralBp { get; init; }

        /// <summary>Who beats whom. The other way round is the disadvantage, unless that pair stands here too.</summary>
        public ElementPair[] ElementBeats { get; init; } = Array.Empty<ElementPair>();
    }
}
