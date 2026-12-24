using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client")]
public sealed class SettingsController : Controller
{
    // Terms and privacy are public. Account settings need a signed-in user.
    [AllowAnonymous]
    public IActionResult Index(string? view) =>
        User.Identity?.IsAuthenticated == true || view is "terms" or "privacy" ? View() : Challenge();
}