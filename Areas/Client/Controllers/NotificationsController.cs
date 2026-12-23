using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client")]
[Authorize(Roles = "Client" )]
public sealed class NotificationsController : Controller
{
    public IActionResult Index() => View();
}