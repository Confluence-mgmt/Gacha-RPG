using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Game.Server.Admin.Pages;

/// <summary>Logging in. By the time this runs, ASP.NET Core has checked that the form is ours.</summary>
[AllowAnonymous]
public sealed class LoginModel : AdminPage
{
    private const string Action = "login.try";

    public async Task<IActionResult> OnPostAsync(string? secret)
    {
        var tries = HttpContext.RequestServices.GetRequiredService<AdminTries>();
        if (!tries.IsSecret(secret))
        {
            if (!tries.MayTryAgain(HttpContext.Connection.RemoteIpAddress))
            {
                await HttpContext.RequestServices.GetRequiredService<AdminGuard>().NoteAsync(HttpContext, "too_many_tries", Action);
                return Refused(StatusCodes.Status429TooManyRequests, "too_many_tries");
            }
            // Each of these has its line, and there can be only as many as tries.
            await Job.RecordAsync(Who, new(Action, "wrong_secret"));
            return Refused(StatusCodes.Status401Unauthorized, "wrong_secret");
        }

        var session = Guid.NewGuid();
        await Job.RecordAsync(Who with { Session = session }, new(Action)); // first: without the line there is no session
        await HttpContext.SignInAsync( // always a session with a new key: here the cookie of an old one is not read (AdminCookies)
            new ClaimsPrincipal(new ClaimsIdentity(
            [new(ClaimTypes.NameIdentifier, session.ToString())], CookieAuthenticationDefaults.AuthenticationScheme)));
        return Redirect("/");
    }

    private IActionResult Refused(int status, string why)
    {
        Problem = AdminWords.Reason(why);
        Response.StatusCode = status;
        return Page();
    }
}
