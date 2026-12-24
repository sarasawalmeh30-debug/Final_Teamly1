using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Company.Controllers;

[Area("Company")]
// Employees open this page from an emailed link. The API checks the token.
[AllowAnonymous]
public sealed class EmployeeReviewController : Controller
{
    public IActionResult Index() => View();
}