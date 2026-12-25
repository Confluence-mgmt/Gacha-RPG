namespace Game.Sim.Tests
{
    /// <summary>The spec's damage numbers for tests. Kit.Config uses them, so whole battles in tests have them too.</summary>
    public static class DamageTestRules
    {
        public static DamageRules Spec => new DamageRules
        {
            AttackScale = 700,
            AttackHalf = 3_500,
            DefenseHalf = 5_000,
            MinimumDamage = 1,
            CriticalBp = 12_500,
            SuperCriticalBp = 30_000,
            CriticalIgnoresDefense = true,
            CriticalChanceMinBp = 0,
            CriticalChanceMaxBp = 10_000,
            CriticalDamageUpAdds = true,
            CriticalDamageUpOnSuper = true,
            ArtsDamageUpSlots = new[] { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts },
            KillerBucket = DamageBucket.DamageDealt,
            BrokenBp = 12_500,
            ElementAdvantageBp = 12_000,
            ElementDisadvantageBp = 8_000,
            ElementNeutralBp = 10_000,
            ElementBeats = new[]
            {
                new ElementPair(Element.Fire, Element.Earth),
                new ElementPair(Element.Earth, Element.Water),
                new ElementPair(Element.Water, Element.Fire),
                new ElementPair(Element.Light, Element.Dark),
                new ElementPair(Element.Dark, Element.Light),
            },
        };
    }
}
