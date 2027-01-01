using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.RoomScreens;
using Game.UiKit;

namespace Game.RaidScreens
{
    /// <summary>What this feature brings, and what its pages say in the same way.</summary>
    public static class RaidPlaces
    {
        public const string Id = "Raid";
        private const string Feature = "WeeklyRaid";

        /// <summary>Only to ask the menus what is missing: its button would be dull with this.</summary>
        private static readonly MenuPlace Play = new MenuPlace(Id, () => new RaidPage()) { Feature = Feature, Needs = Contracts.Unlock.WeeklyRaid };

        /// <summary>Everybody may look at the ranking, also who cannot play it yet. So there is no Needs, and the page says what is missing.</summary>
        public static MenuPlace Raid() => new MenuPlace(Id, () => new RaidPage()) { Feature = Feature };

        /// <summary>Why it cannot be played now. What the menus know in detail, such as the rank that is missing, stands before the code of the server.</summary>
        public static void Refuse(MenuDesk desk, string code)
        {
            if (code == ProgressErrorCodes.FeatureLocked && desk.WhyNot(Play) is { } why) desk.Open(new MessagePopUp(why.Title, why.Text, desk.Words.Text(Menu.TextIds.Close)));
            else RoomPlaces.Refuse(desk, code, null, true);
        }

        /// <summary>
        /// The painted boss of a raid, by his element, until each has drawings of his own (T-033): fire burns, iron and stone stand in armor, and of all others only the face is seen in the smoke.
        /// The pictures: Paint~/raid.py.
        /// </summary>
        public static string Picture(MenuDesk desk, string raid) =>
            Stages.Row(desk, RoomPlaces.StageOf(desk, raid)) is { } stage ? Stages.ElementOfGiant(desk, stage) switch { "fire" => "raid_boss_fire", "earth" => "raid_boss_iron", "dark" => "raid_boss_iron", _ => "raid_boss_face" } : "raid_boss_face";

        /// <summary>A row that is on its way.</summary>
        internal static Element Coming(int row, Box at) => Make.Part("Coming " + row, "list-row", "list", at.X, at.Y, at.Width, at.Height, e => (e.Text, e.State) = ("", State.Loading));
    }
}
