using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>
    /// One column of wide buttons. Its order is that of the reference. What the server does not have yet, such as gift codes, has no
    /// button, and neither has a place that this player does not have (MenuPlace.IsThere). The others close up: a hole between two groups looked like something that failed to load (T-250).
    /// </summary>
    public sealed class ColumnPage : MenuPage
    {
        public static readonly string[] Slots =
        {
            MenuPagesPlaces.Player, MenuPagesPlaces.Friends, MenuPagesPlaces.Help, MenuPagesPlaces.Options, MenuPagesPlaces.AutoSell, MenuPagesPlaces.LoginRewards, "Linking", "GiftCode",
            MenuPagesPlaces.Support, MenuPagesPlaces.PersonalData, "Purchases", "SpendingLimit", MenuPagesPlaces.Licences,
        };

        private const string Row = "Column/";

        public override string? Title => Desk.Words.Text(TextIds.Menu);
        public override bool HasBack => false;

        public override IEnumerable<Element> Parts()
        {
            var row = 0;
            for (var i = 0; i < Slots.Length; i++)
            {
                if (!(MenuPlaces.Find(Slots[i]) is { } place) || place.IsThere?.Invoke() == false) continue;
                yield return Make.Part(Row + Slots[i], "second-button", "list", 188, 563 + 190 * row++, 704, 166, e =>
                {
                    (e.Text, e.Role) = (Desk.Words.Text(TextIds.Column + place.Id.ToLowerInvariant()), "title");
                    Desk.Sign(e, place);
                });
            }
        }

        /// <summary>Which places there are and what waits there may be known only now.</summary>
        public override Task LoadAsync()
        {
            Show();
            return Task.CompletedTask;
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith(Row, StringComparison.Ordinal)) Desk.Go(id.Substring(Row.Length));
        }
    }
}
