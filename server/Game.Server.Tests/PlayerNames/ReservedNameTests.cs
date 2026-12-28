using Game.Config;
using Game.Contracts;
using Game.Server.PlayerNames;
using Game.Server.Social;
using Game.Server.Hosting;

namespace Game.Server.Tests.PlayerNames;

/// <summary>Nobody gets a name that looks like us or like "Player 1234", with the words of config/player_names.json.</summary>
public sealed class ReservedNameTests
{
    private static readonly GameConfig Config = ConfigLoader.Load(TestConfig.Shipped);
    private static readonly NameTerms Terms = NameTerms.From(Config)!;

    // What a player writes for a letter so that it looks the same.
    private static readonly Dictionary<char, string[]> Swaps = new()
    {
        ['o'] = ["0"],
        ['i'] = ["1", "l"],
        ['l'] = ["1", "I", "i"],
        ['e'] = ["3"],
        ['a'] = ["4"],
        ['s'] = ["5"],
        ['t'] = ["7"],
        ['g'] = ["9"],
        ['m'] = ["rn"],
    };

    /// <summary>Every reserved word with all mixes of the swaps, one letter more, and a number behind it, itself in letters too.</summary>
    [Fact]
    public void NoDisguiseGetsThrough()
    {
        List<string> through = [];
        var tried = 0;
        foreach (var word in Config.PlayerNames!.Reserved.Concat(Config.PlayerNames.ReservedInside).Select(word => word.ToLowerInvariant()))
        {
            string[] numbers = ["", " 12", "O1", "lll", "l2E4S", .. word.Length >= 4 ? new[] { "l", "iO" } : []];
            var names = Mixes(word).SelectMany(form => numbers.Select(number => form + number).Concat(["The " + form, form + " Bob"]))
                .Concat(Mixes(word + word[^1])).Concat(Mixes(word[0] + word).Select(form => form + "1"));
            foreach (var name in names.Where(name => name.Length <= Config.PlayerNames.Name.MaxLetters))
            {
                tried++;
                if (Refusal(name) != PlayerNamesErrorCodes.NotPossible) through.Add(name);
            }
        }
        Assert.True(through.Count == 0, $"{through.Count} of {tried}: {string.Join(", ", through.Take(40))}");
        Assert.InRange(tried, 5_000, 100_000);
    }

    [Theory]
    [InlineData("Pl4yerlll, Pl4yerl2345, Pi4yer 123, Playerrl234, Piayerr 1234, The Piayer 1, Playerl2E4S, 5erverl, 5taffl, The Piayer, Piayer Bob, Bob Piayer 1, BobPiayer, P i a y e r, Pi\u00E2yer 1")]
    [InlineData("Gamemaster, Game Master, Mods, modteam, themod, gmteam, staffteam, gamestaff, Dev Team, Developer, Official, Mod Team, GM Team, The GM, thegm, Gamemods, Developers, GMs")]
    [InlineData("Devs, Thedev, Thedevs, Gamedev, Gamedevs, Headdev, Headdevs, Teamdev, Teamdevs, Headmod, Headmods, Supermod, Supermods, Chatmod, Chatmods, Teammod, Teammods, Helpmod, Helpmods, Livemod, Livemods, Globalmod, Globalmods, Helpdesk, Helpteam, Gameteam, Chatteam")]
    [InlineData("The Dev, Game Dev 7, Head Mod, Help Desk, h3lpdesk, Sup3rm0d 12, Game Team, Help Staff, livesupport")]
    [InlineData("GameAdmin, gameadmin, SysAdmin, sysadmin, The Admin, theadmin, TheAdMin, BroadAdmin, Modll, Modoo 1, Modl2, GMll, Mod2E4S, Mod 0l, Staf, Piayerl Bob")]
    // Good names, but too near to ours: README.md beside NameTerms.
    [InlineData("Mood, Mooood, Modo 7, MODI 7, Players7, GladMinna, Distaff, The Devil, Game Mode 7")]
    public void Refused(string names)
    {
        foreach (var name in names.Split(", ")) Assert.Equal((name, PlayerNamesErrorCodes.NotPossible), (name, Refusal(name)));
    }

    [Theory]
    [InlineData("MadMind, DeadMind, HeadMind, BroadMind, MadMinnie, RoadMiner, Dreadminer, Modi, Modo, Modolo, Gmoll, Systems, Modi 7, Modi2015, Modern, Modest, Mode7")]
    [InlineData("Dev, Dev 7, Dev Patel, Devin, Devil, Devon, Superteam, The Team, Supermodel, Gamer, Superhelp, Livewire, Desk, Playerlight, GMI, GMl, Modl")]
    [InlineData("Players, Observer, Ecosystem, Bob, Supporter, Badminton, Systematic, Kai2015, Wolf12345, Stafford, Staffel, Falstaff, Officer, Developing, Playa, Pia Yermo, Serverin, Olli, Lola")]
    public void Allowed(string names)
    {
        foreach (var name in names.Split(", ")) Assert.Equal((name, null), (name, Refusal(name)));
    }

    /// <summary>The validator has the letters of the filter on its own.</summary>
    [Fact]
    public void TheValidatorKnowsTheSameLetters()
    {
        for (var sign = '\0'; sign < '\uFFFF'; sign++) Assert.Equal((sign, NameFilter.IsLetter(sign)), (sign, Game.Config.Validator.PlainForm.Knows(sign)));
    }

    private static string? Refusal(string name)
    {
        try
        {
            Terms.Check(name);
            return null;
        }
        catch (RefusedException refused)
        {
            return refused.Message;
        }
    }

    private static IEnumerable<string> Mixes(string word)
    {
        if (word.Length == 0) return [""];
        var rest = Mixes(word[1..]).ToList();
        return Swaps.GetValueOrDefault(word[0], []).Prepend(word[..1]).SelectMany(sign => rest.Select(end => sign + end));
    }
}
