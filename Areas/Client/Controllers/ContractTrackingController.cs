using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client"), Authorize(Roles = "Client")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ContractTrackingController(TeamlyDbContext db) : Controller
{
    public async Task<IActionResult> Index(int? projectId, CancellationToken ct)
    {
        var client = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (client == null) return Forbid();
        var requests = db.ProjectRequests.AsNoTracking()
            .Where(r => r.Project.ClientUserId == client && r.Status == RequestStatus.Accepted);
        if (projectId.HasValue) requests = requests.Where(r => r.ProjectId == projectId);
        var rows = await requests.OrderByDescending(r => r.Id).Select(r => new ContractRow(
            r.Project.Name, r.Provider.DisplayBusinessName, r.ProjectId, r.PackageCount, r.Booking,
            r.Project.Payments.Any(p => p.BookingId == null && (p.Status == "Paid" || p.Status == "SimulatedCompleted")),
            r.Project.Status == ProjectStatus.Completed,
            r.Booking!.Agreements.OrderByDescending(a => a.Version)
                .Select(a => new SignatureStatus(a.Id, a.Kind, a.Version, a.SignedAt, a.ConfirmedAt, a.Objection != null)).ToList()
        )).ToListAsync(ct);
        ViewBag.Filtered = projectId.HasValue;
        return View(rows.OrderByDescending(x => x.NeedsAction).ThenBy(x => x.Closed).ToList());
    }
}

public record SignatureStatus(int Id, string Kind, int Version, DateTime ProviderSigned, DateTime? ClientSigned, bool Objected);
public record ContractRow(string Project, string Provider, int ProjectId, int Packages, Booking? Booking,
    bool LegacyPaid, bool ProjectClosed, List<SignatureStatus> Agreements)
{
    public bool Closed => Booking?.Stage is "Completed" or Services.ClaimDeadlines.Unpaid || Booking == null && (LegacyPaid || ProjectClosed);
    public bool NeedsAction => Booking != null && Services.Fulfillment.Actions(Booking, "Client").Any(a => a != "Request pickup");
}