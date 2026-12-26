using Microsoft.AspNetCore.Mvc;
using TEAMLY.Web.Controllers;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>Base of the client pages. Each page states who may open it.</summary>
[Area("Client")]
public abstract class ClientController : PageController
{
    protected bool IsClient => User.IsInRole("Client");
}
