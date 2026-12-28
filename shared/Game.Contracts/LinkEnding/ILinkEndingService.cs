using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Ending the link on the side of Apple or Google, for an account that is about to be deleted. The deletion never waits for it: first
    /// DeleteAccount, then this, and whatever goes wrong here the account goes all the same.
    /// </summary>
    public interface ILinkEndingService : IService<ILinkEndingService>
    {
        /// <summary>
        /// For each provider in DeletionInfo.EndsWithCode: open its window once more and send the authorization code that comes back. Our
        /// server trades it, ends the link and forgets it. The answer is the deletion as it is now, and DeletionInfo.LiveLinks says what is
        /// left. After a refusal with a code of LinkingErrorCodes show how to end it by hand (DeletionInfo.LiveLinks); trying again needs a new code.
        /// The login goes on opening this account until the account is gone, so the deletion can still be taken back.
        /// Without a running deletion: privacy_no_deletion.
        /// </summary>
        UnaryResult<DeletionInfo> EndLogin(EndLoginRequest request);
    }

    [MessagePackObject]
    public sealed class EndLoginRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public LoginProvider Provider { get; set; }

        /// <summary>
        /// The authorization code, unchanged. It is good once and for minutes. Keep it nowhere, also not among the requests that are sent again
        /// after a start of the app, and write it into no log. The server does neither.
        /// </summary>
        [Key(2)] public string Code { get; set; } = "";
    }
}
