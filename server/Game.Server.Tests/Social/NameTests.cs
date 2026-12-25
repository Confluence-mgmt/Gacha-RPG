using Game.Server.Social;
using static Game.Server.Tests.Social.SocialSamples;

namespace Game.Server.Tests.Social;

public sealed class NameTests
{
    private static readonly NameFilter Names = new(SpecNames);

    /// <summary>"blorp", "morn", "zibbel" and, only as a whole word, "wozz" stand for rude words.</summary>
    [Theory]
    [InlineData("blorp")]
    [InlineData("xXBlOrPXx")]
    [InlineData("\uFF22\uFF2C\uFF2F\uFF32\uFF30")] // wide
    [InlineData("\U0001D401\U0001D40B\U0001D40E\U0001D411\U0001D40F")] // bold, for mathematics
    [InlineData("\u24D1\u24DB\u24DE\u24E1\u24DF")] // in circles
    [InlineData("b l o r p")]
    [InlineData("b\u00A0l\u3000o\u2003r p")] // spaces of other widths
    [InlineData("b.l-o_r'p")]
    [InlineData("bl0rp")]
    [InlineData("8lorp")]
    [InlineData("b1orp")]
    [InlineData("bIorp")] // a big i
    [InlineData("bllooorrpp")]
    [InlineData("bl\u00F3rp")] // accents
    [InlineData("blo\u0301rp")]
    [InlineData("bl\u00F8rp")]
    [InlineData("b\u0142orp")]
    [InlineData("blor\u00FE")]
    [InlineData("rnorn")] // r and n for m
    [InlineData("mom")]
    [InlineData("zibbel")]
    [InlineData("z1BBB3L")]
    [InlineData("vvozz")] // two v for w
    [InlineData("w o z z")]
    [InlineData("the wozz")]
    [InlineData("Mr.W0zzz.")]
    [InlineData("so wozz")]
    [InlineData("Snow wozz")]
    [InlineData("wozz zoo")]
    [InlineData("w 0zz")]
    public void Filter(string name) => Names.Check(name).Refused(NameRefusal.BadWord);

    /// <summary>A short word inside of a harmless one, and fewer letters than in the bad word.</summary>
    [Theory]
    [InlineData("Swozzle")]
    [InlineData("wozzle")]
    [InlineData("Twozz")]
    [InlineData("woz")]
    [InlineData("zibel")]
    [InlineData("blor")]
    [InlineData("wo zza")]
    public void HarmlessNamesPass(string name) => Assert.Equal((null, name), (Names.Check(name).Refused, Names.Check(name).Name));

    [Theory]
    [InlineData("Bob", "Bob", "bob")]
    [InlineData("  The   Red\u3000Fox ", "The Red Fox", "theredfox")]
    [InlineData("\uFF26\uFF4F\uFF58\uFF11", "Fox1", "foxl")]
    [InlineData("Zoe\u0308", "Zo\u00EB", "zoe")]
    [InlineData("Stra\u00DFe", "Stra\u00DFe", "strasse")]
    [InlineData("\u0110\u1EB7ng", "\u0110\u1EB7ng", "dang")]
    [InlineData("\u0130nce", "\u0130nce", "lnce")]
    [InlineData("O'Neil-5", "O'Neil-5", "onell5")]
    [InlineData("\u00C6gir", "\u00C6gir", "aeglr")]
    [InlineData("\uFB01sh", "fish", "flsh")] // one sign for "fi"
    public void GoodNamesAreMadePlain(string sent, string name, string key) => Assert.Equal(new NameAnswer(null, name, key), Names.Check(sent));

    /// <summary>So nobody can found a second guild that looks like the first.</summary>
    [Theory]
    [InlineData("Night Owls", "NIGHT 0WLS")]
    [InlineData("Night Owls", "N1ght.Ow\u0131s")]
    [InlineData("Night Owls", "Nightowls")]
    [InlineData("Night Owls", "N\u00EFght \u00D8wls")]
    [InlineData("Night Owls", "Night Ovvls")]
    [InlineData("Storm", "Storrn")]
    public void WhatLooksAlikeHasOneKey(string first, string second) => Assert.Equal(Names.Check(first).Key, Names.Check(second).Key);

    [Fact]
    public void OtherNamesHaveOtherKeys() => Assert.Equal(4, new[] { "Wolf 5", "Wolfs", "Wolf", "Wolf 3" }.Select(name => Names.Check(name).Key).Distinct().Count());

    [Theory]
    [InlineData("bl\u200Borp")] // no width
    [InlineData("Fox\u200D")]
    [InlineData("Fox\uFEFF")]
    [InlineData("Fox\u00AD")] // soft hyphen
    [InlineData("\u202Eprolb")] // right to left
    [InlineData("\u2067Fox")]
    [InlineData("\u200FFox")]
    [InlineData("Fox\nRed")]
    [InlineData("Fox\tRed")]
    [InlineData("Fox\u0000")]
    [InlineData("Fox\u2028")]
    [InlineData("Fox\U000E0041")] // a tag
    public void HiddenSigns(string name) => Names.Check(name).Refused(NameRefusal.HiddenSign);

    [Theory]
    [InlineData("bl\u043Erp")] // a Cyrillic o
    [InlineData("\u0421\u043E\u0441\u043E")] // Cyrillic only, looks like Latin
    [InlineData("F\u03BFx")] // a Greek o
    [InlineData("\u0262\u0280\u1D07y")] // small capitals
    [InlineData("F\u0254x")]
    [InlineData("\u3164\u3164\u3164")] // a filler that shows nothing
    [InlineData("Fox\uFE0F")] // variation selector
    [InlineData("Fox\u034F")] // grapheme joiner
    [InlineData("F\u0338\u0321\u0322ox")] // strokes on top of each other
    [InlineData("Fox!")]
    [InlineData("Fox\u0663")] // an Arabic digit
    [InlineData("Fox\U0001F98A")]
    [InlineData("Fox\uFFFD")]
    [InlineData("Fox\uFFFF")]
    [InlineData("Fox\u00BD")]
    public void OtherSigns(string name) => Names.Check(name).Refused(NameRefusal.SignNotAllowed);

    /// <summary>Not as test data: the test runner could not write it down.</summary>
    [Fact]
    public void HalfASignIsNoCrash()
    {
        foreach (var half in new[] { "Fox" + (char)0xD83E, (char)0xDD8A + "Fox", "\uDD8A\uD83E" + "Fox" }) Names.Check(half).Refused(NameRefusal.SignNotAllowed);
    }

    [Fact]
    public void Lengths()
    {
        foreach (var name in new[] { null, "", "   ", "ab", "a.b", "...", "- ' -", " a  b " }) Names.Check(name).Refused(NameRefusal.TooShort);
        Assert.Null(Names.Check("abc").Refused);
        Assert.Null(Names.Check(new string('c', 16)).Refused);
        Names.Check(new string('c', 17)).Refused(NameRefusal.TooLong);
        // Wide letters have three bytes each: 16 of them are just right.
        Assert.Equal(new string('C', 16), Names.Check(new string('\uFF23', 16)).Name);
        Names.Check(new string('\uFF23', 16) + " ").Refused(NameRefusal.TooLong);
        // Hidden signs in great number are not looked at one by one.
        Names.Check(new string('\u200B', 1_000_000)).Refused(NameRefusal.TooLong);

        // Three letters of three bytes: a fourth is too much, though it is short to the eye.
        var small = new NameFilter(new(1, 5, 9, "", []));
        small.Check("\u1EB7\u1EB7\u1EB7\u1EB7").Refused(NameRefusal.TooLong);
        Assert.Null(small.Check("\u1EB7\u1EB7\u1EB7").Refused);
        small.Check("abcdef").Refused(NameRefusal.TooLong);
        Assert.Null(small.Check("a").Refused);
        small.Check("a-b").Refused(NameRefusal.SignNotAllowed);
        Assert.Null(small.Check("blorp").Refused);
        // Eight bytes that become twelve, with eight letters.
        new NameFilter(new(1, 8, 8, "", [])).Check("\u01C6\u01C6\u01C6\u01C6").Refused(NameRefusal.TooLong);
        Assert.Null(new NameFilter(new(1, 8, 12, "", [])).Check("\u01C6\u01C6\u01C6\u01C6").Refused);
        // The one sign becomes two letters.
        new NameFilter(new(1, 2, 9, "", [])).Check("\uFB01s").Refused(NameRefusal.TooLong);
    }

    [Fact]
    public void ATextMayBeEmptyAndHaveOtherMarks()
    {
        var text = new NameFilter(new(0, 40, 90, ",!\u2019", [new("gnuff", false)]));
        Assert.Equal(new NameAnswer(null, "", ""), text.Check(null));
        Assert.Equal("Bob\u2019s guild, come in!", text.Check("Bob\u2019s guild, come in!").Name);
        text.Check("come in, g n,u ff").Refused(NameRefusal.BadWord);
    }
}
