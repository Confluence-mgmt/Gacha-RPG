using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace Game.Server.Admin.Pages;

public sealed class LogoutModel : AdminPage
{
    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync(); // first: it must work also when the database is away
        await Job.RecordAsync(Who, new("login.end"));
        return Redirect("/Login");
    }
}
