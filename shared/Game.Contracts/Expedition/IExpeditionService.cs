using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Heroes go to a place of the map, and some hours later a chest stands there. Only the clock of the server counts: no call takes a time.
    /// A hero on the way can fight, grow and change equipment as before; he only cannot be at two places.
    /// </summary>
    public interface IExpeditionService : IService<IExpeditionService>
    {
        UnaryResult<ExpeditionInfo> GetExpedition();

        /// <summary>The heroes leave now. What their chest will hold is fixed from this moment on.</summary>
        UnaryResult<ExpeditionInfo> SendHeroes(SendHeroesRequest request);

        /// <summary>Gives what is in the chest, once, and the place is free again.</summary>
        UnaryResult<OpenChestReply> OpenChest(OpenChestRequest request);
    }

    [MessagePackObject]
    public sealed class ExpeditionInfo
    {
        /// <summary>The time of the server for all of this.</summary>
        [Key(0)] public long NowMs { get; set; }

        /// <summary>In the order of the map.</summary>
        [Key(1)] public ExpeditionPlaceInfo[] Places { get; set; } = Array.Empty<ExpeditionPlaceInfo>();
    }

    [MessagePackObject]
    public sealed class ExpeditionPlaceInfo
    {
        [Key(0)] public string Id { get; set; } = "";

        /// <summary>The stage of the story that opens it.</summary>
        [Key(1)] public string After { get; set; } = "";

        [Key(2)] public bool Open { get; set; }

        /// <summary>So many heroes go, no fewer.</summary>
        [Key(3)] public int Heroes { get; set; }

        [Key(4)] public long AwayMs { get; set; }

        /// <summary>What the chest holds: of those who are under way, else of those who leave now.</summary>
        [Key(5)] public ItemCount[] Chest { get; set; } = Array.Empty<ItemCount>();

        /// <summary>Null: nobody is there.</summary>
        [Key(6)] public JourneyInfo? Journey { get; set; }
    }

    [MessagePackObject]
    public sealed class JourneyInfo
    {
        [Key(0)] public long LeftAtMs { get; set; }

        /// <summary>From here on the chest can be opened. It waits for as long as it takes.</summary>
        [Key(1)] public long BackAtMs { get; set; }

        /// <summary>Ids in the box, as they were sent. One that was used up since is still here.</summary>
        [Key(2)] public long[] UnitIds { get; set; } = Array.Empty<long>();

        /// <summary>The same heroes, by their ids in the config.</summary>
        [Key(3)] public string[] Units { get; set; } = Array.Empty<string>();
    }

    [MessagePackObject]
    public sealed class SendHeroesRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public string Place { get; set; } = "";

        /// <summary>Ids in the box, each once, exactly as many as the place asks for.</summary>
        [Key(2)] public long[] UnitIds { get; set; } = Array.Empty<long>();
    }

    [MessagePackObject]
    public sealed class OpenChestRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public string Place { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class OpenChestReply
    {
        [Key(0)] public Received Received { get; set; } = new Received();
        [Key(1)] public ExpeditionInfo Expedition { get; set; } = new ExpeditionInfo();
    }

    /// <summary>Nothing changed after any of these. For all but Locked the page is old: ask again.</summary>
    public static class ExpeditionErrorCodes
    {
        /// <summary>The stage that opens the place is not won.</summary>
        public const string Locked = "expedition_locked";

        /// <summary>Somebody is at this place already, or the chest still stands there.</summary>
        public const string Taken = "expedition_taken";

        /// <summary>One of the heroes is at another place.</summary>
        public const string HeroAway = "expedition_hero_away";

        /// <summary>They are still under way.</summary>
        public const string NotBack = "expedition_not_back";

        /// <summary>Nobody was sent there, or the chest was opened.</summary>
        public const string NoChest = "expedition_no_chest";
    }
}
