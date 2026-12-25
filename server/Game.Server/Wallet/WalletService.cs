using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MagicOnion;
using Npgsql;

namespace Game.Server.Wallet;

public sealed class WalletService(NpgsqlDataSource database, ChangeHandler changes)
    : PlayerServiceBase<IWalletService>(changes), IWalletService
{
    public async UnaryResult<Balances> GetWallet()
    {
        await using var read = database.CreateCommand("SELECT item, amount FROM wallet WHERE player_id = @me AND amount > 0");
        read.Parameters.AddWithValue("me", PlayerId);
        return PlayerWallet.ToReply(await PlayerWallet.ReadAsync(read, Cancel));
    }
}
