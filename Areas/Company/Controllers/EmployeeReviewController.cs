using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Company.Controllers;

[Area("Company")]
[Authorize(Roles = "CompanyProvider" )]
public sealed class EmployeeReviewController : Controller
{
    public IActionResult Index() => View();
}