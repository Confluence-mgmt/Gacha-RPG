using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Game.Server.Admin.Pages;

/// <summary>Logging in and out. By the time this runs, ASP.NET Core has checked that the form is ours.</summary>
[AllowAnonymous]
public sealed class LoginModel : AdminPage
{
    private const string Action = "login.try";

    public async Task<IActionResult> OnPostAsync(string? secret)
    {
        var tries = HttpContext.RequestServices.GetRequiredService<AdminTries>();
        if (!tries.MayTry(HttpContext.Connection.RemoteIpAddress))
        {
            await HttpContext.RequestServices.GetRequiredService<AdminGuard>().NoteAsync(HttpContext, "too_many_tries", Action);
            return Refused(StatusCodes.Status429TooManyRequests, "too_many_tries");
        }
        // Each of these has its line, and there can be only as many as tries.
        if (!tries.IsSecret(secret))
        {
            await Job.RecordAsync(Who with { Session = null }, new(Action, "wrong_secret"), Cancel);
            return Refused(StatusCodes.Status401Unauthorized, "wrong_secret");
        }

        var session = Guid.NewGuid();
        await Job.RecordAsync(Who with { Session = session }, new(Action), Cancel); // first: without the line there is no session
        await HttpContext.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity(
            [new(ClaimTypes.NameIdentifier, session.ToString())], CookieAuthenticationDefaults.AuthenticationScheme)));
        return Redirect("/");
    }

    public async Task<IActionResult> OnPostOutAsync()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            await HttpContext.SignOutAsync(); // first: it must work also when the database is away
            await Job.RecordAsync(Who, new("login.end"), Cancel);
        }
        return Redirect("/Login");
    }

    private IActionResult Refused(int status, string why)
    {
        Problem = AdminWords.Reason(why);
        Response.StatusCode = status;
        return Page();
    }
}
