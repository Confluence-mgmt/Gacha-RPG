using Game.Menu;
using Game.Units;

namespace Game.AutoSettings
{
    /// <summary>What this feature brings: the page behind the button on the page of a hero.</summary>
    public static class UnitAutos
    {
        public static MenuPlace Place() => new MenuPlace(UnitPlaces.Auto, () => new AutoSettingsPage()) { Feature = "AutoSettings" };
    }
}
