using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client"), Authorize(Roles = "Client")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DeliveryTrackingController(TeamlyDbContext db) : Controller
{
    public async Task<IActionResult> Index(int? projectId, CancellationToken ct)
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (uid == null) return Forbid();
        var query = db.Bookings.AsNoTracking().Where(b => b.Request.Project.ClientUserId == uid &&
            b.Request.Status == RequestStatus.Accepted && b.Mode != FulfillmentType.ServiceOnly &&
            (projectId == null || b.Request.ProjectId == projectId));
        var bookings = await query.Include(b => b.Request.Project).Include(b => b.Request.Provider)
            .Include(b => b.Agreements).Include(b => b.Events).AsSplitQuery().OrderBy(b => b.Stage == "Completed").ThenByDescending(b => b.Id).ToListAsync(ct);
        ViewBag.Photos = (await db.Proofs.Where(p => query.Select(b=>b.Id).Contains(p.BookingEvent.BookingId))
            .Select(p => new {p.BookingEventId,p.Id}).ToListAsync(ct)).ToLookup(p=>p.BookingEventId,p=>p.Id);
        ViewBag.TestPickupIds = (await db.TestPickupIds(HttpContext, uid).ToListAsync(ct)).ToHashSet();
        ViewBag.Filtered = projectId.HasValue;
        return View(bookings);
    }
}