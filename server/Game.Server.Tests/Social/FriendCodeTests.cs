using System.Text.RegularExpressions;
using Game.Server.Social;

namespace Game.Server.Tests.Social;

public sealed class FriendCodeTests
{
    private const string Signs = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    /// <summary>
    /// Counted by hand: begin with 32, add the sign, take 32 off, double (0 counts as 32), take 33 off.
    /// One and seven zeros: 2, 4, 8, 16, 32, 31, 29, 25, and 33 - 25 = 8. Eight zeros: 31, 29, 25, 17, 1, 2, 4, 8, and 33 - 8 = 25, which is S.
    /// </summary>
    [Theory]
    [InlineData("10000000", '8')]
    [InlineData("00000000", 'S')]
    public void TheCheckSign(string code, char check) => Assert.Equal(code + check, FriendCode.WithCheck(code));

    [Fact]
    public void ReadsWhatPeopleType()
    {
        Assert.Equal("100000008", FriendCode.Read("100000008"));
        Assert.Equal("100000008", FriendCode.Read(" ioo-OOO oo8 "));
        Assert.Equal("100000008", FriendCode.Read("L00 000 008"));
        var random = FriendCode.WithCheck("ABCXYZ79");
        Assert.Equal(random, FriendCode.Read(random.ToLowerInvariant()));
        foreach (var wrong in new[] { null, "", " ", "10000000", "1000000088", "10000000U", "100000009", "10000000\u0668", "1000000\uFF108", new string(' ', 32) + "100000008" })
            Assert.Null(FriendCode.Read(wrong));
    }

    /// <summary>Every wrong sign is noticed, in every place.</summary>
    [Fact]
    public void EveryWrongSignIsNoticed()
    {
        for (var i = 0; i < 50; i++)
        {
            var code = FriendCode.New();
            for (var place = 0; place < code.Length; place++)
                foreach (var sign in Signs.Where(sign => sign != code[place])) Assert.Null(FriendCode.Read(code[..place] + sign + code[(place + 1)..]));
        }
    }

    [Fact]
    public void NewOnesAreRandomAndFitTheTable()
    {
        var codes = Enumerable.Range(0, 2_000).Select(_ => FriendCode.New()).ToArray();
        Assert.Equal(codes.Length, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches(new Regex("^[0-9A-HJKMNP-TV-Z]{9}$"), code));
        Assert.All(codes, code => Assert.Equal(code, FriendCode.Read(code)));
        // Each sign in each place: with 2,000 codes one that is missing has a chance of 1 in 10^25.
        for (var place = 0; place < 9; place++) Assert.Equal(32, codes.Select(code => code[place]).Distinct().Count());
    }
}
