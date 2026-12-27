using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Getting an account back on a new phone. Needs no session. The phone first makes a new device secret, as for a guest, and keeps
    /// it safe before it calls SignIn: from the answer on it is a way into the account, and Login works with it.
    /// </summary>
    public interface ISignInService : IService<ISignInService>
    {
        /// <summary>A one-time number for one sign-in of this phone.</summary>
        UnaryResult<SignInNumber> BeginSignIn(BeginSignInRequest request);

        /// <summary>
        /// Opens the account of a proven login on this phone. Found is false when the login has no account: then nothing was made,
        /// and the app goes on as a guest. To link the login to that guest needs a new number.
        /// No answer came: repeat the same request. If that ends with linking_number_over or linking_not_proven, begin again with the
        /// same device secret.
        /// A repeat gets the first answer again. If another phone has signed this one out meanwhile, the session in it is over: the next call
        /// ends with not_logged_in. Then do not call Login, which would make a new guest with this secret, but begin a new sign-in.
        /// </summary>
        UnaryResult<SignInReply> SignIn(SignInRequest request);
    }

    [MessagePackObject]
    public sealed class BeginSignInRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public LoginProvider Provider { get; set; }

        /// <summary>The secret that will be in SignInRequest. The number is good for this one only.</summary>
        [Key(2)] public byte[] DeviceSecret { get; set; } = Array.Empty<byte>();
    }

    [MessagePackObject]
    public sealed class SignInRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>As in LoginRequest: 32 random bytes that this phone made. Not that of a guest account it already has.</summary>
        [Key(1)] public byte[] DeviceSecret { get; set; } = Array.Empty<byte>();

        [Key(2)] public LoginProof Login { get; set; } = new LoginProof();

        /// <summary>The age band that this phone remembers, if any. It can only make the account younger.</summary>
        [Key(3)] public PlayerAgeBand? PhoneSays { get; set; }
    }

    [MessagePackObject]
    public sealed class SignInReply
    {
        [Key(0)] public bool Found { get; set; }

        /// <summary>As after a Login. Null when nothing was found.</summary>
        [Key(1)] public LoginReply? Session { get; set; }
    }
}
