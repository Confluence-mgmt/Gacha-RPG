using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// What Auto does with each unit of the player (spec 6.9). The server keeps it, so every phone of the player has the same. A fight takes
    /// nothing from here by itself: whoever starts one asks, and sends what came along with the start.
    /// </summary>
    public interface IAutoSettingsService : IService<IAutoSettingsService>
    {
        /// <summary>Of some units, in the order asked for, or of all that have any.</summary>
        UnaryResult<GetAutoSettingsReply> GetAutoSettings(GetAutoSettingsRequest request);

        /// <summary>
        /// From now on. A fight that has begun goes on as it began. AutoSettingsErrorCodes.Changed when another phone was faster, and
        /// BattleErrorCodes.BadAuto for what no fight would take.
        /// </summary>
        UnaryResult<UnitAutoSettings> SaveAutoSettings(SaveAutoSettingsRequest request);
    }

    [MessagePackObject]
    public sealed class GetAutoSettingsRequest
    {
        public const int Most = 40;

        /// <summary>Up to Most ids in the box, each once. None: every unit for which something is saved, and no other.</summary>
        [Key(0)] public long[] UnitIds { get; set; } = Array.Empty<long>();
    }

    [MessagePackObject]
    public sealed class GetAutoSettingsReply
    {
        [Key(0)] public UnitAutoSettings[] Units { get; set; } = Array.Empty<UnitAutoSettings>();
    }

    [MessagePackObject]
    public sealed class UnitAutoSettings
    {
        [Key(0)] public long UnitId { get; set; }

        /// <summary>
        /// Fits into StartBattleRequest.Auto as it is. Null: as a new unit has it, because the player changed nothing, or because the config
        /// does not allow any more what was saved.
        /// </summary>
        [Key(1)] public BattleAuto? Auto { get; set; }

        /// <summary>Stands for what is saved now. Send it back with the next change of this unit, as it is.</summary>
        [Key(2)] public string Seen { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class SaveAutoSettingsRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public long UnitId { get; set; }

        /// <summary>All of it, also what the player did not touch. Null: as a new unit has it.</summary>
        [Key(2)] public BattleAuto? Auto { get; set; }

        /// <summary>UnitAutoSettings.Seen of what the player looked at. The whole of a unit is saved at once, so an old look would undo what another phone did.</summary>
        [Key(3)] public string Seen { get; set; } = "";
    }

    /// <summary>Nothing changed after any of these.</summary>
    public static class AutoSettingsErrorCodes
    {
        /// <summary>Another phone changed this unit since the look. Ask again and show how it is.</summary>
        public const string Changed = "auto_settings_changed";
    }
}
