using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client")]
[AllowAnonymous]
public sealed class AiInformationController : Controller
{
    public IActionResult Index() => View();
}
