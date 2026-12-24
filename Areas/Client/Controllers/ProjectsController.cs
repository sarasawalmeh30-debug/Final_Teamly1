using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

[ApiController]
[Area("Client")]
[Authorize]
public sealed class ProjectsController(TeamlyDbContext db, UserManager<AppUser> users, ProjectWorkflowService workflow) : ControllerBase
{
    private string UserId => users.GetUserId(User)!;

    private Task<ServiceCategory?> FindCategory(string name) => db.ServiceCategories
        .FirstOrDefaultAsync(x => x.Name == name || x.Slug == name);

    [HttpGet("/api/clients/me")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> MyClientProfile() => Ok(await db.ClientProfiles.AsNoTracking()
        .Where(x => x.UserId == UserId)
        .Select(x => new { x.Id, x.Location, Name = x.User.DisplayName, x.User.Email, x.User.PhoneNumber, x.User.CreatedAt })
        .SingleOrDefaultAsync());

    [HttpPut("/api/clients/me")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> UpdateClientProfile(UpdateClientProfileDto d)
    {
        var profile = await db.ClientProfiles.Include(x => x.User).SingleOrDefaultAsync(x => x.UserId == UserId);
        if (profile is null) return NotFound();
        profile.User.DisplayName = d.DisplayName.Trim();
        profile.Location = string.IsNullOrWhiteSpace(d.Location) ? null : d.Location.Trim();
        await db.SaveChangesAsync();
        return Ok(new { profile.Id, profile.User.DisplayName, profile.Location, profile.User.Email });
    }

    [HttpPost("/api/projects")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> CreateProject(CreateProjectDto d)
    {
        var category = await FindCategory(d.ServiceCategory);
        var p = new Project
        {
            ClientUserId = UserId, Name = d.Name.Trim(), Description = d.Description?.Trim(), Location = d.Location.Trim(),
            ServiceCategory = category?.Name ?? d.ServiceCategory.Trim(), ServiceCategoryId = category?.Id,
            Budget = d.Budget, EventDate = d.EventDate, Status = ProjectStatus.Open
        };
        db.Projects.Add(p); await db.SaveChangesAsync();
        return Created($"/api/projects/{p.Id}", new { p.Id, p.Name, p.Status, p.CreatedAt });
    }

    [HttpGet("/api/projects/request-groups")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> RequestGroups()
    {
        return Ok(await db.Projects.AsNoTracking()
            .Where(p => p.ClientUserId == UserId)
            .OrderByDescending(p => p.UpdatedAt).ThenByDescending(p => p.Id)
            .Select(p => new {
                p.Id, p.Name, p.Location, p.Budget,
                canAdd = p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled,
                requests = p.Requests.OrderByDescending(r => r.CreatedAt).Select(r => new {
                    r.Id, r.ProviderProfileId, provider = r.Provider.DisplayBusinessName,
                    service = r.Booking == null ? r.Provider.ServiceCategory : r.Booking.Offer.ServiceCategory.Name,
                    status = r.Status.ToString()
                })
            }).ToListAsync());
    }

    [HttpGet("/api/projects")]
    public async Task<IActionResult> Projects([FromQuery] string? status, [FromQuery] string? search)
    {
        var q = db.Projects.AsNoTracking();
        if (User.IsInRole("Client")) q = q.Where(x => x.ClientUserId == UserId);
        else if (User.IsInRole("IndividualProvider") || User.IsInRole("CompanyProvider"))
            q = q.Where(x => x.Requests.Any(r => r.Provider.UserId == UserId));
        else if (User.IsInRole("CompanyEmployee"))
        {
            var companyId = await db.CompanyEmployees.Where(x => x.UserId == UserId && x.IsActive).Select(x => (int?)x.CompanyProviderProfileId).SingleOrDefaultAsync();
            if (companyId is null) return Forbid();
            q = q.Where(x => x.Requests.Any(r => r.ProviderProfileId == companyId));
        }
        else if (!User.IsInRole("Admin")) return Forbid();
        if (Enum.TryParse<ProjectStatus>(status, true, out var parsedStatus)) q = q.Where(x => x.Status == parsedStatus);
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(x => x.Name.Contains(search) || x.ServiceCategory.Contains(search) || x.Location.Contains(search));
        return Ok(await q.OrderByDescending(x => x.CreatedAt).Select(x => new
        {
            x.Id, x.Name, x.Description, x.Location, x.ServiceCategory, x.Budget, x.EventDate, x.Status, x.CreatedAt, x.UpdatedAt,
            Paid = db.UnlockedProjects.Any(p=>p.Id==x.Id),
            Client = x.Client.DisplayName, Requests = x.Requests.Count
        }).ToListAsync());
    }

    [HttpPut("/api/projects/{id:int}")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> UpdateProject(int id, UpdateProjectDto d)
    {
        var p = await db.Projects.SingleOrDefaultAsync(x => x.Id == id && x.ClientUserId == UserId);
        if (p is null) return NotFound();
        if (p.Status is ProjectStatus.Completed or ProjectStatus.Cancelled) return Conflict(new { error = "Closed projects cannot be edited." });
        var category = await FindCategory(d.ServiceCategory);
        p.Name = d.Name.Trim(); p.Description = d.Description?.Trim(); p.Location = d.Location.Trim();
        p.ServiceCategory = category?.Name ?? d.ServiceCategory.Trim(); p.ServiceCategoryId = category?.Id;
        p.Budget = d.Budget; p.EventDate = d.EventDate; p.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(); return Ok(new { p.Id, p.Name, p.Status, p.UpdatedAt });
    }

    [HttpDelete("/api/projects/{id:int}")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> DeleteProject(int id)
    {
        try
        {
            await workflow.CancelAsync(UserId, id);
            return NoContent();
        }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException e) { return Conflict(new { error = e.Message }); }
    }

    [HttpPost("/api/projects/{id:int}/complete")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> CompleteProject(int id)
    {
        var project = await db.Projects.Include(x => x.Requests)
            .SingleOrDefaultAsync(x => x.Id == id && x.ClientUserId == UserId);
        if (project is null) return NotFound(new { error = "Project was not found." });
        if (project.Status == ProjectStatus.Completed) return Ok(new { project.Id, Status = project.Status.ToString() });
        if (project.Status != ProjectStatus.InProgress || !project.Requests.Any(x => x.Status == RequestStatus.Accepted))
            return Conflict(new { error = "Only a project with an accepted provider can be marked complete." });

        if (project.Requests.Any(x=>x.Status==RequestStatus.Pending) ||
            !await db.UnlockedProjects.AnyAsync(x=>x.Id==id) ||
            await db.Bookings.AnyAsync(b => b.Request.ProjectId == id && b.Request.Status == RequestStatus.Accepted && b.Stage != "Completed"))
            return Conflict(new { error = "Finish every service agreement and balance first." });
        project.Status = ProjectStatus.Completed;
        project.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { project.Id, Status = project.Status.ToString(), project.UpdatedAt });
    }

    [HttpPost("/api/requests")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> CreateRequest(CreateRequestDto d)
    {
        try
        {
            var r = await workflow.RequestAsync(UserId, d.ProjectId, d.ProviderProfileId, d.Message,
                d.ReservationId, d.ScheduledFor, d.ScheduledDurationHours, d.OfferId, d.DeliveryLocation, d.DeliveryNotes, d.PackageCount);
            return Created($"/api/requests/{r.Id}", new { r.Id, r.ProjectId, r.ProviderProfileId, r.Status, r.CreatedAt, r.ResponseDueAt, r.ScheduledFor });
        }
        catch (KeyNotFoundException e) { return NotFound(new { error = e.Message }); }
        catch (InvalidOperationException e) { return Conflict(new { error = e.Message }); }
        catch (DbUpdateException) { return Conflict(new { error = "A request for this provider already exists on this project." }); }
    }

    [HttpGet("/api/requests")]
    public async Task<IActionResult> Requests([FromQuery] string? status)
    {
        var q = db.ProjectRequests.AsNoTracking();
        if (User.IsInRole("Client")) q = q.Where(x => x.Project.ClientUserId == UserId);
        else if (User.IsInRole("IndividualProvider") || User.IsInRole("CompanyProvider")) q = q.Where(x => x.Provider.UserId == UserId);
        else if (!User.IsInRole("Admin")) return Forbid();
        if (Enum.TryParse<RequestStatus>(status, true, out var parsed)) q = q.Where(x => x.Status == parsed);
        return Ok(await q.OrderByDescending(x => x.CreatedAt).Select(x => new
        {
            x.Id, x.ProjectId, Project = x.Project.Name, x.ProviderProfileId, Provider = x.Provider.DisplayBusinessName,
            Client = x.Project.Client.DisplayName, x.Message, x.Status, x.CreatedAt, x.RespondedAt, x.ResponseDueAt, x.ScheduledFor
        }).ToListAsync());
    }

    [HttpGet("/api/requests/inbox")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider,CompanyEmployee")]
    public async Task<IActionResult> Inbox()
    {
        var q = db.ProjectRequests.AsNoTracking();
        if (User.IsInRole("CompanyEmployee"))
        {
            var companyId = await db.CompanyEmployees.Where(x => x.UserId == UserId && x.IsActive).Select(x => (int?)x.CompanyProviderProfileId).SingleOrDefaultAsync();
            if (companyId is null) return Forbid();
            q = q.Where(x => x.ProviderProfileId == companyId);
        }
        else q = q.Where(x => x.Provider.UserId == UserId);
        return Ok(await q.OrderByDescending(x => x.CreatedAt).Select(x => new
        {
            x.Id, x.ProjectId, Project = x.Project.Name, Client = x.Project.Client.DisplayName,
            x.Project.Location, x.Project.EventDate, x.Project.Budget, x.Message,
            Status = x.Status.ToString(), x.CreatedAt, x.ResponseDueAt, x.ScheduledFor,
            RejectionReason = x.Status == RequestStatus.Rejected
                ? x.History.Where(h => h.NewStatus == RequestStatus.Rejected).OrderByDescending(h => h.ChangedAt).Select(h => h.Note).FirstOrDefault() : null,
            Provider = x.Provider.DisplayBusinessName, ProviderType = x.Provider.ProviderType, Service = x.Booking==null?x.Provider.ServiceCategory:x.Booking.Offer.ServiceCategory.Name,
            BookingId=(int?)x.Booking!.Id, x.PackageCount, x.ScheduledDurationHours, DeliveryNotes=x.Booking!.Notes, DeliveryLocation=x.Booking!.Location,
            ConversationId = x.Project.Conversations.Select(c => (int?)c.Id).FirstOrDefault(),
            TeamAssignments = x.CompanyAssignments.Select(a => new { a.Employee.Name, a.Status }),
            TeamApprovalReady = x.Provider.ProviderType != "Company" || x.CompanyAssignments.Any() && x.CompanyAssignments.All(a => a.Status == "Approved")
        }).ToListAsync());
    }

    [HttpPost("/api/requests/{id:int}/decision")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider,CompanyEmployee")]
    public async Task<IActionResult> Decide(int id, RequestDecisionDto d)
    {
        try
        {
            var ownerId = UserId;
            if (User.IsInRole("CompanyEmployee"))
            {
                var companyId = await db.CompanyEmployees.Where(x => x.UserId == UserId && x.IsActive).Select(x => (int?)x.CompanyProviderProfileId).SingleOrDefaultAsync();
                if (companyId is null) return Forbid();
                if (await db.ProviderProfiles.AnyAsync(x => x.Id == companyId && x.ProviderType == "Company"))
                    return Conflict(new { error = "Company employees should respond through their emailed project review. The company owner accepts the request after the whole team approves." });
                ownerId = await db.ProviderProfiles.Where(x => x.Id == companyId).Select(x => x.UserId).SingleAsync();
            }
            var r = await workflow.DecideAsync(ownerId, id, d.Accept, d.Reason);
            return Ok(new { r.Id, r.Status, r.RespondedAt });
        }
        catch (KeyNotFoundException e) { return NotFound(new { error = e.Message }); }
        catch (InvalidOperationException e) { return Conflict(new { error = e.Message }); }
    }

    [HttpGet("/api/projects/{id:int}/tracking")]
    [Authorize(Roles = "Client,IndividualProvider,CompanyProvider,CompanyEmployee,Admin")]
    public async Task<IActionResult> Tracking(int id)
    {
        // The owner and admins follow every request. A provider or its team only sees its own.
        var seesAll = User.IsInRole("Admin") || await db.Projects.AnyAsync(p => p.Id == id && p.ClientUserId == UserId);
        var ownProfileIds = seesAll ? [] : await db.ProviderProfiles
            .Where(p => p.UserId == UserId || p.Employees.Any(e => e.UserId == UserId && e.IsActive))
            .Select(p => p.Id).ToListAsync();
        if (!seesAll && !await db.ProjectRequests.AnyAsync(r => r.ProjectId == id && ownProfileIds.Contains(r.ProviderProfileId)))
            return NotFound();
        var project = await db.Projects.AsNoTracking().Where(p => p.Id == id).Select(p => new
        {
            p.Id, p.Name, p.Description, p.Location, p.ServiceCategory, p.Budget, p.EventDate, p.Status,
            Requests = p.Requests.Where(r => seesAll || ownProfileIds.Contains(r.ProviderProfileId)).OrderBy(r => r.CreatedAt).Select(r => new
            {
                r.Id, r.ProviderProfileId, Provider = r.Provider.DisplayBusinessName, Service = r.Booking == null ? r.Provider.ServiceCategory : r.Booking.Offer.ServiceCategory.Name,
                Snapshot = r.Booking == null ? null : r.Booking.Snapshot,
                r.PackageCount, r.ScheduledDurationHours, r.Provider.StartingPrice, r.Provider.PricingUnit, r.Provider.PricingQuantity,
                Status = r.Status.ToString(), r.Message, r.CreatedAt, r.RespondedAt, r.ResponseDueAt, r.ScheduledFor,
                History = r.History.OrderBy(h => h.ChangedAt).Select(h => new
                {
                    PreviousStatus = h.PreviousStatus.HasValue ? h.PreviousStatus.Value.ToString() : null,
                    NewStatus = h.NewStatus.ToString(), h.Note, h.ChangedAt
                })
            }),
            ConversationId = p.Conversations.Select(c => (int?)c.Id).FirstOrDefault()
        }).SingleOrDefaultAsync();
        if (project is null) return NotFound();
        return Ok(new
        {
            project.Id, project.Name, project.Description, project.Location, project.ServiceCategory, project.Budget,
            project.EventDate, project.Status, project.ConversationId,
            Requests = project.Requests.Select(r => new
            {
                r.Id, r.ProviderProfileId, r.Provider, r.Service, r.Status, r.Message,
                r.CreatedAt, r.RespondedAt, r.ResponseDueAt, r.ScheduledFor, r.History,
                // Use the agreed price when available. Legacy requests only have the listed rate.
                ProviderBudget = r.Snapshot != null
                    ? System.Text.Json.JsonSerializer.Deserialize<Terms>(r.Snapshot)!.Price * r.PackageCount
                    : r.PricingUnit == "hour"
                        ? r.StartingPrice * r.ScheduledDurationHours / Math.Max(1, r.PricingQuantity)
                        : r.StartingPrice * r.PackageCount
            })
        });
    }

    [HttpGet("/api/projects/{projectId:int}/requests/{requestId:int}/recommendations")]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> Recommendations(int projectId, int requestId)
    {
        var request = await db.ProjectRequests.AsNoTracking()
            .Where(r => r.Id == requestId && r.ProjectId == projectId && r.Project.ClientUserId == UserId)
            .Select(r => new {
                r.Status, r.Project.Location, r.Message,
                bookedService = r.Booking == null ? null : r.Booking.Offer.ServiceCategory.Name,
                providerServices = r.Provider.ServiceCategory, projectServices = r.Project.ServiceCategory
            })
            .SingleOrDefaultAsync();
        if (request is null) return NotFound();
        if (request.Status is not (RequestStatus.Rejected or RequestStatus.Expired))
            return Conflict(new { error = "Recommendations are available after a provider declines or the request expires." });
        var comparer = StringComparer.OrdinalIgnoreCase;
        static string[] Services(string? names) =>
            (names ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        // A booked offer is authoritative. Older requests stored the service in the generated message.
        var requested = Services(request.bookedService);
        if (requested.Length == 0)
        {
            const string prefix = "Please contact me about ";
            var message = request.Message ?? "";
            var end = message.IndexOf(" on ", StringComparison.Ordinal);
            if (message.StartsWith(prefix, StringComparison.Ordinal) && end > prefix.Length)
                requested = Services(message[prefix.Length..end]);
            else
            {
                var offered = Services(request.providerServices);
                requested = offered.Length == 1 ? offered : offered.Intersect(Services(request.projectServices), comparer).ToArray();
            }
        }
        if (requested.Length == 0) return Ok(Array.Empty<object>());

        var alreadyRequested = db.ProjectRequests.Where(r => r.ProjectId == projectId).Select(r => r.ProviderProfileId);
        var candidates = await db.ProviderProfiles.AsNoTracking()
            .Where(p => p.IsActive && p.ApprovalStatus == "Approved" && !alreadyRequested.Contains(p.Id))
            .Select(p => new
            {
                p.Id, Name = p.DisplayBusinessName, p.ProviderType, p.ServiceCategory,
                HasOffers = p.Offers.Any(),
                Offers = p.Offers.Where(o => o.State == "Approved" && o.ServiceCategory.IsActive)
                    .OrderByDescending(o => o.Id).Select(o => new { o.Id, o.ServiceCategory.Name }).ToList(),
                p.Location, p.Description, p.StartingPrice,
                Rating = p.Reviews.Select(r => (double?)r.Rating).Average(), ReviewCount = p.Reviews.Count
            }).ToListAsync();

        var tiers = await ProviderPlans.Tiers(db);
        var ranked = candidates.Select(p =>
        {
            var offer = p.Offers.FirstOrDefault(o => requested.Contains(o.Name, comparer));
            var service = p.HasOffers ? offer?.Name : Services(p.ServiceCategory).FirstOrDefault(s => requested.Contains(s, comparer));
            return new { p.Id, p.Name, p.ProviderType, Service = service, OfferId = offer?.Id,
                p.Location, p.Description, p.StartingPrice, p.Rating, p.ReviewCount, PlanTier = tiers.GetValueOrDefault(p.Id) };
        }).Where(p => p.Service != null)
          .OrderByDescending(p => p.Location.Contains(request.Location, StringComparison.OrdinalIgnoreCase))
          .ThenByDescending(p => p.PlanTier).ThenByDescending(p => p.Rating ?? 0).ThenBy(p => p.Id).Take(9);
        return Ok(ranked);
    }

    [HttpGet("/api/projects/{id:int}/meeting")]
    [Authorize]
    public async Task<IActionResult> GetMeeting(int id)
    {
        var conversation = await db.Conversations.Include(c => c.Participants)
            .SingleOrDefaultAsync(c => c.ProjectId == id);
        if (conversation is null) return NotFound(new { error = "A meeting becomes available when a provider accepts a request." });
        if (!conversation.Participants.Any(p => p.UserId == UserId) && !User.IsInRole("Admin")) return NotFound();
        if (string.IsNullOrWhiteSpace(conversation.RoomName))
        {
            conversation.RoomName = $"teamly-{Guid.NewGuid():N}";
            await db.SaveChangesAsync();
        }
        return Ok(new { projectId = id, conversationId = conversation.Id, roomName = conversation.RoomName });
    }
}
