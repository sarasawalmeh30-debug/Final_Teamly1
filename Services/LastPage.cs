using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;

namespace TEAMLY.Web.Services;

/// <summary>Remembers the last workspace page of each account, so the account link on the home page returns to it.</summary>
public sealed class LastPage(TeamlyDbContext db) : IAsyncResultFilter
{
    private static readonly string[] Skipped = ["/Client/Account", "/Client/Help", "/Company/EmployeeReview"];

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        await next();
        var request = context.HttpContext.Request;
        // Only a page the person opened, not one that a script loaded in the background.
        if (context.Result is not ViewResult || !HttpMethods.IsGet(request.Method) || request.Headers["Sec-Fetch-Dest"] != "document"
            || SingleBooking(context.HttpContext) || context.HttpContext.Response.StatusCode != StatusCodes.Status200OK || Skipped.Any(x => request.Path.StartsWithSegments(x))) return;
        var page = $"{request.Path}{request.QueryString}";
        var user = context.HttpContext.User;
        if (page.Length > 600 || user.FindFirstValue(ClaimTypes.NameIdentifier) is not { } id || !Accounts.MayOpen(RolesOf(user), page)) return;
        await db.Users.Where(x => x.Id == id && x.LastPage != page).ExecuteUpdateAsync(set => set.SetProperty(x => x.LastPage, page));
    }

    // A client resumes from a project page, and nobody resumes from one booking's details.
    private static bool SingleBooking(HttpContext http) => http.Request.Path.StartsWithSegments("/Bookings", out var rest)
        && (http.User.IsInRole("Client") || rest.Value is not (null or "" or "/" or "/Index"));

    public static string[] RolesOf(ClaimsPrincipal user) => user.FindAll(ClaimTypes.Role).Select(x => x.Value).ToArray();
}
