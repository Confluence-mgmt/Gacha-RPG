using System.Globalization;
using Game.Config;
using Game.Server.Box;
using Game.Server.Wallet;
using Microsoft.AspNetCore.Mvc;

namespace Game.Server.Admin.Pages;

public sealed class NewGiftModel : AdminPage
{
    internal const int MostLines = 5;

    internal Guid Id { get; private set; } = Guid.NewGuid();

    internal string Whom { get; private set; } = "one";

    internal string? Typed { get; private set; }

    internal IReadOnlyList<string?> What { get; private set; } = [];

    internal IReadOnlyList<string?> Count { get; private set; } = [];

    internal string? Note { get; private set; }

    internal string SearchBy => string.Join(" or ", (string[])["the player's id", .. Game.Get<PlayerFinder>().By]);

    /// <summary>Everything the config knows, so nobody has to type a name.</summary>
    internal ILookup<string, (string Value, string Name)> Choices
    {
        get
        {
            var tables = Game.Get<GameConfig>().Tables;
            string[] goods = [WalletItems.Crystals, WalletItems.Gold, .. tables.CurrencyTable.All.Select(c => c.Id), .. tables.MaterialTable.All.Select(m => m.Id)];
            return goods.Distinct().Select(id => (Group: "Crystals, gold and materials", Kind: GiftKind.Goods, Id: id))
                .Concat(tables.UnitTable.All.Select(unit => (Group: "Units", Kind: GiftKind.Unit, unit.Id)))
                .Concat(tables.EquipmentTable.All.Select(item => (Group: "Equipment", Kind: GiftKind.Item, item.Id)))
                .ToLookup(choice => choice.Group, choice => ($"{choice.Kind}:{choice.Id}", choice.Id));
        }
    }

    internal string RecentToAll { get; private set; } = "";

    /// <summary>Null: it is not known yet which player.</summary>
    internal string? RecentToPlayer { get; private set; }

    public Task OnGetAsync() => ReadRecentAsync();

    /// <summary>From the page of a player.</summary>
    public Task OnPostForAsync(Guid player)
    {
        Typed = player.ToString();
        return ReadRecentAsync();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, string? whom, string? player, string?[]? what, string?[]? count, string? note)
    {
        (Whom, Typed, What, Count, Note) = (whom ?? "", player, what ?? [], count ?? [], note);
        var refused = await SendAsync(id);
        if (refused == null) return Redirect($"/Gift?id={id}");
        // The filled in form comes back. It keeps its id: if the first one did arrive after all, it still counts once.
        if (id != Guid.Empty && refused != "form_used") Id = id;
        Problem = AdminWords.Reason(refused);
        Response.StatusCode = StatusCodes.Status400BadRequest;
        await ReadRecentAsync();
        return Page();
    }

    private async Task ReadRecentAsync()
    {
        RecentToAll = AdminWords.Recent(await Job.RecentAsync(null, Cancel));
        if (await Game.Get<PlayerFinder>().FindAsync(Typed, Cancel) is { } player) RecentToPlayer = AdminWords.Recent(await Job.RecentAsync(player, Cancel));
    }

    private async Task<string?> SendAsync(Guid id)
    {
        if (!ModelState.IsValid || ReadLines() is not { } lines)
        {
            await Job.RecordAsync(Who, new("gift.order", "bad_form"));
            return "bad_form";
        }
        // Null means everybody, so it is only ever said on purpose: whoever is not found becomes nobody.
        Guid? player = Whom == "all" ? null : Whom == "one" ? await Game.Get<PlayerFinder>().FindAsync(Typed, Cancel) ?? Guid.Empty : Guid.Empty;
        return await Job.OrderAsync(Who, new(id, player, lines, Note?.Trim() ?? ""));
    }

    /// <returns>Null: a line is only half filled in, or has no number.</returns>
    private GiftLine[]? ReadLines()
    {
        if (What.Count > MostLines || Count.Count != What.Count) return null;
        var lines = new List<GiftLine>();
        foreach (var (what, count) in What.Zip(Count))
        {
            if (string.IsNullOrWhiteSpace(what) && string.IsNullOrWhiteSpace(count)) continue;
            if (what?.Split(':', 2) is not [var kind, var id] || !Enum.GetNames<GiftKind>().Contains(kind)) return null;
            if (!long.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) return null;
            lines.Add(new(Enum.Parse<GiftKind>(kind), id, number));
        }
        return [.. lines];
    }
}
