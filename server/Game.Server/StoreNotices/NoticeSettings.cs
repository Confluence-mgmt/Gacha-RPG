using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.RegularExpressions;
using Game.Server.StoreApple;
using Game.Server.StoreGoogle;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreNotices;

/// <summary>The "StoreNotices" section of the settings. How they are filled: README.md.</summary>
public sealed partial class NoticeSettings
{
    /// <summary>Of the door for Apple. Null: there is none, and only the job hears of what Apple says. 0: any free one.</summary>
    [Range(0, 65535)] public int? ApplePort { get; set; }

    /// <summary>On which address of this machine it listens. The program that has the certificate stands in front of it.</summary>
    public string AppleAddress { get; set; } = "127.0.0.1";

    /// <summary>At each of the two paths of the door, for everybody together, forged ones too. What is above that is refused, and about a purchase Apple sends it again an hour later.</summary>
    [Range(1, 10_000)] public int AppleNoticesPerSecond { get; set; } = 50;

    /// <summary>Where Google's notices wait for us: projects/NAME/subscriptions/NAME. Empty: only the job hears of what Google says.</summary>
    public string GoogleSubscription { get; set; } = "";

    /// <summary>How often the job asks the stores for what we missed. Google keeps a purchase that it was not told of for three days.</summary>
    [Range(1, 24)] public int CatchUpHours { get; set; } = 6;

    internal sealed class Check(IOptions<AppleSettings> apple, IOptions<GoogleSettings> google) : IValidateOptions<NoticeSettings>
    {
        public ValidateOptionsResult Validate(string? name, NoticeSettings settings)
        {
            var problems = new List<string>();
            if (!IPAddress.TryParse(settings.AppleAddress, out _)) problems.Add("StoreNotices:AppleAddress must be an IP address");
            if (settings.ApplePort != null && !apple.Value.IsOn) problems.Add("StoreNotices:ApplePort opens a door for Apple, and without the StoreApple settings nothing that comes in can be checked");
            if (settings.GoogleSubscription.Length > 0)
            {
                if (!Subscription().IsMatch(settings.GoogleSubscription)) problems.Add("StoreNotices:GoogleSubscription must be the whole name, projects/NAME/subscriptions/NAME");
                if (google.Value.IsOff) problems.Add("StoreNotices:GoogleSubscription needs the StoreGoogle settings: the same service account fetches the notices");
            }
            return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
        }
    }

    [GeneratedRegex(@"\Aprojects/[A-Za-z0-9.:_-]+/subscriptions/[A-Za-z0-9._~+%-]+\z")]
    private static partial Regex Subscription();
}
