namespace Game.Sim
{
    public enum MovementStyle { Melee, Dash, Ranged, Float }

    public enum AreaShape { Single, Line, Box, All }

    /// <summary>What an attack covers. Sizes in 1/1000 of a field unit.</summary>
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

        /// <summary>1/1000 of a field unit for each tick.</summary>
        public int SpeedMilli { get; init; }
    }

    /// <summary>Movement numbers of the whole game: field size, distances of the ranged style, the switch for rows.</summary>
    public sealed record MovementRules
    {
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

        public void AddTo(ref StateHasher hash)
        {
            hash.Add(X);
            hash.Add(Y);
            hash.Add(HomeX);
            hash.Add(HomeY);
        }
    }
}
