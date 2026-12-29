using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;

namespace Game.MenuPages
{
    /// <summary>What lies behind the last tab. Each is a place of its own, so that anybody can lead there: the guild house in the town leads to "Guild".</summary>
    public static class MenuPagesPlaces
    {
        public const string Player = "Player", Friends = "Friends", Options = "Options", AutoSell = "AutoSell", LoginRewards = "LoginRewards", Support = "Support", PersonalData = "PersonalData", Guild = "Guild", Help = "Help", Licences = "Licences";

        /// <summary>The feature MoveAccount brings them: the page "Move the account", and the one that ends the links after a deletion.</summary>
        public const string Linking = "Linking", EndLinks = "EndLinks";

        public static IReadOnlyList<MenuPlace> All() => new[]
        {
            new MenuPlace("Menu", () => new ColumnPage()) { Mark = p => LoginWaits(p) ?? FriendsWait(p) ?? MenuPlaces.Find(Linking)?.Mark?.Invoke(p) },
            new MenuPlace(Player, () => new PlayerPage()),
            new MenuPlace(Friends, () => new FriendsPage()) { Feature = "Social", Needs = Unlock.Friends, Mark = FriendsWait },
            new MenuPlace(Options, () => new OptionsPage()),
            new MenuPlace(Help, () => new HelpPage()),
            new MenuPlace(Licences, () => new LicencesPage()),
            new MenuPlace(AutoSell, () => new AutoSellPage()) { Feature = "Selling" },
            new MenuPlace(LoginRewards, () => new LoginRewardsPage()) { Feature = "Daily", Mark = LoginWaits, Missions = new[] { "login" } },
            new MenuPlace(Support, () => new SupportPage()),
            new MenuPlace(PersonalData, () => new PersonalDataPage()), // never closed: it is the player's own
            new MenuPlace(Guild, () => new GuildPlacePage()) { Feature = "Guilds", Needs = Unlock.Guilds },
        };

        private static string? LoginWaits(PlayerStore player) => player.Daily.Login.CanClaim ? "!" : null;

        private static string? FriendsWait(PlayerStore player) => SocialPage.Many(Here.FriendsWait);
    }
}
