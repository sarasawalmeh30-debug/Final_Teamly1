using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Admin.Controllers;

[ApiController]
[Area("Admin")]
[Authorize(Roles = "Admin")]
public sealed class AdminController(TeamlyDbContext db, UserManager<AppUser> users, IWebHostEnvironment environment) : ControllerBase
{
    private string UserId => users.GetUserId(User)!;

    [HttpGet("/api/admin/services")]
    public async Task<IActionResult> GetServices() => Ok((await db.ServiceCategories.AsNoTracking()
        .OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Slug, x.Description, x.IsActive, x.FulfillmentType }).ToListAsync())
        .Select(x=>new { x.Id, x.Name, x.Slug, x.Description, x.IsActive, x.FulfillmentType, imageUrl=ServicePhotos.Url(environment.WebRootPath,x.Id,x.Slug) }));

    [HttpPost("/api/admin/services"), Consumes("application/json")]
    public Task<IActionResult> CreateService(CreateServiceCategoryDto input) => SaveService(input, null);

    [HttpPost("/api/admin/services"), Consumes("multipart/form-data"), RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UploadService([FromForm] CreateServiceCategoryDto input, [FromForm] IFormFile image)
    {
        var photo = await ServicePhotos.Prepare(image);
        if (photo == null) return BadRequest(new { error = "Choose a valid JPG, PNG or WEBP up to 5 MB and 20 megapixels." });
        return await SaveService(input, photo);
    }

    private async Task<IActionResult> SaveService(CreateServiceCategoryDto input, byte[]? photo)
    {
        var name = input.Name.Trim();
        if (string.IsNullOrWhiteSpace(name)) return BadRequest(new { error = "Enter a service name." });
        var category = await db.ServiceCategories.FirstOrDefaultAsync(x => x.Name.ToLower() == name.ToLower());
        if (category?.IsActive == true) return Conflict(new { error = "A service with this name already exists." });
        var create = category == null;
        if (category == null)
        {
            var baseSlug = System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
            if (baseSlug.Length == 0) baseSlug = "service";
            var slug = baseSlug;
            var suffix = 2;
            while (await db.ServiceCategories.AnyAsync(x => x.Slug == slug)) slug = $"{baseSlug}-{suffix++}";
            category = new ServiceCategory { Name = name, Slug = slug };
            db.ServiceCategories.Add(category);
        }
        category.IsActive = true;
        category.Description = input.Description?.Trim() ?? "";
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.SaveChangesAsync();
        if (photo != null)
        {
            var path = ServicePhotos.PathFor(environment.WebRootPath, category.Id);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                await System.IO.File.WriteAllBytesAsync(temp, photo);
                System.IO.File.Move(temp, path, true);
            }
            finally { System.IO.File.Delete(temp); }
        }
        await tx.CommitAsync();
        var result = new { category.Id, category.Name, category.Slug, category.Description, category.IsActive,
            imageUrl=ServicePhotos.Url(environment.WebRootPath,category.Id,category.Slug) };
        return create ? Created("/api/services", result) : Ok(result);
    }

    [HttpDelete("/api/admin/services/{id:int}")]
    public async Task<IActionResult> DeactivateService(int id)
    {
        var category = await db.ServiceCategories.SingleOrDefaultAsync(x => x.Id == id);
        if (category is null) return NotFound(new { error = "Service was not found." });
        var providerServices = await db.ProviderProfiles.AsNoTracking()
            .Where(x => x.ServiceCategoryId == id || x.ServiceCategory.Contains(category.Name))
            .Select(x => new { x.Id, x.DisplayBusinessName, x.ServiceCategory, x.ServiceCategoryId })
            .ToListAsync();
        var assignedProviders = providerServices.Where(provider => provider.ServiceCategoryId == id ||
            provider.ServiceCategory.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Contains(category.Name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (assignedProviders.Count > 0)
            return Conflict(new { error = $"This service cannot be deleted because {assignedProviders.Count} provider account(s) currently offer it. Remove the service from those provider profiles first." });
        category.IsActive = false;
        await db.SaveChangesAsync();
        return Ok(new { category.Id, category.IsActive });
    }

    [HttpGet("/api/admin/summary")]
    public async Task<IActionResult> AdminSummary() => Ok(new
    {
        clients = await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id where role.Name == "Client" select ur.UserId).CountAsync(),
        providers = await db.ProviderProfiles.CountAsync(), projects = await db.Projects.CountAsync(),
        requests = await db.ProjectRequests.CountAsync(), payments = await db.Payments.CountAsync(),
        notifications = await db.Notifications.CountAsync(), services = await db.ServiceCategories.CountAsync()
    });

    [HttpGet("/api/admin/reviews")]
    public async Task<IActionResult> Reviews() => Ok(await db.Reviews.AsNoTracking()
        .OrderByDescending(x => x.CreatedAt)
        .Select(x => new
        {
            x.Id,
            x.Rating,
            x.Comment,
            x.CreatedAt,
            projectId = x.ProjectId,
            projectName = x.Project.Name,
            client = x.Reviewer.DisplayName,
            clientEmail = x.Reviewer.Email,
            providerProfileId = x.ProviderProfileId,
            provider = x.Provider.DisplayBusinessName,
            service = x.Provider.Category != null ? x.Provider.Category.Name : x.Provider.ServiceCategory
        }).ToListAsync());

    [HttpGet("/api/admin/contact-messages")]
    public async Task<IActionResult> ContactMessages() => Ok(await db.ContactMessages.AsNoTracking()
        .OrderByDescending(x => x.SubmittedAt)
        .Select(x => new { x.Id, x.Name, x.Email, x.Subject, message = x.Body, x.Source, x.Status, x.SubmittedAt })
        .ToListAsync());

    [HttpGet("/api/admin/project-messages")]
    public async Task<IActionResult> ProjectMessages() => Ok(await db.Messages.AsNoTracking()
        .OrderByDescending(x => x.SentAt).Take(500)
        .Select(x => new
        {
            x.Id,
            sender = x.Sender.DisplayName,
            senderEmail = x.Sender.Email,
            projectId = x.Conversation.ProjectId,
            project = x.Conversation.Project.Name,
            client = x.Conversation.Project.Client.DisplayName,
            x.Body,
            x.AttachmentName,
            x.AttachmentUrl,
            x.SentAt
        }).ToListAsync());

    [HttpPut("/api/admin/providers/{id:int}")]
    public async Task<IActionResult> UpdateProvider(int id, UpdateAdminProviderDto d)
    {
        var provider = await db.ProviderProfiles.Include(x => x.User).SingleOrDefaultAsync(x => x.Id == id);
        if (provider is null) return NotFound(new { error = "Provider was not found." });

        var name = d.DisplayBusinessName.Trim();
        var email = d.Email.Trim();
        var duplicate = await users.FindByEmailAsync(email);
        if (duplicate is not null && duplicate.Id != provider.UserId)
            return Conflict(new { error = "That email address is already assigned to another account." });

        // Setting an email clears its confirmation, so leave an unchanged one alone.
        if (!string.Equals(email, provider.User.Email, StringComparison.OrdinalIgnoreCase))
        {
            var previousUserName = provider.User.UserName;
            var userNameResult = await users.SetUserNameAsync(provider.User, email);
            if (!userNameResult.Succeeded)
                return BadRequest(new { error = string.Join(" ", userNameResult.Errors.Select(x => x.Description)) });

            var emailResult = await users.SetEmailAsync(provider.User, email);
            if (!emailResult.Succeeded)
            {
                await users.SetUserNameAsync(provider.User, previousUserName);
                return BadRequest(new { error = string.Join(" ", emailResult.Errors.Select(x => x.Description)) });
            }
        }

        provider.DisplayBusinessName = name;
        if (d.Status == "active" && provider.ApprovalStatus != "Approved")
            return Conflict(new { error = "Use Provider Approvals to review this account." });
        provider.IsActive = d.Status == "active";
        if (!provider.IsActive) provider.ApprovalStatus = "Suspended";
        await db.SaveChangesAsync();
        return Ok(new { provider.Id, name = provider.DisplayBusinessName, email = provider.User.Email,
            status = provider.IsActive ? "active" : "inactive" });
    }

    [HttpPut("/api/admin/clients/{id}")]
    public async Task<IActionResult> UpdateClient(string id, UpdateAdminClientDto d)
    {
        var client = await users.FindByIdAsync(id);
        if (client is null || !await users.IsInRoleAsync(client, "Client")) return NotFound(new { error = "Client was not found." });
        var email = d.Email.Trim();
        var duplicate = await users.FindByEmailAsync(email);
        if (duplicate is not null && duplicate.Id != client.Id)
            return Conflict(new { error = "That email address is already assigned to another account." });

        // Setting an email clears its confirmation, so leave an unchanged one alone.
        if (!string.Equals(email, client.Email, StringComparison.OrdinalIgnoreCase))
        {
            var previousUserName = client.UserName;
            var userNameResult = await users.SetUserNameAsync(client, email);
            if (!userNameResult.Succeeded)
                return BadRequest(new { error = string.Join(" ", userNameResult.Errors.Select(x => x.Description)) });
            var emailResult = await users.SetEmailAsync(client, email);
            if (!emailResult.Succeeded)
            {
                await users.SetUserNameAsync(client, previousUserName);
                return BadRequest(new { error = string.Join(" ", emailResult.Errors.Select(x => x.Description)) });
            }
        }

        client.DisplayName = d.DisplayName.Trim();
        await users.SetLockoutEnabledAsync(client, true);
        await users.SetLockoutEndDateAsync(client, d.Status == "active" ? null : DateTimeOffset.MaxValue);
        return Ok(new { id = client.Id, name = client.DisplayName, email = client.Email,
            status = client.LockoutEnd > DateTimeOffset.UtcNow ? "inactive" : "active" });
    }

    [HttpPut("/api/admin/notifications/{id:int}/read")]
    public async Task<IActionResult> MarkNotificationRead(int id)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(x => x.Id == id);
        if (notification is null) return NotFound(new { error = "Notification was not found." });
        notification.ReadAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { notification.Id, notification.ReadAt });
    }

    [HttpGet("/api/admin/dashboard")]
    public async Task<IActionResult> AdminDashboard(bool allNotifications = false)
    {
        var clientIds = await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id
            where role.Name == "Client" select ur.UserId).ToListAsync();
        var clients = await db.Users.AsNoTracking().Where(x => clientIds.Contains(x.Id)).Select(x => new
        {
            id = x.Id, name = x.DisplayName, email = x.Email, phone = x.PhoneNumber,
            type = "client", status = x.LockoutEnd != null && x.LockoutEnd > DateTimeOffset.UtcNow ? "inactive" : "active",
            created = x.CreatedAt, location = x.ClientProfile != null ? x.ClientProfile.Location : null
        }).ToListAsync();
        var providerRows = await db.ProviderProfiles.AsNoTracking().Select(x => new
        {
            id = x.Id, name = x.DisplayBusinessName, email = x.User.Email, phone = x.User.PhoneNumber,
            type = x.ProviderType == "Company" ? "company" : "individual", status = x.IsActive ? "active" : "inactive",
            created = x.CreatedAt, services = x.ServiceCategory.Split(", ", StringSplitOptions.RemoveEmptyEntries),
            location = x.Location, startingPrice = x.StartingPrice
        }).ToListAsync();
        var employeeRows = await db.CompanyEmployees.AsNoTracking().Select(x => new
        {
            companyId = x.CompanyProviderProfileId, employeeId = x.Id, name = x.Name, email = x.Email,
            position = x.Position, isActive = x.IsActive, joinedAt = x.JoinedAt
        }).ToListAsync();
        var assignmentRows = await db.CompanyRequestAssignments.AsNoTracking().Select(x => new
        {
            employeeId = x.CompanyEmployeeId, project = x.Request.Project.Name,
            client = x.Request.Project.Client.DisplayName, service = x.Request.Project.ServiceCategory,
            eventDate = x.Request.Project.EventDate, scheduledFor = x.Request.ScheduledFor,
            assignmentStatus = x.Status, requestStatus = x.Request.Status, emailSent = x.InvitationEmailSent
        }).ToListAsync();
        var assignmentsByEmployee = assignmentRows.GroupBy(x => x.employeeId).ToDictionary(group => group.Key, group => group.Select(x => (object)new
        {
            x.project, x.client, x.service, x.eventDate, x.scheduledFor,
            status = x.assignmentStatus, requestStatus = x.requestStatus.ToString(), x.emailSent
        }).ToArray());
        var employeesByCompany = employeeRows.GroupBy(x => x.companyId).ToDictionary(group => group.Key, group => group.Select(employee => (object)new
        {
            employeeId = employee.employeeId, employee.name, employee.email,
            position = employee.position, specialty = employee.position, employee.isActive, employee.joinedAt,
            work = assignmentsByEmployee.GetValueOrDefault(employee.employeeId) ?? Array.Empty<object>()
        }).ToArray());
        var providers = providerRows.Select(provider => new
        {
            provider.id, provider.name, provider.email, provider.phone, provider.type, provider.status,
            provider.created, provider.services, provider.location, provider.startingPrice,
            authorizedProviders = employeesByCompany.GetValueOrDefault(provider.id) ?? Array.Empty<object>()
        }).ToList();
        var projectRows = await db.Projects.AsNoTracking().Select(x => new
        {
            id = x.Id, name = x.Name, clientId = x.ClientUserId, client = x.Client.DisplayName,
            services = new[] { x.ServiceCategory }, budget = x.Budget ?? 0,
            status = x.Status == ProjectStatus.Completed ? "completed" : x.Status == ProjectStatus.Cancelled ? "cancelled" : x.Status == ProjectStatus.Draft ? "pending" : "active",
            created = x.CreatedAt
        }).ToListAsync();
        var projectProviderLinks = await db.ProjectRequests.AsNoTracking().Select(r => new
        {
            r.ProjectId, providerId = r.ProviderProfileId, provider = r.Provider.DisplayBusinessName
        }).ToListAsync();
        var providersByProject = projectProviderLinks.GroupBy(x => x.ProjectId)
            .ToDictionary(g => g.Key, g => g.GroupBy(x => x.providerId).Select(group => group.First()).ToList());
        var projects = projectRows.Select(project =>
        {
            var linkedProviders = providersByProject.GetValueOrDefault(project.id) ?? [];
            return new
            {
                project.id, project.name, project.clientId, project.client,
                providerId = linkedProviders.FirstOrDefault()?.providerId,
                providerIds = linkedProviders.Select(x => x.providerId).ToArray(),
                providers = linkedProviders.Select(x => new { id = x.providerId, name = x.provider }).ToArray(),
                provider = string.Join(", ", linkedProviders.Select(x => x.provider)),
                project.services, project.budget, project.status, project.created
            };
        }).ToList();
        var requests = await db.ProjectRequests.AsNoTracking().Select(x => new
        {
            id = x.Id, projectId = x.ProjectId, project = x.Project.Name, client = x.Project.Client.DisplayName,
            providerId = x.ProviderProfileId, provider = x.Provider.DisplayBusinessName,
            service = x.Project.ServiceCategory,
            status = x.Status == RequestStatus.Pending ? "pending" : x.Status.ToString().ToLowerInvariant(), created = x.CreatedAt
        }).ToListAsync();
        var transactions = await db.Payments.AsNoTracking().Select(x => new
        {
            id = x.Id, payer = x.Client.DisplayName, project = x.Project.Name, projectId = x.ProjectId,
            paymentType = x.PaymentType, bookingId = x.BookingId, balanceAfter = x.BalanceAfter, reference = x.ProviderReference,
            provider = x.Booking == null ? null : x.Booking.Request.Provider.DisplayBusinessName,
            amount = x.Amount, commission = x.PaymentType == "TEAMLY fee" ? x.Amount : 0m, method = x.Method, status = x.Status.ToLowerInvariant(), created = x.CreatedAt
        }).ToListAsync();
        var subscriptions = await db.Subscriptions.AsNoTracking().Select(x => new
        {
            id = x.Id, providerId = x.ProviderProfileId, provider = x.Provider.DisplayBusinessName,
            type = x.Provider.ProviderType.ToLowerInvariant(), plan = x.PlanName, price = x.Price,
            currency = x.Currency, status = x.Status.ToLowerInvariant(), created = x.StartedAt, renewal = x.RenewsAt
        }).ToListAsync();
        var serviceNames = await db.ServiceCategories.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => x.Name).ToListAsync();
        var conversations = await db.Conversations.AsNoTracking().OrderByDescending(x => x.CreatedAt).Select(x => new
        {
            id = x.Id, projectId = x.ProjectId, project = x.Project.Name,
            participants = x.Participants.Select(p => p.User.DisplayName),
            messages = x.Messages.OrderBy(m => m.SentAt).Select(m => new { m.Id, sender = m.Sender.DisplayName, m.Body, m.SentAt })
        }).ToListAsync();
        IQueryable<Notification> notices = db.Notifications.AsNoTracking().OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id);
        if (!allNotifications) notices = notices.Take(500);
        var notifications = await notices.Select(x => new
        {
            id = x.Id, user = x.User.DisplayName, x.Kind, x.Title, x.Body, x.Link, x.CreatedAt, x.ReadAt
        }).ToListAsync();        var admin = await users.GetUserAsync(User);
        return Ok(new { isDemo = false, admin = new { name = admin?.DisplayName ?? "Admin" }, services = serviceNames,
            clients, providers, projects, requests, transactions, subscriptions, conversations, notifications });
    }
}
