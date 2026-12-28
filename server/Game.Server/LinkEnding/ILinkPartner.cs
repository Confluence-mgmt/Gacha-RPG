using Game.Contracts;

namespace Game.Server.LinkEnding;

/// <summary>
/// Apple or Google, as whoever ends a link needs them. Each real one registers itself with AddSingleton&lt;ILinkPartner&gt;. Without it
/// nothing can be ended there from here, and the player is told how to do it by hand. None of these is ever called inside a change, or with
/// a connection to the database in hand. Whatever they throw means: nobody knows what happened, so the link counts as alive. README.md
/// says which addresses the real ones need.
/// </summary>
public interface ILinkPartner
{
    LoginProvider Provider { get; }

    /// <summary>Trades the code that the app brought.</summary>
    /// <returns>Null: the provider says that this code is not good, or not for our app.</returns>
    Task<TradedCode?> TradeAsync(string code, CancellationToken cancel);

    /// <summary>Ends the link at the provider. Comes back only when the provider said that it is done.</summary>
    Task RevokeAsync(TradedCode traded, CancellationToken cancel);
}

/// <summary>What a code brought. It lives in this one call and is written nowhere.</summary>
/// <param name="Subject">Whose login it is, from the identity token in the same answer. The code itself does not say it.</param>
/// <param name="SignedInAt">When that token was signed ("iat"), by the clock of the provider.</param>
/// <param name="Token">With this the link can be ended.</param>
public sealed record TradedCode(string Subject, DateTimeOffset SignedInAt, string Token)
{
    public override string ToString() => nameof(TradedCode);
}
