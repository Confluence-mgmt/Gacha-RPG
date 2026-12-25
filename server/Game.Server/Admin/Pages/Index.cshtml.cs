namespace Game.Server.Admin.Pages;

public sealed class IndexModel : AdminPage
{
    private const int Newest = 20;

    internal IReadOnlyList<SavedGift> Gifts { get; private set; } = [];

    public async Task OnGetAsync() => Gifts = await Job.NewestAsync(Newest, Cancel);
}
