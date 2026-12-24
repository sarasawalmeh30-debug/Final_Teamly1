using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Provider.Controllers;

[Area("Provider"), Authorize(Roles = "IndividualProvider,CompanyProvider")]
public sealed class CalendarController(TeamlyDbContext db) : Controller
{
    private IQueryable<ProviderBusyTime> MyBlocks => db.ProviderBusyTimes.Where(b =>
        b.ProviderProfile.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier));

    public async Task<IActionResult> Index() => View(await MyBlocks.AsNoTracking()
        .Where(b => b.StartUtc.AddHours(b.DurationHours) > DateTime.UtcNow)
        .OrderBy(b => b.StartUtc).ToListAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Block(DateOnly date, int fromHour, int toHour, bool allDay)
    {
        if (allDay) { fromHour = 0; toHour = 24; }
        if (!ModelState.IsValid || date.Year < 2000 || date.Year > 9998 ||
            fromHour < 0 || toHour > 24 || fromHour >= toHour)
            return Feedback("Choose a date and an end time after the start time.");
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");
        var local = date.ToDateTime(TimeOnly.MinValue);
        var start = TimeZoneInfo.ConvertTimeToUtc(local.AddHours(fromHour), zone);
        var end = TimeZoneInfo.ConvertTimeToUtc(local.AddHours(toHour), zone);
        if (end <= DateTime.UtcNow) return Feedback("Choose a current or future time.");
        var id = await db.ProviderProfiles.Where(p => p.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier))
            .Select(p => p.Id).SingleAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockProviderSchedule(id);
        if (await db.ProviderBusyTimes.AnyAsync(b => b.ProviderProfileId == id && b.StartUtc < end && b.StartUtc.AddHours(b.DurationHours) > start))
            return Feedback("Part of this time is already marked unavailable.");
        if (await db.ProjectRequests.AnyAsync(r => r.ProviderProfileId == id && r.ScheduledFor < end &&
            r.ScheduledFor.Value.AddHours(r.ScheduledDurationHours) > start && (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Accepted))
            || await db.ProviderSlotReservations.AnyAsync(r => r.ProviderProfileId == id && r.ProjectRequestId == null &&
                r.ExpiresAt > DateTime.UtcNow && r.ScheduledFor < end && r.ScheduledFor.AddHours(r.DurationHours) > start))
            return Feedback("This time overlaps a booking or a client's current reservation.");
        db.ProviderBusyTimes.Add(new() { ProviderProfileId = id, StartUtc = start, DurationHours = (int)(end-start).TotalHours });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Feedback(Updated);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id)
    {
        await MyBlocks.Where(b => b.Id == id).ExecuteDeleteAsync();
        return Feedback(Updated);
    }

    private const string Updated = "Your calendar has been updated.";
    private IActionResult Feedback(string message)
    {
        // The assistant sends the same form and needs the outcome instead of the page.
        if (Request.Headers.Accept.ToString().Contains("application/json"))
            return message == Updated ? Ok(new { message }) : Conflict(new { error = message });
        TempData["CalendarMessage"] = message;
        return RedirectToAction(nameof(Index));
    }
}
