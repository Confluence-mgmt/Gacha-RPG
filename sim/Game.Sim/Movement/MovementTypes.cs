namespace Game.Sim
{
    public enum MovementStyle { Melee, Dash, Ranged, Float }

    public enum AreaShape { Single, Line, Box, All }

    /// <summary>What an attack covers, centred on its target. Sizes in 1/1000 of a field unit. A line without a depth takes the rule's.</summary>
    public sealed record AreaSpec
    {
        public AreaShape Shape { get; init; }
        public int WidthMilli { get; init; }
        public int DepthMilli { get; init; }

        /// <summary>Units that float are not hit.</summary>
        public bool IsGround { get; init; }
    }

    /// <summary>How one unit moves.</summary>
    public sealed record MovementSpec
    {
        public MovementStyle Style { get; init; }

        /// <summary>1/1000 of a field unit for each tick, before MoveSpeedUp. A dash is the same walk with a high speed.</summary>
        public int SpeedMilli { get; init; }

        /// <summary>Half the width of its body across the field. 0: a point. Reach is measured from edge to edge, so nobody has to
        /// stand inside a giant boss.</summary>
        public int HalfWidthMilli { get; init; }
    }

    /// <summary>Movement numbers of the whole game: field size, distances of the ranged style, the switch for rows.</summary>
    public sealed record MovementRules
    {
        /// <summary>The field, in 1/1000 of a field unit. Nobody ever stands outside of it.</summary>
        public int FieldWidthMilli { get; init; }
        public int FieldDepthMilli { get; init; }

        /// <summary>False: rows are ignored, in distances and in areas. Only X counts.</summary>
        public bool DepthMatters { get; init; }

        /// <summary>The reach of melee and dash.</summary>
        public int MeleeReachMilli { get; init; }

        /// <summary>Ranged and float stay this far away. The larger one is also their reach.</summary>
        public int RangedHoldMinMilli { get; init; }
        public int RangedHoldMaxMilli { get; init; }

        /// <summary>How deep a line is, when its area does not say so itself.</summary>
        public int LineAreaDepthMilli { get; init; }
        public bool FloatIgnoresGroundAreas { get; init; }

        /// <summary>So many ticks after a push the unit is back where it was.</summary>
        public int PushRecoverTicks { get; init; }
    }

    /// <summary>Written by the movement module only. Others read the position. More fields of its own may follow.</summary>
    public sealed class MovementState : IHashed
    {
        /// <summary>Across the field, in 1/1000 of a field unit. Players start at small X, enemies at large X.</summary>
        public int X;

        /// <summary>Depth: the row.</summary>
        public int Y;

        /// <summary>Where it stands when it has nothing to do.</summary>
        public int HomeX;
        public int HomeY;

        /// <summary>It is sliding back after a push, up to and including this tick. Until then it goes nowhere else.</summary>
        public int RecoverUntil;

        /// <summary>Where it stood before the push.</summary>
        public int RecoverX;

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(X);
            hash.Add(Y);
            hash.Add(HomeX);
            hash.Add(HomeY);
            hash.Add(RecoverUntil);
            hash.Add(RecoverX);
        }
    }
}
