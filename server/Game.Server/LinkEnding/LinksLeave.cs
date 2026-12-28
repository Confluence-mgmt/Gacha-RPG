using Game.Server.Privacy;
using Npgsql;

namespace Game.Server.LinkEnding;

/// <summary>
/// An account goes, and with it its links. Somebody else may be taking over a login of it that has run out at this very moment, and then writes
/// down here that it was (link_left). So the links are held first: whoever was before us has committed, and what they wrote goes too.
/// </summary>
internal sealed class LinksLeave : ILeavingAccount
{
    public string Ends => "links";

    public async Task GoesAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var hold = command("SELECT FROM account_links WHERE player_id = @me ORDER BY id FOR UPDATE");
        await hold.ExecuteNonQueryAsync(cancel);
    }
}
