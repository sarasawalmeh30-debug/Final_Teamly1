using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Provider.Controllers;

[Area("Provider"), Authorize(Roles = "IndividualProvider,CompanyProvider")]
public class TermsController(TeamlyDbContext db) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index()
    {
        var p = await db.ProviderProfiles.Include(p => p.User).Include(p => p.Offers).Include(p => p.Portfolio)
            .SingleOrDefaultAsync(p => p.UserId == UserId);
        return p == null ? NotFound() : View(p);
    }

    [HttpGet("/api/terms/review-status"), ResponseCache(NoStore = true)]
    public async Task<IActionResult> ReviewStatus()
    {
        var review = await db.ProviderProfiles.AsNoTracking().Where(p => p.UserId == UserId)
            .Select(p => new { p.Id, p.ApprovalStatus, p.IsActive, p.ReviewReason }).SingleOrDefaultAsync();
        return review == null ? NotFound() : Ok(review);
    }

    [HttpGet("/api/terms/provider/{id:int}"), AllowAnonymous]
    public async Task<IActionResult> Published(int id) => Ok(await db.Offers.AsNoTracking()
        .Where(o => o.ProviderId == id && o.State == "Approved" && o.Provider.IsActive && o.ServiceCategory.IsActive)
        .Select(o => new { o.Id, o.Content, Mode = o.ServiceCategory.FulfillmentType }).ToListAsync());

    [HttpPost("/api/terms/submit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit([FromBody] Revision input)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var p = await db.ProviderProfiles.Include(p => p.User).Include(p => p.Offers).SingleAsync(p => p.UserId == UserId);
        if (p.ApprovalStatus == "Suspended") return Forbid();
        var resubmitting = p.ApprovalStatus is "Rejected" or "Changes Requested";
        if (input.PreviousStatus != p.ApprovalStatus)
            return Conflict(new { error = "Your application status changed. Refresh to review the latest decision." });
        var names = p.ServiceCategory.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var categories = await db.ServiceCategories.Where(c => c.IsActive && names.Contains(c.Name)).ToListAsync();
        if (!ModelState.IsValid || categories.Count == 0 || input.Terms.Length != categories.Count ||
            input.Terms.Any(t => t == null || !t.Valid()) || categories.Any(c => input.Terms.Count(t => t.Service == c.Name) != 1))
            return BadRequest(new { error = "Complete the terms for each service." });
        if (p.ApprovalStatus != "Approved")
        {
            if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 120 || string.IsNullOrWhiteSpace(input.Location)
                || input.Location.Length > 160 || input.Description.Length > 2000)
                return BadRequest(new { error = "Check the name, description and location." });
            if (input.PhoneNumber?.Trim() != p.User.PhoneNumber && input.PhoneNumber != null)
            {
                static string Digits(string value) => new(value.Where(char.IsDigit).ToArray());
                var digits = Digits(input.PhoneNumber);
                if (input.PhoneNumber.Length > 30 || digits.Length is < 7 or > 15)
                    return BadRequest(new { error = "Enter a phone number with 7 to 15 digits." });
                var phones = await db.Users.AsNoTracking().Where(u => u.Id != p.UserId && u.PhoneNumber != null)
                    .Select(u => u.PhoneNumber!).ToListAsync();
                if (phones.Any(phone => Digits(phone) == digits))
                    return Conflict(new { error = "This phone number is already linked to another account." });
                p.User.PhoneNumber = input.PhoneNumber.Trim();
                p.User.PhoneNumberConfirmed = false;
            }
            if (input.StartingPrice is < 0 or > 100000000 || input.PricingQuantity < 1 ||
                input.PricingUnit is not ("hour" or "photo" or "video" or "favor" or "item" or "package"))
                return BadRequest(new { error = "Check the starting price, unit and quantity." });
            p.StartingPrice = input.StartingPrice;
            p.PricingQuantity = input.PricingQuantity;
            p.PricingUnit = input.PricingUnit;
            p.User.DisplayName = p.DisplayBusinessName = input.Name.Trim();
            p.Location = input.Location.Trim();
            p.Description = input.Description.Trim();
            p.ReviewReason = null;
            p.IsActive = false;
            p.ApprovalStatus = "Pending Approval";
        }
        foreach (var previous in p.Offers.Where(o => o.State == "Pending")) previous.State = "Superseded";
        foreach (var category in categories)
            p.Offers.Add(new ServiceOffer { ServiceCategoryId = category.Id,
                Content = JsonSerializer.Serialize(input.Terms.Single(t => t.Service == category.Name)) });
        await WorkflowNotices.Admins(db, resubmitting ? "Provider application resubmitted" : "Terms ready for review", p.DisplayBusinessName, "/Admin/Approvals/Index");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new { saved = true });
    }

    public record Revision(Terms[] Terms, string Name, string Location, string Description, string PreviousStatus,
        string? PhoneNumber, decimal? StartingPrice, string? PricingUnit, int PricingQuantity);
}