namespace Game.Motion
{
    /// <summary>
    /// Which drawing may follow which. Between two that are held there is always a short one: he is struck, he sinks, or he winds up before he strikes. So nobody sees
    /// him jump from one stance into another (docs/MOTION.md, "The data of an ability").
    /// </summary>
    public static class EnemyDrawings
    {
        /// <summary>Seconds a drawing stays at least. The film: struck .05 before he reels, .07 on the way back, sinking .10.</summary>
        public static float Least(EnemyDrawing drawing) => drawing == EnemyDrawing.Sink ? .1f : drawing == EnemyDrawing.Struck ? .05f : .04f;

        /// <summary>The next one on the way. The wanted one itself when it may follow at once.</summary>
        public static EnemyDrawing Next(EnemyDrawing from, EnemyDrawing to)
        {
            if (from == to) return to;
            // Upright is far from the ground, whichever way he goes.
            if (from == EnemyDrawing.Knee) return EnemyDrawing.Sink;
            switch (to)
            {
                case EnemyDrawing.Struck:
                case EnemyDrawing.Sink: return to;
                case EnemyDrawing.Knee: return from == EnemyDrawing.Sink ? to : EnemyDrawing.Sink;
                case EnemyDrawing.Punch: return from == EnemyDrawing.Windup ? to : Next(from, EnemyDrawing.Windup);
                case EnemyDrawing.Hurt: return from == EnemyDrawing.Struck ? to : EnemyDrawing.Struck;
                default: return from == EnemyDrawing.Struck || from == EnemyDrawing.Sink ? to : from == EnemyDrawing.Punch ? EnemyDrawing.Sink : EnemyDrawing.Struck;
            }
        }
    }
}
