namespace Game.HandOver
{
    /// <summary>What the two native parts in Plugins/HandOver answer. Here and not beside them, so that dotnet can test it. A word that nobody knows is a fault, so that nobody waits for ever.</summary>
    public static class PhoneAnswers
    {
        /// <summary>From HandOverActivity.java.</summary>
        public static WindowSays FromAndroid(string? word) => word switch
        {
            "" => WindowSays.Nothing,
            "open" => WindowSays.Open,
            "kept" => WindowSays.Kept,
            "cancelled" => WindowSays.Cancelled,
            "full" => WindowSays.NoRoom,
            _ => WindowSays.Failed,
        };

        /// <summary>From HandOver.mm.</summary>
        public static WindowSays FromApple(int number) => number switch
        {
            0 => WindowSays.Nothing,
            1 => WindowSays.Open,
            2 => WindowSays.Kept,
            3 => WindowSays.Cancelled,
            _ => WindowSays.Failed,
        };
    }
}
