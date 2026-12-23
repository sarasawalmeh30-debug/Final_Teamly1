using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Controllers;

public sealed class AboutController : Controller
{
    public IActionResult Index() => View();
}
