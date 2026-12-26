using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Controllers;

/// <summary>Reviews a paid plan before checkout. The JoPACC sandbox API makes the test payment.</summary>
public sealed class PaymentController(TeamlyDbContext db, ProviderWorkspace workspace) : ProviderController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? plan, int onboarding = 0)
    {
        var provider = await db.ProviderProfiles.AsNoTracking().Where(x => x.UserId == UserId)
            .Select(x => new { x.Id, x.ProviderType, Last = x.Subscriptions.Max(s => (int?)s.Id) ?? 0 }).SingleOrDefaultAsync();
        if (provider is null) return NotFound();
        var company = provider.ProviderType == "Company";
        var name = (plan ?? "professional").ToLowerInvariant() switch { "professional" => ProviderPlans.Professional, "business" => ProviderPlans.Business, _ => null };
        if (name is null) return View(new CheckoutViewModel(company, null, 0, "Choose a valid plan from the subscription page.", false, false, onboarding == 1));

        var usage = await workspace.Plan(provider.Id);
        var current = usage.Plan == name;
        var notice = (usage.Plan, name) switch
        {
            (ProviderPlans.Business, ProviderPlans.Professional) => "Your Business plan is still active. You can choose Professional after it ends.",
            _ when current && usage.CanRenew => $"This renewal adds one month after {Show.LongDay(usage.EndsAt!.Value)}.",
            _ when current => $"The {name} plan is already active on this provider account. No payment is needed.",
            (ProviderPlans.Professional, ProviderPlans.Business) => "Business starts now and replaces your Professional plan.",
            _ => null
        };
        var ready = usage.Plan != ProviderPlans.Business && !current || current && usage.CanRenew;
        return View(new CheckoutViewModel(company, new PlanCard(name, ProviderPlans.Price(name, company), current, current && usage.CanRenew, !ready),
            provider.Last, notice, true, ready, onboarding == 1));
    }
}
