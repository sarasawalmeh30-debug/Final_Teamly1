using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Provider.Controllers;

[Area("Provider")]
[Authorize(Roles = "IndividualProvider,CompanyProvider" )]
public sealed class PaymentController : Controller
{
    public IActionResult Index() => View();
}