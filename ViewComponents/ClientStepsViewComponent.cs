using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.ViewComponents;

/// <summary>One thing that the client has to do, and the page where it is done.</summary>
public sealed record ClientTask(string Step, string Text, string Provider, string Project, string Button, string Link);
public sealed record ClientStepsModel(string Current, List<ClientTask> Tasks, int Waiting)
{
    public int Count(string step) => Tasks.Count(t => t.Step == step);
}

/// <summary>The path shown above the client's request, contract, payment and delivery pages, with the next thing to do.</summary>
public sealed class ClientStepsViewComponent(TeamlyDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string current)
    {
        var client = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        var now = DateTime.UtcNow;
        var tasks = new List<ClientTask>();

        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.Request.Project.ClientUserId == client && b.Request.Status == RequestStatus.Accepted && b.Stage != "Completed")
            .Include(b => b.Request.Project).Include(b => b.Request.Provider).OrderBy(b => b.Starts).ToListAsync();
        foreach (var b in bookings)
        {
            void Add(string step, string text, string button, string link) =>
                tasks.Add(new(step, text, b.Request.Provider.DisplayBusinessName, b.Request.Project.Name, button, link));
            if (b.Stage == "Awaiting client signature") Add("contracts", "Sign your agreement with", "Review & sign", $"/Bookings/Details/{b.Id}#signature-form");
            else if (b.Stage == "Claim review") Add("contracts", "Review the compensation request from", "Review claim", $"/Bookings/Details/{b.Id}");
            else if (b.Stage == "Evidence requested") Add("contracts", "Add the requested evidence for your booking with", "Open booking", $"/Bookings/Details/{b.Id}");
            if (b.Due() > 0) Add("payment", b.DepositPaid ? "Pay the amount due to" : "Pay the deposit to confirm", "Go to payment", $"/Client/Payment/Index?projectId={b.Request.ProjectId}#payment-{b.Id}");
            if (b.Actions("Client").Contains("Request pickup")) Add("delivery", "Your rental ended. Request pickup from", "Request pickup", $"/Client/DeliveryTracking/Index#delivery-{b.Id}");
        }

        // A declined request needs a new provider only while nobody else on the project is waiting or accepted.
        var declined = await db.Projects.AsNoTracking()
            .Where(p => p.ClientUserId == client && p.EventDate > now && p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled
                && p.Requests.Any(r => r.Status == RequestStatus.Rejected || r.Status == RequestStatus.Expired)
                && !p.Requests.Any(r => r.Status == RequestStatus.Pending || r.Status == RequestStatus.Accepted))
            .OrderBy(p => p.EventDate)
            .Select(p => p.Requests.Where(r => r.Status == RequestStatus.Rejected || r.Status == RequestStatus.Expired).OrderByDescending(r => r.Id)
                .Select(r => new { r.Id, r.ProjectId, Project = r.Project.Name, r.Provider.DisplayBusinessName }).First())
            .ToListAsync();
        tasks.AddRange(declined.Select(r => new ClientTask("requests", "Choose another provider instead of", r.DisplayBusinessName, r.Project,
            "Choose provider", $"/Client/Tracking/Index?projectId={r.ProjectId}&requestId={r.Id}")));

        // Payments first, because the provider signs after the deposit. Then signatures, pickups and replacements. Every page shows the same next step.
        string[] order = ["payment", "contracts", "delivery", "requests"];
        tasks = tasks.OrderBy(t => Array.IndexOf(order, t.Step)).ToList();
        var waiting = await db.ProjectRequests.CountAsync(r => r.Project.ClientUserId == client && r.Status == RequestStatus.Pending);
        return View(new ClientStepsModel(current, tasks, waiting));
    }
}
