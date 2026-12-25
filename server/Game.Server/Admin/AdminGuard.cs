using System.Security.Claims;
using Game.Server.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Game.Server.Admin;

/// <summary>What stands around every page: the headers, an answer without details when something breaks, and what happens to a form that did not come from us.</summary>
internal sealed class AdminGuard(AdminJob job, AdminTries tries) : IAsyncAlwaysRunResultFilter
{
    /// <summary>
    /// The values of the OWASP HTTP Headers Cheat Sheet. No page has a script, so none is allowed at all: one that gets in
    /// through a player's name would still not run.
    /// </summary>
    public static Task AddHeaders(HttpContext http, RequestDelegate next)
    {
        var headers = http.Response.Headers;
        headers.ContentSecurityPolicy = "default-src 'none'; style-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'";
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["X-Robots-Tag"] = "noindex, nofollow";
        // At the end: ASP.NET Core sets it on pages with a form by itself, and warns in the log about each page where it finds another.
        http.Response.OnStarting(() =>
        {
            if (headers.CacheControl.Count == 0) headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        return next(http);
    }

    /// <summary>The page says no detail. Our log gets it, with neither the address line nor what was typed.</summary>
    public static async Task CatchFaults(HttpContext http, RequestDelegate next)
    {
        try
        {
            await next(http);
        }
        catch (Exception e) when (!http.Response.HasStarted && !http.RequestAborted.IsCancellationRequested)
        {
            var passing = Faults.IsPassing(e);
            http.RequestServices.GetRequiredService<ILogger<AdminGuard>>().Log(passing ? LogLevel.Warning : LogLevel.Error, e, "A call of the admin page failed");
            await NoteFaultAsync(http);
            http.Response.StatusCode = e is BadHttpRequestException bad ? bad.StatusCode : passing ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status500InternalServerError;
            http.Response.ContentType = "text/plain; charset=utf-8";
            await http.Response.WriteAsync("Something went wrong on the server. Go back and look before you try again: a gift that is in the list was saved.");
        }
    }

    /// <summary>A form that broke is refused too. If the database is away, there is no line, and nothing else can have happened either.</summary>
    private static async Task NoteFaultAsync(HttpContext http)
    {
        if (!IsForm(http)) return;
        try
        {
            await http.RequestServices.GetRequiredService<AdminGuard>().NoteAsync(http, "broken");
        }
        catch (Exception e)
        {
            http.RequestServices.GetRequiredService<ILogger<AdminGuard>>().LogError(e, "A form of the admin page broke, and that could not be written down");
        }
    }

    private static bool IsForm(HttpContext http) => !HttpMethods.IsGet(http.Request.Method) && !HttpMethods.IsHead(http.Request.Method);

    /// <summary>Somebody without a session. A form that was sent is an action, so it is noted, but only the first few in a while.</summary>
    public static async Task ToLoginAsync(RedirectContext<CookieAuthenticationOptions> context)
    {
        var http = context.HttpContext;
        if (IsForm(http))
            await http.RequestServices.GetRequiredService<AdminGuard>().NoteAsync(http, "not_logged_in");
        http.Response.Redirect("/Login"); // without the page asked for: an address of a stranger must not get in here
    }

    public static AdminWho Who(HttpContext http) => new(
        Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var session) ? session : null,
        http.Connection.RemoteIpAddress?.ToString() ?? "");

    /// <summary>For what was refused before a page saw it. Of the founder always, of strangers only the first few in a while: they share one limit, the founder has none.</summary>
    public async Task NoteAsync(HttpContext http, string why, string action = "page.form")
    {
        var who = Who(http);
        if (who.Session != null || tries.MayNote()) await job.RecordAsync(who, new(action, why));
    }

    /// <summary>ASP.NET Core found that a form is not one of ours, or from another session. learn.microsoft.com/aspnet/core/security/anti-request-forgery</summary>
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is IAntiforgeryValidationFailedResult)
        {
            await NoteAsync(context.HttpContext, "foreign_form");
            context.Result = new ContentResult
            {
                StatusCode = StatusCodes.Status400BadRequest,
                ContentType = "text/plain; charset=utf-8",
                Content = "This form is too old or did not come from the admin page. Nothing was done. Open the admin page anew and try again.",
            };
        }
        await next();
    }
}
