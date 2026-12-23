using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Area("Client")]
[Authorize(Roles = "Client")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentHistoryController(TeamlyDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var clientId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (clientId is null) return Forbid();

        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.ClientUserId == clientId && p.Project.ClientUserId == clientId
                && (p.Status == "Paid" || p.Status == "SimulatedCompleted"))
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Select(p => new PaymentHistoryItem(p.Id, p.ProjectId, p.Project.Name, p.Amount, p.Currency,
                p.CreatedAt, p.Status == "SimulatedCompleted",
                p.BookingId,p.PaymentType,p.Method,p.BalanceAfter,
                p.Project.Requests.Where(r => (p.BookingId==null || r.Booking!.Id==p.BookingId) && r.CreatedAt <= p.CreatedAt &&
                    (r.History.Where(h => h.ChangedAt <= p.CreatedAt)
                        .OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
                        .Select(h => (RequestStatus?)h.NewStatus).FirstOrDefault()
                        ?? (r.RespondedAt <= p.CreatedAt || r.RespondedAt == null ? r.Status : RequestStatus.Pending))
                    == RequestStatus.Accepted)
                    .OrderBy(r => r.Provider.DisplayBusinessName)
                    .Select(r => r.Provider.DisplayBusinessName == "" ? r.Provider.User.DisplayName : r.Provider.DisplayBusinessName)
                    .ToList()))
            .ToListAsync(cancellationToken);
        return View(payments);
    }
}

public sealed record PaymentHistoryItem(int Id, int ProjectId, string Project, decimal Amount, string Currency,
    DateTime CreatedAt, bool Simulated, int? BookingId,string Kind,string Method,decimal? Balance,List<string> Providers);
