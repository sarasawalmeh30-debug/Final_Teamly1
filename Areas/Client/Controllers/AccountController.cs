using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client")]
public sealed class AccountController : Controller
{
    [AllowAnonymous]
    public IActionResult Login() => View();

    [AllowAnonymous]
    public IActionResult ChooseAccount() => View();

    [AllowAnonymous]
    public IActionResult Register() => View();
}