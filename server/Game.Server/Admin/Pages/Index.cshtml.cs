using Game.Server.Switches;
using Npgsql;

namespace Game.Server.Admin.Pages;

public sealed class IndexModel : AdminPage
{
    private const int Newest = 20;

    internal IReadOnlyList<SavedGift> Gifts { get; private set; } = [];

    internal IReadOnlyList<OffTime> Off { get; private set; } = [];

    public async Task OnGetAsync() => (Gifts, Off) = (await Job.NewestAsync(Newest, Cancel), await SwitchStore.OffAsync(Game.Get<NpgsqlDataSource>().CreateCommand, Cancel));
}
