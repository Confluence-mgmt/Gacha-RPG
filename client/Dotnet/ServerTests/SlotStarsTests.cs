using Game.Config;
using Game.Server.Equipment;
using Game.Units;

namespace Game.Client.ServerTests;

public sealed class SlotStarsTests
{
    /// <summary>T-225: the app says how many stars a place takes after the next limit breaks. For each hero, place and number of breaks that is what the server will say.</summary>
    [Fact]
    public void TheAppKnowsTheStarsOfTheServer()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "AGENTS.md"))) folder = Path.GetDirectoryName(folder)!;
        var config = ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(folder, "config")));
        var rules = EquipmentBook.Of(config).Rules;
        var full = config.Equipment!.SlotsFullAtBreaks;
        var cases =
            from unit in config.Tables.UnitTable.All
            from slot in unit.Slots
            from awakened in new[] { false, true }
            from breaks in Enumerable.Range(0, full + 3)
            let server = awakened ? (slot.StartAwakened ?? slot.Start, slot.MaxAwakened ?? slot.Max) : (slot.Start, slot.Max)
            select (rules.StarsOf(new UnitSlot(default, server.Item1, server.Item2), breaks), SlotStars.With(slot, awakened, breaks, full));
        Assert.True(cases.Count() > 300);
        Assert.All(cases, c => Assert.Equal(c.Item1, c.Item2));
    }
}
