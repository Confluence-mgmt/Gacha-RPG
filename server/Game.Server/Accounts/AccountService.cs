using Game.Contracts;
using MagicOnion;
using MagicOnion.Server;
using Microsoft.AspNetCore.Authorization;

namespace Game.Server.Accounts;

public sealed class AccountService(AccountStore accounts) : ServiceBase<IAccountService>, IAccountService
{
    [AllowAnonymous]
    public async UnaryResult<LoginReply> Login(LoginRequest request) =>
        await accounts.LoginAsync(request, Context.CallContext.CancellationToken);
}
