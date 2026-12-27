using Game.Server.Privacy;
using Npgsql;

namespace Game.Server.AccountChoice;

/// <summary>
/// An account goes, and with it every choice that names it, its own and those of others. Two such accounts that go at one moment would each
/// hold a row that the other one wants. So all of them are locked first, in the order of their ids (server/README.md).
/// </summary>
internal sealed class ChoicesLeave : ILeavingAccount
{
    public string Ends => "account choices";

    public async Task GoesAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var hold = command("SELECT FROM account_choices WHERE player_id = @me OR other_id = @me ORDER BY login_id FOR UPDATE");
        await hold.ExecuteNonQueryAsync(cancel);
    }
}
