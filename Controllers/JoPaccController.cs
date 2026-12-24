using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Controllers;

[ApiController, Route("api/payments/jopacc")]
public sealed class JoPaccController(TeamlyDbContext db, JoPaccSandbox gateway,
    IWebHostEnvironment environment, ILogger<JoPaccController> logger) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [Authorize(Roles = "Client"), HttpPost("bookings/{id:int}/{version:int}")]
    public Task<IActionResult> Pay(int id,int version,Quote quote,CancellationToken ct) =>
        Checkout(id,null,quote.Amount,quote,ct,version);

    [Authorize(Roles = "IndividualProvider,CompanyProvider"), HttpPost("plans/{plan}")]
    public async Task<IActionResult> Plan(string plan, Quote quote, CancellationToken ct)
    {
        var provider = await db.ProviderProfiles.SingleOrDefaultAsync(p => p.UserId == UserId, ct);
        if (provider is null) return NotFound();
        var company = provider.ProviderType == "Company";
        return plan switch
        {
            "professional" => await Checkout(provider.Id, ProviderPlans.Professional, ProviderPlans.Price(ProviderPlans.Professional, company), quote, ct),
            "business" => await Checkout(provider.Id, ProviderPlans.Business, ProviderPlans.Price(ProviderPlans.Business, company), quote, ct),
            _ => BadRequest(new { error = "Choose a paid plan." })
        };
    }

    private async Task<IActionResult> Checkout(int id, string? plan, decimal amount, Quote quote, CancellationToken ct,int version=0)
    {
        if (!environment.IsDevelopment()) return NotFound();
        if (amount <= 0 || amount != quote.Amount)
            return Conflict(new { error = "Refresh to review the current JOD total." });
        var key = plan == null ? $"cliq:booking:{id}:{version}" : $"cliq:plan:{id}:{plan}:{quote.SubscriptionId}";
        try
        {
            // Save the retry key before contacting the sandbox, then save its reference before polling.
            for (var step = 0; step < 3; step++)
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var lockName = plan == null ? $"project:{id}" : $"plan:{id}";
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DECLARE @result int; EXEC @result = sp_getapplock @Resource={lockName}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; IF @result < 0 THROW 50001, 'Checkout busy', 1;", ct);
                var row = await db.SandboxCheckouts.AsNoTracking().SingleOrDefaultAsync(c => c.CheckoutKey == key, ct);
                if (row != null && (row.UserId != UserId || row.Amount != amount))
                    return Conflict(new { error = "The original request differs from this checkout. Contact support." });
                if (row?.GatewayStatus == "SimulatedCompleted") return Receipt(row);
                Booking? booking=null;
                var starts = DateTime.UtcNow;
                if (plan == null)
                {
                    var projectId=await db.Bookings.Where(b=>b.Id==id && b.Request.Project.ClientUserId==UserId)
                        .Select(b=>(int?)b.Request.ProjectId).SingleOrDefaultAsync(ct);
                    if(projectId==null) return NotFound();
                    await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM Projects WITH (UPDLOCK,HOLDLOCK) WHERE Id={projectId}",ct);
                    booking=await db.Bookings.Include(b=>b.Request.Provider).Include(b=>b.Request.Project)
                        .SingleOrDefaultAsync(b=>b.Id==id && b.Request.Status==RequestStatus.Accepted && b.Version==version,ct);
                    if(booking==null || booking.Due()!=amount) return Conflict(new {error="Review the current booking and amount."});
                }
                else
                {
                    var last = await db.Subscriptions.Where(s => s.ProviderProfileId == id)
                        .OrderByDescending(s => s.Id).FirstOrDefaultAsync(ct);
                    var active = last is { Status: "Active", Price: > 0 } && (last.RenewsAt == null || last.RenewsAt > starts) ? last : null;
                    if ((last?.Id ?? 0) != quote.SubscriptionId || active?.PlanName == plan
                        && (active.RenewsAt == null || active.RenewsAt > starts.AddDays(ProviderPlans.RenewalDays)))
                        return Conflict(new { error = "Your membership changed. Refresh your plans." });
                    if (active?.PlanName == ProviderPlans.Business && plan == ProviderPlans.Professional)
                        return Conflict(new { error = "Your Business plan is still active. You can choose Professional after it ends." });
                    // An early renewal adds a month to the time already paid for.
                    if (active?.PlanName == plan) starts = active.RenewsAt!.Value;
                }
                if (row == null)
                {
                    row = new SandboxCheckout { CheckoutKey = key, UserId = UserId, Amount = amount };
                    db.SandboxCheckouts.Add(row);
                }
                else
                {
                    db.Attach(row);
                    if (row.MessageId == null)
                    {
                        row.GatewayStatus = null;
                        row.MessageId = await gateway.Initiate(row, ct);
                    }
                    else
                    {
                        row.GatewayStatus = await gateway.Status(row, ct);
                        if (row.GatewayStatus == "Accepted")
                        {
                            // Accepted verifies sandbox initiation only. Never record a live payment.
                            row.GatewayStatus = "SimulatedCompleted";
                            if (plan == null)
                                await Fulfillment.Paid(db,booking!,row.MessageId);
                            else
                            {
                                await db.Subscriptions.Where(s => s.ProviderProfileId == id && s.Status == "Active")
                                    .ExecuteUpdateAsync(update => update.SetProperty(s => s.Status, "Replaced"), ct);
                                db.Subscriptions.Add(new ProviderSubscription { ProviderProfileId = id, PlanName = plan,
                                    Price = amount, Currency = "JOD", Status = "Active", RenewsAt = starts.AddMonths(1) });
                            }
                        }
                        else if (row.GatewayStatus == "Rejected")
                        {
                            row.RequestId = Guid.NewGuid();
                            row.MessageId = null;
                        }
                    }
                }
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                db.ChangeTracker.Clear();
                if (row.GatewayStatus == "Rejected") return BadRequest(new { error = "JoPACC declined this test request. Try again." });
                if (row.GatewayStatus != null) return Receipt(row);
            }
            return StatusCode(503);
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 50001)
        {
            return Conflict(new { error = "A payment check is already running. Please wait before retrying." });
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "JoPACC sandbox could not verify {CheckoutKey}", key);
            return StatusCode(502, new { error = "JoPACC could not confirm this request. Retry to check the same payment." });
        }
    }

    private IActionResult Receipt(SandboxCheckout row) => Ok(new { status = row.GatewayStatus, reference = row.MessageId });
    public sealed record Quote(decimal Amount, int SubscriptionId = 0);
}
