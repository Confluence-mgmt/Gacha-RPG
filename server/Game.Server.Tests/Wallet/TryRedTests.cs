namespace Game.Server.Tests.Wallet;

/// <summary>Only on the trial branch of T-072: the check must be red.</summary>
public sealed class TryRedTests
{
    [Fact]
    public void Red() => Assert.Fail("red on purpose");
}
