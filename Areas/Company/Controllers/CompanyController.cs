using Microsoft.AspNetCore.Authorization;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Company.Controllers;

[ApiController]
[Area("Company")]
[Authorize]
public sealed class CompanyController(TeamlyDbContext db, UserManager<AppUser> users, TeamlyEmailSender emailSender, IConfiguration configuration) : ControllerBase
{
    private string UserId => users.GetUserId(User)!;

    [HttpDelete("/api/company/me/gmail")]
    [Authorize(Roles = "CompanyProvider")]
    public async Task<IActionResult> DisconnectGmail(CancellationToken cancellationToken)
    {
        var company = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == UserId && x.ProviderType == "Company", cancellationToken);
        if (company is null) return NotFound();
        company.ProtectedGmailAppPassword = null;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
    [HttpGet("/api/company/me/employees")]
    [Authorize(Roles = "CompanyProvider,Admin")]
    public async Task<IActionResult> Employees()
    {
        var q = db.CompanyEmployees.AsNoTracking();
        if (!User.IsInRole("Admin")) q = q.Where(x => x.Company.UserId == UserId);
        return Ok(await q.OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Email, x.Position, x.IsActive, x.JoinedAt }).ToListAsync());
    }

    [HttpPost("/api/company/me/employees")]
    [Authorize(Roles = "CompanyProvider")]
    public async Task<IActionResult> AddEmployee(CreateEmployeeDto d)
    {
        var company = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == UserId && x.ProviderType == "Company");
        if (company is null) return NotFound();
        var email = d.Email.Trim();
        var prior = await db.CompanyEmployees.SingleOrDefaultAsync(x => x.CompanyProviderProfileId == company.Id && x.Email == email);
        if (prior is { IsActive: true }) return Conflict(new { error = "This email is already on your company team." });
        var linkedUser = await users.FindByEmailAsync(email);
        if (linkedUser is not null && !await users.IsInRoleAsync(linkedUser, "CompanyEmployee")) linkedUser = null;
        if (linkedUser is not null && await db.CompanyEmployees.AnyAsync(x => x.UserId == linkedUser.Id && x.IsActive))
            return Conflict(new { error = "This employee already belongs to a company." });
        if (prior is not null)
        {
            prior.Name = d.Name.Trim(); prior.Position = d.Position.Trim(); prior.UserId = linkedUser?.Id; prior.IsActive = true;
            await db.SaveChangesAsync();
            return Ok(new { prior.Id, prior.Name, prior.Email, prior.Position, prior.IsActive, prior.JoinedAt });
        }
        var row = new CompanyEmployee
        {
            CompanyProviderProfileId = company.Id, UserId = linkedUser?.Id,
            Name = d.Name.Trim(), Email = email, Position = d.Position.Trim()
        };
        db.CompanyEmployees.Add(row); await db.SaveChangesAsync();
        return Created("/api/company/me/employees", new { row.Id, row.Name, row.Email, row.Position, row.IsActive, row.JoinedAt });
    }

    [HttpPost("/api/company/me/employees/{id:int}/task-email")]
    [Authorize(Roles = "CompanyProvider")]
    public async Task<IActionResult> EmailEmployeeTask(int id, DirectEmployeeTaskDto input, CancellationToken cancellationToken)
    {
        var employee = await db.CompanyEmployees.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.IsActive && x.Company.UserId == UserId &&
                x.Company.ProviderType == "Company", cancellationToken);
        if (employee is null) return NotFound(new { error = "Active employee not found." });
        if (!Uri.TryCreate(configuration["AccountEmail:PublicBaseUrl"], UriKind.Absolute, out var site) ||
            site.Scheme != Uri.UriSchemeHttps)
            return StatusCode(503, new { error = "Configure the TEAMLY public HTTPS address before sending invitations." });
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var invitation = new EmployeeTaskInvitation {
            EmployeeId = employee.Id, Project = input.Project.Trim(), Role = input.Role.Trim(),
            Instructions = input.Note?.Trim(), TokenHash = HashToken(token), ExpiresAt = DateTime.UtcNow.AddDays(7)
        };
        db.EmployeeTaskInvitations.Add(invitation);
        await db.SaveChangesAsync(cancellationToken);
        var url = new Uri(site, "/employee-task/reply?token=" + token).AbsoluteUri;
        var result = await emailSender.SendDirectTaskAsync(employee, input, url, cancellationToken);
        invitation.EmailSent = result.Sent;
        await db.SaveChangesAsync(CancellationToken.None);
        return result.Sent ? Ok(new { sent = true }) : StatusCode(503, new { error = result.Error });
    }

    [HttpGet("/api/company/me/task-replies")]
    [Authorize(Roles = "CompanyProvider")]
    public async Task<IActionResult> TaskReplies(CancellationToken cancellationToken) =>
        Ok(await db.EmployeeTaskInvitations.AsNoTracking().Where(x => x.Employee.Company.UserId == UserId)
            .OrderByDescending(x => x.Id).Select(x => new { employee = x.Employee.Name, x.Project, x.Role,
                x.EmailSent, x.Available, x.ResponseNote, x.RespondedAt, x.ExpiresAt }).ToListAsync(cancellationToken));

    [HttpDelete("/api/company/me/employees/{id:int}")]
    [Authorize(Roles = "CompanyProvider")]
    public async Task<IActionResult> RemoveEmployee(int id)
    {
        var row = await db.CompanyEmployees.SingleOrDefaultAsync(x => x.Id == id && x.Company.UserId == UserId);
        if (row is null) return NotFound();
        if (await db.CompanyRequestAssignments.AnyAsync(x => x.CompanyEmployeeId == id && x.Status == "Pending" && x.TokenExpiresAt > DateTime.UtcNow))
            return Conflict(new { error = "Reassign or wait for this employee's pending project reviews before removing them." });
        row.IsActive = false; await db.SaveChangesAsync(); return NoContent();
    }

    [HttpGet("/api/company/me/requests")]
    [Authorize(Roles = "CompanyProvider")]
    public async Task<IActionResult> CompanyRequests()
    {
        var q = db.ProjectRequests.AsNoTracking().Where(x => x.Provider.UserId == UserId && x.Provider.ProviderType == "Company");
        return Ok(await q.OrderByDescending(x => x.CreatedAt).Select(x => new
        {
            x.Id, Status = x.Status.ToString(), x.CreatedAt, x.ResponseDueAt, x.ScheduledFor, x.ScheduledDurationHours, x.Message,
            Project = x.Project.Name, x.Project.Description, x.Project.Location, Service = x.Project.ServiceCategory,
            x.Project.Budget, EventDate = x.Project.EventDate, Client = x.Project.Client.DisplayName,
            Assignments = x.CompanyAssignments.Select(a => new { a.Id, a.CompanyEmployeeId, Employee = a.Employee.Name, a.Employee.Email, a.Employee.Position, a.Status, a.RespondedAt, a.InvitationEmailSent, a.InvitationEmailError, a.CompanyNote })
        }).ToListAsync());
    }

    [HttpPost("/api/company/me/requests/{requestId:int}/assignments")]
    [Authorize(Roles = "CompanyProvider")]
    public async Task<IActionResult> AssignEmployees(int requestId, AssignCompanyEmployeesDto input, CancellationToken cancellationToken)
    {
        var request = await db.ProjectRequests.Include(x => x.Project).ThenInclude(x => x.Client).Include(x => x.Provider)
            .SingleOrDefaultAsync(x => x.Id == requestId && x.Provider.UserId == UserId && x.Provider.ProviderType == "Company", cancellationToken);
        if (request is null) return NotFound(new { error = "Company request not found." });
        if (request.Status != RequestStatus.Pending || request.ResponseDueAt <= DateTime.UtcNow)
            return Conflict(new { error = "This request is no longer waiting for a company response." });
        var ids = input.EmployeeIds.Distinct().ToArray();
        var employees = await db.CompanyEmployees.Where(x => x.CompanyProviderProfileId == request.ProviderProfileId && x.IsActive && ids.Contains(x.Id)).ToListAsync(cancellationToken);
        if (employees.Count != ids.Length) return BadRequest(new { error = "Choose active employees from this company only." });

        if (input.EmployeeNotes?.Any(pair => !ids.Contains(pair.Key) || pair.Value is null || pair.Value.Length > 1000) == true)
            return BadRequest(new { error = "Instructions must belong to a selected employee and fit within 1000 characters." });
        var previous = await db.CompanyRequestAssignments.Where(x => x.ProjectRequestId == requestId).ToListAsync(cancellationToken);
        db.CompanyRequestAssignments.RemoveRange(previous);
        var created = new List<(CompanyRequestAssignment Assignment, string Token)>();
        foreach (var employee in employees)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var assignment = new CompanyRequestAssignment
            {
                Request = request, Employee = employee, CompanyNote = (input.EmployeeNotes?.GetValueOrDefault(employee.Id) ?? input.Note)?.Trim(), Status = "Pending",
                TokenHash = HashToken(token), TokenExpiresAt = request.ResponseDueAt ?? DateTime.UtcNow.AddHours(48)
            };
            db.CompanyRequestAssignments.Add(assignment);
            created.Add((assignment, token));
        }
        await db.SaveChangesAsync(cancellationToken);

        foreach (var item in created)
        {
            var link = $"{Request.Scheme}://{Request.Host}/Company/EmployeeReview/Index?token={Uri.EscapeDataString(item.Token)}";
            var result = await emailSender.SendCompanyAsync(request.ProviderProfileId, item.Assignment.Employee.Email,
                $"TEAMLY project review: {request.Project.Name}", BuildAssignmentEmail(item.Assignment.Employee, request, item.Assignment.CompanyNote, link), cancellationToken);
            item.Assignment.InvitationEmailSent = result.Sent;
            item.Assignment.InvitationEmailError = result.Error;
        }
        await db.SaveChangesAsync(cancellationToken);
        return Ok(new
        {
            emailConfigured = created.All(x => x.Assignment.InvitationEmailSent),
            message = created.All(x => x.Assignment.InvitationEmailSent) ? "Request details emailed to the selected employees by TEAMLY." : "Assignments saved, but one or more invitation emails were not sent. Use Resend to retry delivery.",
            assignments = created.Select(x => new { x.Assignment.Id, employee = x.Assignment.Employee.Name, x.Assignment.Status, x.Assignment.InvitationEmailSent, x.Assignment.InvitationEmailError })
        });
    }

    [HttpPost("/api/company/me/assignments/{id:int}/resend")]
    [Authorize(Roles = "CompanyProvider")]
    public async Task<IActionResult> ResendAssignment(int id, CancellationToken cancellationToken)
    {
        var assignment = await db.CompanyRequestAssignments.Include(x => x.Employee).Include(x => x.Request).ThenInclude(x => x.Project).ThenInclude(x => x.Client)
            .Include(x => x.Request).ThenInclude(x => x.Provider)
            .SingleOrDefaultAsync(x => x.Id == id && x.Request.Provider.UserId == UserId, cancellationToken);
        if (assignment is null) return NotFound();
        if (assignment.Status != "Pending" || assignment.Request.Status != RequestStatus.Pending || assignment.TokenExpiresAt <= DateTime.UtcNow)
            return Conflict(new { error = "This employee invitation is no longer active." });
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        assignment.TokenHash = HashToken(token);
        var link = $"{Request.Scheme}://{Request.Host}/Company/EmployeeReview/Index?token={Uri.EscapeDataString(token)}";
        var result = await emailSender.SendCompanyAsync(assignment.Request.ProviderProfileId, assignment.Employee.Email,
            $"TEAMLY project review: {assignment.Request.Project.Name}", BuildAssignmentEmail(assignment.Employee, assignment.Request, assignment.CompanyNote, link), cancellationToken);
        assignment.InvitationEmailSent = result.Sent;
        assignment.InvitationEmailError = result.Error;
        await db.SaveChangesAsync(cancellationToken);
        return result.Sent ? Ok(new { message = "Invitation email sent." }) : StatusCode(503, new { error = result.Error });
    }

    [HttpGet("/api/company/employee-review")]
    [AllowAnonymous]
    public async Task<IActionResult> EmployeeReview([FromQuery, Required] string token, CancellationToken cancellationToken)
    {
        var hash = HashToken(token);
        var data = await db.CompanyRequestAssignments.AsNoTracking().Where(x => x.TokenHash == hash && x.TokenExpiresAt > DateTime.UtcNow)
            .Select(x => new
            {
                x.Status, employee = x.Employee.Name, x.CompanyNote, x.TokenExpiresAt,
                Project = x.Request.Project.Name, x.Request.Project.Description, x.Request.Project.Location,
                Service = x.Request.Project.ServiceCategory, x.Request.Project.Budget, EventDate = x.Request.Project.EventDate,
                Client = x.Request.Project.Client.DisplayName, x.Request.Message, x.Request.ScheduledFor,
                Provider = x.Request.Provider.DisplayBusinessName
            }).SingleOrDefaultAsync(cancellationToken);
        return data is null ? NotFound(new { error = "This review link is invalid or expired." }) : Ok(data);
    }

    [HttpPost("/api/company/employee-review")]
    [AllowAnonymous]
    public async Task<IActionResult> RespondToAssignment(CompanyEmployeeDecisionDto input, CancellationToken cancellationToken)
    {
        var assignment = await db.CompanyRequestAssignments.Include(x => x.Request).ThenInclude(x => x.Project).Include(x => x.Employee)
            .SingleOrDefaultAsync(x => x.TokenHash == HashToken(input.Token), cancellationToken);
        if (assignment is null) return NotFound(new { error = "This review link is invalid." });
        if (assignment.Status != "Pending") return Conflict(new { error = "You have already responded to this project." });
        if (assignment.TokenExpiresAt <= DateTime.UtcNow || assignment.Request.ResponseDueAt <= DateTime.UtcNow || assignment.Request.Status != RequestStatus.Pending)
            return Conflict(new { error = "The project request response window has expired." });
        assignment.Status = input.Accept ? "Approved" : "Declined";
        assignment.RespondedAt = DateTime.UtcNow;
        var ownerId = await db.ProviderProfiles.Where(x => x.Id == assignment.Request.ProviderProfileId).Select(x => x.UserId).SingleAsync(cancellationToken);
        var allApproved = input.Accept && await db.CompanyRequestAssignments.Where(x => x.ProjectRequestId == assignment.ProjectRequestId && x.Id != assignment.Id)
            .AllAsync(x => x.Status == "Approved", cancellationToken);
        db.Notifications.Add(new Notification
        {
            UserId = ownerId, Kind = allApproved ? "company-team-ready" : "company-team-response",
            Title = allApproved ? "Your team approved the project" : $"{assignment.Employee.Name} responded to a project",
            Body = allApproved ? $"Request #{assignment.ProjectRequestId}: all selected employees approved {assignment.Request.Project.Name}. You can now accept the client request." :
                $"Request #{assignment.ProjectRequestId}: {assignment.Employee.Name} {(input.Accept ? "approved" : "declined")} the request for {assignment.Request.Project.Name}."
        });
        await db.SaveChangesAsync(cancellationToken);
        var owner = await users.FindByIdAsync(ownerId);
        if (!string.IsNullOrWhiteSpace(owner?.Email))
        {
            var subject = allApproved ? "TEAMLY: your full team approved a project" : "TEAMLY: an employee responded to a project";
            var body = $"<p>{System.Net.WebUtility.HtmlEncode(assignment.Employee.Name)} {(input.Accept ? "approved" : "declined")} the project <b>{System.Net.WebUtility.HtmlEncode(assignment.Request.Project.Name)}</b>.</p>" +
                (allApproved ? "<p>All selected employees approved. Sign in to TEAMLY to accept the request and open the client chat.</p>" : "<p>Sign in to TEAMLY to review the remaining team responses.</p>");
            await emailSender.SendCompanyAsync(assignment.Request.ProviderProfileId, owner.Email, subject, body, cancellationToken);
        }
        return Ok(new { status = assignment.Status, allApproved });
    }

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim())));

    private static string BuildAssignmentEmail(CompanyEmployee employee, ProjectRequest request, string? note, string link)
    {
        static string E(string? value) => System.Net.WebUtility.HtmlEncode(value ?? "Not provided");
        return $"<div style='font:15px Arial,sans-serif;color:#29382c;max-width:640px'><h2>Project team approval requested</h2>" +
            $"<p>Hello {E(employee.Name)}, {E(request.Provider.DisplayBusinessName)} has invited you to work on <b>{E(request.Project.Name)}</b> as <b>{E(employee.Position)}</b>. Please review your assignment and confirm your availability.</p>" +
            $"<p><b>Project:</b> {E(request.Project.Name)}<br><b>Client:</b> {E(request.Project.Client.DisplayName)}<br>" +
            $"<b>Service:</b> {E(request.Project.ServiceCategory)}<br><b>Location:</b> {E(request.Project.Location)}<br>" +
            $"<b>Event date:</b> {E(request.Project.EventDate?.ToString("dddd, dd MMM yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture))}<br><b>Requested time:</b> {E(request.ScheduledFor?.ToLocalTime().ToString("dddd, dd MMM yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture))}<br>" +
            $"<b>Budget:</b> {E(request.Project.Budget?.ToString("0.00") + " JOD")}<br><b>Client details:</b> {E(request.Project.Description)}<br>" +
            $"<b>Client message:</b> {E(request.Message)}<br><b>Your assignment instructions:</b> {E(note)}</p>" +
            $"<p>Open the secure project page to review the details and choose Approve or Decline before the response deadline.</p><p><a href='{E(link)}' style='display:inline-block;background:#355e3b;color:white;padding:12px 18px;border-radius:8px;text-decoration:none'>Review details &amp; approve</a></p>" +
            $"<p>TEAMLY</p></div>";
    }

    [HttpGet("/api/payments")]
    [Authorize(Roles = "Client,Admin")]
    public async Task<IActionResult> Payments()
    {
        var q = db.Payments.AsNoTracking();
        if (!User.IsInRole("Admin")) q = q.Where(x => x.ClientUserId == UserId);
        return Ok(await q.OrderByDescending(x => x.CreatedAt).Select(x => new { x.Id, x.ProjectId, Project = x.Project.Name, x.Amount, x.Currency, x.Status, x.CreatedAt }).ToListAsync());
    }

    [HttpGet("/api/subscriptions")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> Subscriptions() => Ok(await db.Subscriptions.AsNoTracking()
        .Where(x => x.Provider.UserId == UserId).OrderByDescending(x => x.StartedAt)
        .Select(x => new { x.Id, x.PlanName, x.Price, x.Currency, x.StartedAt, x.RenewsAt, Status = x.Status == "Active" && x.Price > 0 && x.RenewsAt <= DateTime.UtcNow ? "Expired" : x.Status }).ToListAsync());

    [HttpGet("/api/subscriptions/current")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> CurrentPlan(CancellationToken ct)
    {
        var providerId = await db.ProviderProfiles.Where(x => x.UserId == UserId).Select(x => (int?)x.Id).SingleOrDefaultAsync(ct);
        if (providerId is not int id) return NotFound(new { error = "Provider profile not found." });
        var tier = await ProviderPlans.Tier(db, id, ct);
        var active = await db.Subscriptions.AsNoTracking().Where(x => x.ProviderProfileId == id && x.Status == "Active")
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync(ct);
        var endsAt = tier > 0 ? active?.RenewsAt : null;
        return Ok(new { plan = ProviderPlans.Name(tier), chosen = active != null, endsAt,
            canRenew = endsAt != null && endsAt <= DateTime.UtcNow.AddDays(ProviderPlans.RenewalDays),
            limit = ProviderPlans.MonthlyRequests(tier), used = await ProviderPlans.AcceptedThisMonth(db, id, ct) });
    }

    [HttpPost("/api/subscriptions")]
    [Authorize(Roles = "IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> ChooseSubscription(ChooseSubscriptionDto input)
    {
        var plan = input.Plan.Trim().ToLowerInvariant();
        var provider = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == UserId);
        if (provider is null) return NotFound(new { error = "Provider profile not found." });

        if (plan != "free") return BadRequest(new { error = "Use JoPACC checkout for paid plans." });
        const string planName = "Free";
        const decimal price = 0m;
        var current = await db.Subscriptions
            .Where(x => x.ProviderProfileId == provider.Id && x.Status == "Active")
            .OrderByDescending(x => x.StartedAt).FirstOrDefaultAsync();
        if (current is { Price: > 0 } && (current.RenewsAt == null || current.RenewsAt > DateTime.UtcNow))
            return Conflict(new { error = $"Your {current.PlanName} plan is still active. Your account returns to Free when it ends." });
        if (current is not null && current.PlanName == planName)
            return Ok(new { current.Id, current.PlanName, current.Price, current.Currency, current.StartedAt, current.RenewsAt, current.Status });

        // Keep an ended paid plan in the history instead of rewriting it.
        if (current is not null) current.Status = "Expired";
        current = new ProviderSubscription { ProviderProfileId = provider.Id };
        db.Subscriptions.Add(current);
        current.PlanName = planName;
        current.Price = price;
        current.Currency = "JOD";
        current.StartedAt = DateTime.UtcNow;
        current.Status = "Active";
        await db.SaveChangesAsync();

        return Ok(new { current.Id, current.PlanName, current.Price, current.Currency, current.StartedAt, current.RenewsAt,
            current.Status });
    }
}

public sealed record ChooseSubscriptionDto([Required, MaxLength(30)] string Plan);
