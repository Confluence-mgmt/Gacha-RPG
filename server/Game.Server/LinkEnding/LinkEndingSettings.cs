using System.ComponentModel.DataAnnotations;

namespace Game.Server.LinkEnding;

/// <summary>The "LinkEnding" section of the settings.</summary>
public sealed class LinkEndingSettings
{
    /// <summary>Apple or Google has so long for trading a code and ending the link together. Then the player is told how to do it by hand.</summary>
    [Range(1, 30)] public int PartnerSeconds { get; set; } = 8;
}
