using Microsoft.Extensions.Options;

namespace Game.Server.Privacy;

/// <summary>From which country the call comes that is being answered right now.</summary>
public sealed class ConnectionCountry(IHttpContextAccessor calls, IOptions<PrivacySettings> settings)
{
    /// <summary>
    /// Two letters. Null when nobody says it, and when somebody says it twice: then one of the two is from the phone.
    /// </summary>
    public string? Now => settings.Value.CountryHeader is { Length: > 0 } header
        ? CountryCodes.Read(calls.HttpContext?.Request.Headers[header] is [var one] ? one : null)
        : null;
}
