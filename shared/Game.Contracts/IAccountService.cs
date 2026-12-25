using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    public interface IAccountService : IService<IAccountService>
    {
        /// <summary>
        /// Signs in with the secret this device made for itself. The first time, it makes a guest account. No form.
        /// A new login ends the session this device had before, so run one login at a time.
        /// </summary>
        UnaryResult<LoginReply> Login(LoginRequest request);
    }

    [MessagePackObject]
    public sealed class LoginRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>
        /// 32 bytes from a cryptographic random generator, made once and kept in the phone's secure storage.
        /// Whoever has it has the account. The server keeps only a hash.
        /// </summary>
        [Key(1)] public byte[] DeviceSecret { get; set; } = Array.Empty<byte>();
    }

    [MessagePackObject]
    public sealed class LoginReply
    {
        [Key(0)] public Guid PlayerId { get; set; }

        /// <summary>Goes with every other call as the header "authorization: Bearer (token)".</summary>
        [Key(1)] public string SessionToken { get; set; } = "";

        /// <summary>Server time in milliseconds since 1970, UTC.</summary>
        [Key(2)] public long SessionExpiresAtMs { get; set; }
    }
}
