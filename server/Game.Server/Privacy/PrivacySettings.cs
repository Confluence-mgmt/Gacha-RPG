using System.ComponentModel.DataAnnotations;

namespace Game.Server.Privacy;

/// <summary>The "Privacy" section of the settings.</summary>
public sealed class PrivacySettings
{
    /// <summary>How often the job looks for accounts to delete.</summary>
    [Range(1, 1440)] public int DeletionEveryMinutes { get; set; } = 10;

    /// <summary>On each server. For the load, not for the game.</summary>
    [Range(1, 100)] public int ExportsAtOnce { get; set; } = 2;

    /// <summary>
    /// The header in which the load balancer says from which country a connection comes, for example CloudFront-Viewer-Country
    /// (docs.aws.amazon.com, "Add CloudFront request headers"). Only a balancer that overwrites what the phone sent. Empty: nobody
    /// says it, the country is unknown, and nothing random can be bought.
    /// </summary>
    public string CountryHeader { get; set; } = "";
}
