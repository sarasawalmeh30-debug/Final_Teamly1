using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Provider.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Controllers;

public sealed class SubscriptionController(TeamlyDbContext db, ProviderWorkspace workspace) : ProviderController
{
    [HttpGet]
    public async Task<IActionResult> Index(int onboarding = 0) => await Page(onboarding == 1) is { } page ? View(page) : NotFound();

    /// <summary>Starts the Free plan. Paid plans go through the checkout page.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Free(int onboarding = 0)
    {
        if (await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == UserId) is not { } provider) return NotFound();
        var current = await db.Subscriptions.Where(x => x.ProviderProfileId == provider.Id && x.Status == "Active").OrderByDescending(x => x.StartedAt).FirstOrDefaultAsync();
        if (current is { Price: > 0 } && (current.RenewsAt == null || current.RenewsAt > DateTime.UtcNow))
        {
            ModelState.AddModelError("", $"Your {current.PlanName} plan is still active. Your account returns to Free when it ends.");
            return View(nameof(Index), await Page(onboarding == 1));
        }
        if (current?.PlanName != ProviderPlans.Free)
        {
            // Keep an ended paid plan in the history instead of rewriting it.
            if (current is not null) current.Status = "Expired";
            db.Subscriptions.Add(new ProviderSubscription { ProviderProfileId = provider.Id, PlanName = ProviderPlans.Free, Price = 0m, Currency = "JOD", StartedAt = DateTime.UtcNow, Status = "Active" });
            await db.SaveChangesAsync();
        }
        return RedirectToAction("Index", "Dashboard");
    }

    private async Task<SubscriptionViewModel?> Page(bool onboarding)
    {
        var provider = await db.ProviderProfiles.AsNoTracking().Where(x => x.UserId == UserId).Select(x => new { x.Id, x.ProviderType }).SingleOrDefaultAsync();
        if (provider is null) return null;
        var company = provider.ProviderType == "Company";
        var usage = await workspace.Plan(provider.Id);
        var current = usage.Chosen ? usage.Plan : null;
        return new(company, usage, new[] { ProviderPlans.Free, ProviderPlans.Professional, ProviderPlans.Business }.Select(name => new PlanCard(name,
            ProviderPlans.Price(name, company), current == name, current == name && usage.CanRenew,
            // A paid plan runs to its end date, so nobody loses time already paid for.
            usage.EndsAt != null && current != name && (name == ProviderPlans.Free || current == ProviderPlans.Business))).ToList(), onboarding);
    }
}
