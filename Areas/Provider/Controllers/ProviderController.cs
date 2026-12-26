using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TEAMLY.Web.Controllers;

namespace TEAMLY.Web.Areas.Provider.Controllers;

/// <summary>Base of the provider pages: individual and company provider accounts only.</summary>
[Area("Provider")]
[Authorize(Roles = "IndividualProvider,CompanyProvider")]
public abstract class ProviderController : PageController;
