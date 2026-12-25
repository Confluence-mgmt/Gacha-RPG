namespace Game.Sim
{
    /// <summary>Step 12.</summary>
    public sealed class HashStep : IHashStep
    {
        public void HashState(BattleContext ctx) => ctx.State.Hash = StateHasher.Of(ctx.State);
    }
}
