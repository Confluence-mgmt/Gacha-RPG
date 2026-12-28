using System.ComponentModel.DataAnnotations;

namespace Game.Server.LinkEnding;

/// <summary>The "LinkEnding" section of the settings.</summary>
public sealed class LinkEndingSettings
{
    /// <summary>
    /// Apple or Google has so long for trading a code, and as long again for ending the link. Then the player is told how to do it by hand. Both
    /// together stay below the 10 seconds that the app waits for an answer.
    /// </summary>
    [Range(1, 4)] public int PartnerSeconds { get; set; } = 4;
}
