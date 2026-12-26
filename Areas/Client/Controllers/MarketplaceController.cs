using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>Find Your Team. Anyone can search and pick providers. Sending needs a client account.</summary>
[AllowAnonymous]
public sealed class MarketplaceController(TeamlyDbContext db, ClientTeam team, ProjectWorkflowService workflow) : ClientController
{
    [HttpGet]
    public async Task<IActionResult> Index(ProviderFilter filter)
    {
        ModelState.Clear();
        var rows = await db.ProviderProfiles.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayBusinessName).Select(x => new
        {
            x.Id, x.DisplayBusinessName, Service = x.ServiceCategory != "" ? x.ServiceCategory : x.Category != null ? x.Category.Name : "",
            Rating = x.Reviews.Select(r => (double?)r.Rating).Average(), x.Location, x.StartingPrice, x.PricingUnit, x.PricingQuantity,
            // The cheapest chair or photo says nothing about the cost of the service, so these providers show no starting price.
            PerItem = x.PricingUnit == "item" && x.Offers.Any(o => o.State == "Approved" && o.Content.Contains("\"PerItem\":true"))
        }).ToListAsync();
        var tiers = await ProviderPlans.Tiers(db);
        // Business plans come first, then Professional, then Free. Names keep their order inside each plan.
        var all = rows.Select(x => new ProviderCard(x.Id, x.DisplayBusinessName, x.Service, x.Rating, x.Location ?? "", x.PerItem ? null : x.StartingPrice,
            x.PricingUnit ?? "package", Math.Max(1, x.PricingQuantity), tiers.GetValueOrDefault(x.Id), x.PerItem)).OrderByDescending(x => x.PlanTier).ToList();

        var client = IsClient ? await db.ClientProfiles.AsNoTracking().Where(x => x.UserId == UserId).Select(x => x.Location).SingleOrDefaultAsync() : null;
        var projects = !IsClient ? [] : (await db.Projects.AsNoTracking()
            .Where(x => x.ClientUserId == UserId && x.Status != ProjectStatus.Completed && x.Status != ProjectStatus.Cancelled)
            .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id).Select(x => new { x.Id, x.Name, x.Location, x.Budget }).ToListAsync())
            .Select(x => new OpenProject(x.Id, x.Name, x.Location, x.Budget ?? 0)).ToList();
        var draft = await team.Draft();
        return View(new MarketplaceViewModel(filter, Filter(all, filter), all.Count,
            await db.ServiceCategories.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => x.Name).ToListAsync(),
            (await team.Selections()).Select(x => new TeamMember(x.ProviderProfileId, x.Provider.DisplayBusinessName, ClientTeam.Service(x), x.Provider.Location, ClientTeam.Price(x))).ToList(),
            projects, draft is { ProjectName.Length: > 0 } ? draft.ProjectName : "My project", draft?.ProjectId, client?.Trim() ?? "", IsClient));
    }

    private static List<ProviderCard> Filter(IEnumerable<ProviderCard> cards, ProviderFilter filter)
    {
        static bool Same(string a, string? b) => a.Trim().Equals(b?.Trim(), StringComparison.OrdinalIgnoreCase);
        if (filter.Q?.Trim() is { Length: > 0 } words) cards = cards.Where(x => $"{x.Name} {x.Service} {x.Location}".Contains(words, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter.Service)) cards = cards.Where(x => x.Services.Any(name => Same(name, filter.Service)));
        if (!string.IsNullOrWhiteSpace(filter.Location)) cards = cards.Where(x => Same(x.Location, filter.Location));
        if (filter.Rating > 0) cards = cards.Where(x => (decimal)(x.Rating ?? 0) >= filter.Rating);
        return (filter.Sort switch
        {
            "price-low" => cards.OrderBy(x => x.Price is null).ThenBy(x => x.Price),
            "price-high" => cards.OrderBy(x => x.Price is null).ThenByDescending(x => x.Price),
            _ => cards
        }).ToList();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int providerId, ProviderFilter filter)
    {
        await team.Remove(providerId);
        return RedirectToAction(nameof(Index), filter.Route());
    }

    /// <summary>Keeps the project name and destination while the client looks at other providers.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Draft(TeamDraftViewModel form)
    {
        if (!IsClient) return Conflict(new { error = "Sign in with a client account to send provider requests." });
        if (!ModelState.IsValid) return Conflict(new { error = "Enter a project name." });
        await SaveDraft(form);
        return Done(() => RedirectToAction(nameof(Index)));
    }

    private async Task SaveDraft(TeamDraftViewModel form)
    {
        var destination = form.DestinationId is null ? null
            : await db.Projects.Where(x => x.Id == form.DestinationId && x.ClientUserId == UserId).Select(x => (int?)x.Id).SingleOrDefaultAsync();
        // The box shows the destination's own name, which is not the name of a new project.
        await team.SaveDraft(destination is null ? form.Name : null, destination);
    }

    /// <summary>Creates the project when needed and sends one request to each picked provider.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(TeamDraftViewModel form)
    {
        if (!IsClient) return Notice("Client account required", "Sign in with a client account to send provider requests.");
        var picks = await team.Selections();
        if (picks.Count == 0) return Notice("Choose providers", "Please select at least one provider before sending your request.");
        if (!ModelState.IsValid) return Notice("Project name required", FormErrors);
        await SaveDraft(form);

        var target = form.DestinationId is null ? null : await db.Projects.Include(x => x.Requests).SingleOrDefaultAsync(x => x.Id == form.DestinationId
            && x.ClientUserId == UserId && x.Status != ProjectStatus.Completed && x.Status != ProjectStatus.Cancelled);
        if (form.DestinationId is not null && target is null) return Notice("Could not send request", "Project was not found.");
        if (target is not null && target.Requests.Any(r => r.Status is RequestStatus.Pending or RequestStatus.Accepted && picks.Any(p => p.ProviderProfileId == r.ProviderProfileId)))
            return Notice("Provider already requested", "Remove providers who already have a pending or accepted request on this project.");
        var location = (await db.ClientProfiles.Where(x => x.UserId == UserId).Select(x => x.Location).SingleOrDefaultAsync())?.Trim();
        if (target is null && string.IsNullOrEmpty(location))
            return Notice("Location required", "Open My Profile from the sidebar, add your city and country, then return here to send your request.");

        var sent = 0;
        try
        {
            // Hold every time first, so no project is created when one of them is already booked.
            var holds = new List<ProviderSlotReservation>();
            foreach (var pick in picks)
            {
                try { holds.Add(await workflow.HoldAsync(UserId, pick.ProviderProfileId, pick.ScheduledFor, pick.DurationHours)); }
                catch (InvalidOperationException error) { return Notice("Could not send request", $"{pick.Provider.DisplayBusinessName}: {error.Message}"); }
            }
            if (target is null)
            {
                var services = string.Join(", ", picks.Select(ClientTeam.Service).Distinct());
                if (services.Length > 100) services = services[..100];
                target = new Project
                {
                    ClientUserId = UserId, Name = form.Name.Trim(), Description = "Project created from provider selection.", Location = location!,
                    ServiceCategory = services, ServiceCategoryId = await db.ServiceCategories.Where(x => x.Name == services).Select(x => (int?)x.Id).FirstOrDefaultAsync(),
                    Budget = picks.Sum(x => ClientTeam.Price(x) ?? 0), EventDate = picks[0].ScheduledFor, Status = ProjectStatus.Open
                };
                db.Projects.Add(target);
                await db.SaveChangesAsync();
                // If a later request is refused, sending again continues on this project.
                await team.SaveDraft(null, target.Id);
            }
            foreach (var (pick, hold) in picks.Zip(holds))
            {
                await workflow.RequestAsync(UserId, target.Id, pick.ProviderProfileId, Message(pick), hold.Id, pick.ScheduledFor,
                    pick.DurationHours, pick.OfferId, pick.DeliveryLocation, pick.DeliveryNotes, pick.PackageCount, pick);
                db.TeamSelections.Remove(pick);
                await db.SaveChangesAsync();
                sent++;
            }
        }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException) { return Notice("Could not send request", error.Message); }
        catch (DbUpdateException) { return Notice("Could not send request", "A request for this provider already exists on this project."); }
        await team.ClearDraft();
        TempData["TrackProject"] = target.Id;
        return Notice("Requests sent", $"Your project is saved. {sent} provider request{(sent == 1 ? " was" : "s were")} sent.");
    }

    private static string Message(TeamSelection pick)
    {
        var end = pick.ScheduledFor.AddHours(pick.DurationHours);
        var text = $"Please contact me about {ClientTeam.Service(pick)} on {Show.IsoDay(pick.ScheduledFor)} at {Show.Time(pick.ScheduledFor)} – {Show.IsoDay(end)} {Show.Time(end)}."
            + (pick.Offer?.Terms.PerItem == true ? "" : $" Quantity: {Show.Unit(pick.Offer?.Terms.Unit ?? pick.Provider.PricingUnit, pick.Quantity)}");
        return text.Length > 1000 ? text[..1000] : text;
    }

    private RedirectToActionResult Notice(string title, string text)
    {
        TempData["NoticeTitle"] = title; TempData["NoticeText"] = text;
        return RedirectToAction(nameof(Index));
    }
}
