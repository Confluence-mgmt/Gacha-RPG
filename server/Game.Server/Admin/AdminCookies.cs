using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Game.Server.Admin;

/// <summary>
/// The usual cookies, but a page that is open to everybody does not read the one of the session. So whoever logs in is a
/// stranger until then and gets a session with a new key, also in a browser that is still logged in.
/// </summary>
internal sealed class AdminCookies : ICookieManager
{
    private readonly ChunkingCookieManager usual = new();

    public string? GetRequestCookie(HttpContext context, string key) =>
        context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null ? null : usual.GetRequestCookie(context, key);

    public void AppendResponseCookie(HttpContext context, string key, string? value, CookieOptions options) => usual.AppendResponseCookie(context, key, value, options);

    public void DeleteCookie(HttpContext context, string key, CookieOptions options) => usual.DeleteCookie(context, key, options);
}
