using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client")]
[Authorize(Roles = "Client,IndividualProvider,CompanyProvider" )]
public sealed class ConversationController : Controller
{
    public IActionResult Index() => View();
}