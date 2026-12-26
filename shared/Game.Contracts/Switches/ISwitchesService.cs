using System;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// What is switched off right now, and what the players read about it. Ask after each login, when the app comes back to the
    /// front, and after a refusal with one of SwitchesErrorCodes. So nobody taps something first and hears then that it is closed.
    /// </summary>
    public interface ISwitchesService : IService<ISwitchesService>
    {
        /// <summary>Works during maintenance too, like the login and every other call that only reads.</summary>
        UnaryResult<GetSwitchesReply> GetSwitches();
    }

    [MessagePackObject]
    public sealed class GetSwitchesReply
    {
        /// <summary>The server's time. All times are in milliseconds since 1970, UTC. Count down from this one, never from the phone's clock.</summary>
        [Key(0)] public long NowMs { get; set; }

        /// <summary>Not null: maintenance. Show its text instead of everything that begins something. A battle that is open can still be finished or given up.</summary>
        [Key(1)] public SwitchedOff? Maintenance { get; set; }

        /// <summary>Everything else that is off. What is not in here works.</summary>
        [Key(2)] public SwitchedOff[] Off { get; set; } = Array.Empty<SwitchedOff>();
    }

    [MessagePackObject]
    public sealed class SwitchedOff
    {
        /// <summary>One of SwitchKinds.</summary>
        [Key(0)] public string Kind { get; set; } = "";

        /// <summary>For a feature its name, such as "Summon". For the others the id. Empty for maintenance.</summary>
        [Key(1)] public string Name { get; set; } = "";

        /// <summary>For the player, as it is. Written by the operator of the game, never markup.</summary>
        [Key(2)] public string Text { get; set; } = "";

        /// <summary>About when it will be over. Null: not known. It is a guess, nothing opens by itself then: ask again.</summary>
        [Key(3)] public long? UntilMs { get; set; }

        /// <summary>
        /// Comes with each refusal that has one of SwitchesErrorCodes, in the way of ShopsRefused. The request id is free again.
        /// </summary>
        public const string Trailer = "switched-off-bin";

        /// <summary>Null when the refusal has another reason.</summary>
        public static SwitchedOff? Of(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == Trailer) return MessagePackSerializer.Deserialize<SwitchedOff>(entry.ValueBytes);
            return null;
        }
    }

    public static class SwitchKinds
    {
        /// <summary>Maintenance.</summary>
        public const string All = "all";

        /// <summary>One part of the game, such as summoning.</summary>
        public const string Feature = "feature";

        /// <summary>An event with its stages and its shop.</summary>
        public const string Event = "event";

        public const string Shop = "shop";

        public const string Banner = "banner";
    }

    /// <summary>Any call that changes something can answer with these. Nothing changed, and nothing was charged.</summary>
    public static class SwitchesErrorCodes
    {
        /// <summary>The whole game, for maintenance.</summary>
        public const string Maintenance = "switches_maintenance";

        /// <summary>What this call belongs to. SwitchedOff says which part.</summary>
        public const string Off = "switches_off";
    }
}
