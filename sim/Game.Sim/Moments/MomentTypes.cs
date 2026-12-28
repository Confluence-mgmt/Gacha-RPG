using System;

namespace Game.Sim
{
    /// <summary>
    /// When something happens by itself. AllyFell: one of the same side fell while this unit stands. SelfFell: it fell itself. WasHit: a hit
    /// of an enemy did damage to it, also when a barrier took all of it; damage over time is no hit.
    /// </summary>
    public enum Moment { AllyFell, SelfFell, WasHit }

    /// <summary>A passive that is not always there but comes with a moment. Read only.</summary>
    public sealed record MomentConfig
    {
        public Moment When { get; init; }

        /// <summary>Once, however long the fight is: no wave, no fall and no Continue gives it back.</summary>
        public bool OncePerFight { get; init; }

        /// <summary>In this order. They need an end, as the effects of an action do.</summary>
        public EffectConfig[] Effects { get; init; } = Array.Empty<EffectConfig>();
    }

    /// <summary>What a unit remembers of its moments. Written by the flow only.</summary>
    public sealed class MomentState : IHashed
    {
        /// <summary>So many moments a unit can have: one bit of <see cref="Spent"/> for each.</summary>
        public const int Most = 64;

        /// <summary>Those with OncePerFight that have been, one bit for each place in UnitConfig.Moments.</summary>
        public long Spent;

        /// <summary>The numbers of the actions that have paid for WasHit already and may still strike again.</summary>
        public RefList<int> HitBy { get; } = new RefList<int>(4);

        public void AddTo(ref StateHasher hash)
        {
            // Only where it says something, so that every fight from before it was there keeps its hash.
            if (Spent == 0 && HitBy.Count == 0) return;
            hash.Add(Spent);
            hash.Add(HitBy.Count);
            for (int i = 0; i < HitBy.Count; i++) hash.Add(HitBy[i]);
        }
    }
}
