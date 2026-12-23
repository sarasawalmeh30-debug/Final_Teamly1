using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin" )]
public sealed class NotificationsController : Controller
{
    public IActionResult Index() => View();
}