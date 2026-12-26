using MagicOnion.Client;

namespace Game.Net
{
    /// <summary>
    /// MagicOnion writes the clients of every service in Game.Contracts into this class while it compiles. Without it they would
    /// be made while the game runs, and a phone does not allow that (IL2CPP).
    /// </summary>
    [MagicOnionClientGeneration(typeof(Game.Contracts.IAccountService), DisableAutoRegistration = true)]
    internal partial class MagicOnionClients
    {
    }
}
