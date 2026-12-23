using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Provider.Controllers;

[Area("Provider")]
[Authorize(Roles = "IndividualProvider,CompanyProvider" )]
public sealed class NotificationsController : Controller
{
    public IActionResult Index() => View();
}