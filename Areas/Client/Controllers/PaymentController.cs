using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client"), Authorize(Roles = "Client")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentController(TeamlyDbContext db) : Controller
{
    public async Task<IActionResult> Index(int? projectId, CancellationToken ct)
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (uid == null) return Forbid();
        var requests = await db.ProjectRequests.AsNoTracking()
            .Include(r => r.Project).Include(r => r.Provider).Include(r => r.Booking)
            .ThenInclude(b => b!.Payments.Where(p => p.PaymentType == "TEAMLY fee" && (p.Status == "Paid" || p.Status == "SimulatedCompleted")))
            .Where(r => r.Project.ClientUserId == uid && r.Status == RequestStatus.Accepted)
            .OrderByDescending(r => r.Id).ToListAsync(ct);
        var selection = requests.FirstOrDefault(r => r.ProjectId == projectId)
            ?? requests.FirstOrDefault(r => r.Booking?.Due() > 0)
            ?? requests.FirstOrDefault();
        ViewBag.ProjectId = selection?.ProjectId;
        return View(requests);
    }
}