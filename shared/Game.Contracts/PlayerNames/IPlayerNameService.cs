using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// The name that a player gives themselves. Two can have the same one, so show the number (Tag) beside it wherever players are told apart.
    /// Wherever another player comes in an answer there are Name and Tag. An empty Name: this player has none, so show the word "Player"
    /// in the language of the app, and the number. Nothing says why, because it may be a child.
    /// A name is text of somebody else, everywhere: show it as plain text, never as markup.
    /// </summary>
    public interface IPlayerNameService : IService<IPlayerNameService>
    {
        /// <summary>Everybody may see the own one.</summary>
        UnaryResult<MyNameReply> GetMyName();

        /// <summary>
        /// The first name, or another one. The first is free, also after support took one away. The one that is there already changes
        /// nothing and costs nothing. Beside PlayerNamesErrorCodes it may answer with PrivacyErrorCodes.NotForThisAccount: for a child.
        /// </summary>
        UnaryResult<MyNameReply> ChooseName(ChooseNameRequest request);
    }

    [MessagePackObject]
    public sealed class ChooseNameRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>As typed. How long it can be: player_names.json. The answer has it as it is shown, with single spaces.</summary>
        [Key(1)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class MyNameReply
    {
        /// <summary>Empty: none.</summary>
        [Key(0)] public string Name { get; set; } = "";

        /// <summary>The six digits by which others tell this player from another one of the same name. As FriendInfo.Tag.</summary>
        [Key(1)] public int Tag { get; set; }

        /// <summary>The code that ChooseName would refuse any other name with now. Null: another one can be chosen.</summary>
        [Key(2)] public string? Refused { get; set; }

        /// <summary>For PlayerNamesErrorCodes.TooSoon: when it is possible again. By the clock of the server, milliseconds since 1970, UTC. 0: now.</summary>
        [Key(3)] public long NextChangeAtMs { get; set; }

        [Key(4)] public long NowMs { get; set; }
    }

    /// <summary>Nothing changed.</summary>
    public static class PlayerNamesErrorCodes
    {
        /// <summary>Too few letters and digits. Also nothing at all, or only spaces.</summary>
        public const string TooShort = "player_names_too_short";

        public const string TooLong = "player_names_too_long";

        /// <summary>A sign that is not allowed, or one that nobody can see.</summary>
        public const string BadSign = "player_names_bad_sign";

        /// <summary>It could be a telephone number: no letter at all, or more digits than a name can have. How many: player_names.json.</summary>
        public const string TooManyDigits = "player_names_too_many_digits";

        /// <summary>This name is not possible. Do not guess why: the server never says which word it was.</summary>
        public const string NotPossible = "player_names_not_possible";

        /// <summary>MyNameReply.NextChangeAtMs says when.</summary>
        public const string TooSoon = "player_names_too_soon";
    }
}
