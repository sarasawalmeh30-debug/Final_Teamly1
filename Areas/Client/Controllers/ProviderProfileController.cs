using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client")]
[AllowAnonymous]
public sealed class ProviderProfileController : Controller
{
    public IActionResult Index() => View();
}
