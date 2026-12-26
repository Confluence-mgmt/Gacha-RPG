using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;

namespace Game.MenuPages
{
    /// <summary>What lies behind the last tab. Each is a place of its own, so that anybody can lead there: the guild house in the town leads to "Guild".</summary>
    public static class MenuPagesPlaces
    {
        public const string Player = "Player", Friends = "Friends", Options = "Options", AutoSell = "AutoSell", LoginRewards = "LoginRewards", Support = "Support", PersonalData = "PersonalData", Guild = "Guild";

        public static IReadOnlyList<MenuPlace> All() => new[]
        {
            new MenuPlace("Menu", () => new ColumnPage()) { Mark = LoginWaits },
            new MenuPlace(Player, () => new PlayerPage()),
            new MenuPlace(Friends, () => new FriendsPage()) { Feature = "Social", Needs = Unlock.Friends },
            new MenuPlace(Options, () => new OptionsPage()),
            new MenuPlace(AutoSell, () => new AutoSellPage()) { Feature = "Selling" },
            new MenuPlace(LoginRewards, () => new LoginRewardsPage()) { Feature = "Daily", Mark = LoginWaits },
            new MenuPlace(Support, () => new SupportPage()),
            new MenuPlace(PersonalData, () => new PersonalDataPage()), // never closed: it is the player's own
            new MenuPlace(Guild, () => new GuildPlacePage()) { Feature = "Guilds", Needs = Unlock.Guilds },
            new MenuPlace(MenuDesk.GonePlace, desk => { if (desk.Server.IsSignedOut) desk.Open(new GonePopUp()); }), // never said of an account that is there
        };

        private static string? LoginWaits(PlayerStore player) => player.Daily.Login.CanClaim ? "!" : null;
    }
}
