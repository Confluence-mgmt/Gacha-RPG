using Game.Contracts;
using Game.Menu;

namespace Game.Pass
{
    public static class PassPlaces
    {
        public const string Id = "Pass", Missions = "Missions";

        /// <summary>The round button on Home, at the place that Home keeps for it. Without a season, and with nothing left from the last one, there is none.</summary>
        public static MenuPlace Pass(PassWatch watch) => new MenuPlace(Id, () => new PassPage(watch))
        {
            Feature = "Pass",
            Needs = Unlock.DailyMissions, // points come from missions
            IsThere = () => watch.IsThere,
            Mark = _ => watch.Ready > 0 ? "!" : null,
        };
    }
}
