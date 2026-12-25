using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

public class ConfigStoreTests
{
    private static readonly ConfigFiles Tuned = Sample.Changed("combat", r => r["rules"]!["damage"]!["brokenBp"] = 13000);

    private static ConfigStore NewStore() => new(new ConfigValidator());

    [Fact]
    public void BadUploadKeepsLastGood()
    {
        var store = NewStore();
        Assert.Null(store.Current);
        Assert.NotEmpty(store.Upload(Sample.Full.With("combat", "{}")));
        Assert.Null(store.Current);

        Assert.Empty(store.Upload(Sample.Full));
        var good = store.Current!;

        foreach (var bad in new[]
        {
            Sample.Full.With("combat", null),
            Sample.Full.With("combat", "not json"),
            Sample.Changed("combat", r => ((JObject)r["rules"]!["damage"]!).Remove("brokenBp")),
            Sample.Changed("units", r => r["units"]![0]!["skill"] = "s_gone"),
        })
        {
            Assert.NotEmpty(store.Upload(bad));
            Assert.Same(good, store.Current);
            Assert.Null(store.Get(bad.Version));
        }
    }

    [Fact]
    public void OldVersionStillLoads()
    {
        var store = NewStore();
        Assert.Empty(store.Upload(Sample.Full));
        Assert.Empty(store.Upload(Tuned));
        Assert.NotEqual(Sample.Full.Version, Tuned.Version);
        Assert.Equal(Tuned.Version, store.Current!.Version);
        Assert.Equal(13000, store.Current.Combat.Damage.BrokenBp);
        Assert.Equal(12500, store.Get(Sample.Full.Version)!.Combat.Damage.BrokenBp);
        Assert.Null(store.Get("unknown"));

        // After a restart the server gives an old version back from its database. The live one stays.
        var restarted = NewStore();
        Assert.Empty(restarted.Upload(Tuned));
        Assert.Equal(12500, restarted.Restore(Sample.Full).Combat.Damage.BrokenBp);
        Assert.Equal(Tuned.Version, restarted.Current!.Version);
        Assert.NotNull(restarted.Get(Sample.Full.Version));

        // Uploading an older config again is the way back.
        Assert.Empty(store.Upload(Sample.Full));
        Assert.Equal(12500, store.Current.Combat.Damage.BrokenBp);
    }

    [Fact]
    public void VersionFollowsContent()
    {
        var text = Sample.Full.Text("combat")!;
        Assert.Equal(Sample.Full.Version, Sample.Full.With("combat", text.Replace("\n", "\r\n")).Version);
        Assert.NotEqual(Sample.Full.Version, Sample.Full.With("combat", text + " ").Version);
    }
}
