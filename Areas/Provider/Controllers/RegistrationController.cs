using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Provider.Controllers;

[Area("Provider")]
[AllowAnonymous]
public sealed class RegistrationController : Controller
{
    public IActionResult Index() => View();
}