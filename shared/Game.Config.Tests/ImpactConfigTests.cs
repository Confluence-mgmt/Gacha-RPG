using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>impact.json: how a hit and a cut-in look (T-023).</summary>
public class ImpactConfigTests
{
    /// <summary>The table of design add-on 7.2, line by line.</summary>
    [Fact]
    public void HitsAreThoseOfTheAddOn()
    {
        var s = ConfigLoader.Load(Sample.Shipped).Impact!.Strikes;
        Assert.Equal([40, 80, 100, 150, 200, 600], new[] { s.Basic, s.Skill, s.Critical, s.Arts, s.Break, s.Last }.Select(k => k.FreezeMs));
        Assert.Equal([0, 150, 200, 280, 300, 200], new[] { s.Basic, s.Skill, s.Critical, s.Arts, s.Break, s.Last }.Select(k => k.ShakeMs));
        Assert.Equal([60, 60, 80, 100, 120], new[] { s.Basic, s.Skill, s.Critical, s.Arts, s.Break }.Select(k => k.FlashMs));
        Assert.Equal((6, 10, 15, 20), (s.Basic.SparksMin, s.Basic.SparksMax, s.Skill.SparksMin, s.Skill.SparksMax));
        Assert.Equal((300, 120, 300), (s.Critical.ZoomBp, s.Break.QuietMs, s.Arts.DarkMs));
        Assert.True(s.Skill.ShakeSize < s.Critical.ShakeSize && s.Critical.ShakeSize < s.Arts.ShakeSize && s.Skill.PushSize > 0 && s.Arts.FloorMs > 0 && s.Last.EdgeBp > 0);
    }

    [Theory]
    [InlineData("strikes.basic.freezeMs", 201, "freezeMs is above latestMs")]
    [InlineData("strikes.skill.sparksMin", 21, "sparksMin is above sparksMax")]
    [InlineData("flashes.perSecond", 4, "flashes.perSecond")]
    [InlineData("flashes.screenLayers", 3, "flashes.screenLayers")]
    [InlineData("cutIns.superArts.entryMs", 900, "is over before it has come and gone")]
    [InlineData("cutIns.waitingStopMs", 239, "would be cut off before it stands")]
    [InlineData("cutIns.arts.stillMs", -1, "stillMs")]
    [InlineData("comfort.flashBp", 10_001, "flashBp")]
    [InlineData("comfort.shakeBp", 10_001, "shakeBp")]
    [InlineData("cutIns.shortBp", 10_001, "shortBp")]
    [InlineData("cutIns.superArts.stillMs", 1001, "stillMs")]
    [InlineData("strikes.last.freezeMs", 1001, "freezeMs")]
    [InlineData("strikes.last.slowBp", 0, "strikes.last stands still for 600 ms, longer than latestMs")]
    [InlineData("strikes.last.sparksMin", 25, "strikes.last.sparksMin is above sparksMax")]
    [InlineData("strikes.break.slowBp", 10_001, "slowBp")]
    [InlineData("shakeStepMs", 0, "shakeStepMs")]
    [InlineData("strikes.arts.screenBp", 10_001, "screenBp")]
    [InlineData("strikes.last.edgeBp", 10_001, "edgeBp")]
    [InlineData("dark.artsBp", 10_001, "artsBp")]
    [InlineData("dark.strikeBp", 10_001, "strikeBp")]
    [InlineData("sound.pitchBp", 5001, "pitchBp")]
    [InlineData("sound.loudBp", 10_001, "loudBp")]
    [InlineData("flashes.wholePerSecond", 3, "wholePerSecond")]
    public void RefusesWhatNobodyCouldLookAt(string key, int value, string reason)
    {
        var problems = new ConfigValidator().Check(Sample.Change(Sample.Shipped, "impact", r => ((JValue)r.SelectToken("rules." + key)!).Value = value));
        Assert.Contains(problems, p => p.File == "impact" && p.Reason.Contains(reason));
    }

    [Fact]
    public void AnOlderVersionStaysReadable() => Assert.Null(ConfigLoader.Load(Sample.Shipped.With("impact", null)).Impact);
}
