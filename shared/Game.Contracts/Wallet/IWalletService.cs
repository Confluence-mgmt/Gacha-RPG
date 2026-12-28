using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>What the player has of everything that is counted. Only reads: features change it as part of what they do.</summary>
    public interface IWalletService : IService<IWalletService>
    {
        /// <summary>Everything the player has more than zero of.</summary>
        UnaryResult<Balances> GetWallet();
    }

    /// <summary>
    /// How much there is now, never how much it changed. In the answer to a change, Items holds only what changed, also when it
    /// is now zero. The crystals are always there, paid and free apart.
    /// </summary>
    [MessagePackObject]
    public sealed class Balances
    {
        [Key(0)] public long CrystalsPaid { get; set; }

        [Key(1)] public long CrystalsFree { get; set; }

        [Key(2)] public ItemCount[] Items { get; set; } = Array.Empty<ItemCount>();

        /// <summary>
        /// Crystals that were spent before their purchase was refunded. While it is above zero there are no crystals, and every new
        /// one, earned or bought, pays this first. Nothing else makes a debt. Always there, like the crystals.
        /// </summary>
        [Key(3)] public long CrystalsOwed { get; set; }
    }

    [MessagePackObject]
    public sealed class ItemCount
    {
        /// <summary>The id of a currency or a material in the config.</summary>
        [Key(0)] public string Item { get; set; } = "";

        [Key(1)] public long Count { get; set; }
    }

    /// <summary>Codes that every call that costs something may answer with, beside those in ErrorCodes.</summary>
    public static class WalletErrorCodes
    {
        /// <summary>The player has too little of something. Nothing changed. Repeating it helps only once there is more.</summary>
        public const string NotEnough = "wallet_not_enough";
    }
}
