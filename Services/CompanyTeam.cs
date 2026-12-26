using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Company.Models;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>
/// A company's employees, their project approvals and their task emails.
/// A refused step throws InvalidOperationException with the words to show.
/// </summary>
public sealed class CompanyTeam(TeamlyDbContext db, UserManager<AppUser> users, TeamlyEmailSender email, IConfiguration configuration)
{
    public async Task<TeamPageViewModel> Load(string userId)
    {
        var employees = await db.CompanyEmployees.AsNoTracking().Where(x => x.Company.UserId == userId && x.IsActive).OrderBy(x => x.Name)
            .Select(x => new TeamMemberRow(x.Id, x.Name, x.Email, x.Position)).ToListAsync();
        var now = DateTime.UtcNow;
        var requests = (await db.ProjectRequests.AsNoTracking().Where(x => x.Provider.UserId == userId && x.Provider.ProviderType == "Company"
                && x.Status == RequestStatus.Pending && x.ResponseDueAt > now).OrderByDescending(x => x.CreatedAt).Select(x => new
            {
                x.Id, Project = x.Project.Name, Client = x.Project.Client.DisplayName, x.Project.ServiceCategory, x.Project.Location, x.Message, x.Project.Description,
                x.Project.Budget, x.Project.EventDate, x.ScheduledFor, x.ScheduledDurationHours, x.ResponseDueAt,
                Assignments = x.CompanyAssignments.OrderBy(a => a.Id).Select(a => new { a.Id, a.CompanyEmployeeId, a.Employee.Name, a.Status, a.InvitationEmailSent, a.CompanyNote }).ToList()
            }).ToListAsync()).Select(x => new TeamRequest(x.Id, x.Project, x.Client, x.ServiceCategory, x.Location, string.IsNullOrWhiteSpace(x.Message) ? x.Description : x.Message,
                x.Budget, x.EventDate, x.ScheduledFor, x.ScheduledDurationHours, x.ResponseDueAt,
                x.Assignments.Select(a => new AssignmentRow(a.Id, a.CompanyEmployeeId, a.Name, a.Status, a.InvitationEmailSent, a.CompanyNote)).ToList())).ToList();
        var replies = await db.EmployeeTaskInvitations.AsNoTracking().Where(x => x.Employee.Company.UserId == userId).OrderByDescending(x => x.Id)
            .Select(x => new TaskReply(x.Employee.Name, x.Project, x.Role, x.EmailSent, x.Available, x.ResponseNote, x.RespondedAt, x.ExpiresAt)).ToListAsync();
        return new(employees, requests, replies);
    }

    public async Task Add(string userId, EmployeeForm form)
    {
        var company = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == userId && x.ProviderType == "Company")
            ?? throw new KeyNotFoundException("Company not found.");
        var address = form.Email.Trim();
        var prior = await db.CompanyEmployees.SingleOrDefaultAsync(x => x.CompanyProviderProfileId == company.Id && x.Email == address);
        if (prior is { IsActive: true }) throw new InvalidOperationException("This email is already on your company team.");
        var linked = await users.FindByEmailAsync(address);
        if (linked is not null && !await users.IsInRoleAsync(linked, "CompanyEmployee")) linked = null;
        if (linked is not null && await db.CompanyEmployees.AnyAsync(x => x.UserId == linked.Id && x.IsActive))
            throw new InvalidOperationException("This employee already belongs to a company.");
        if (prior is null) db.CompanyEmployees.Add(prior = new CompanyEmployee { CompanyProviderProfileId = company.Id, Email = address });
        prior.Name = form.Name.Trim(); prior.Position = form.Position.Trim(); prior.UserId = linked?.Id; prior.IsActive = true;
        await db.SaveChangesAsync();
    }

    public async Task Remove(string userId, int employeeId)
    {
        var employee = await db.CompanyEmployees.SingleOrDefaultAsync(x => x.Id == employeeId && x.Company.UserId == userId)
            ?? throw new KeyNotFoundException("Active employee not found.");
        if (await db.CompanyRequestAssignments.AnyAsync(x => x.CompanyEmployeeId == employeeId && x.Status == "Pending" && x.TokenExpiresAt > DateTime.UtcNow))
            throw new InvalidOperationException("Reassign or wait for this employee's pending project reviews before removing them.");
        employee.IsActive = false;
        await db.SaveChangesAsync();
    }

    /// <summary>Emails a task that is not tied to a client request. Returns who received it.</summary>
    public async Task<string> SendTask(string userId, TaskForm form, CancellationToken ct)
    {
        var employee = await db.CompanyEmployees.AsNoTracking().SingleOrDefaultAsync(x => x.Id == form.Id && x.IsActive
            && x.Company.UserId == userId && x.Company.ProviderType == "Company", ct) ?? throw new KeyNotFoundException("Active employee not found.");
        if (!Uri.TryCreate(configuration["AccountEmail:PublicBaseUrl"], UriKind.Absolute, out var site) || site.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Configure the TEAMLY public HTTPS address before sending invitations.");
        var token = NewToken();
        var invitation = new EmployeeTaskInvitation
        {
            EmployeeId = employee.Id, Project = form.Project.Trim(), Role = form.Role.Trim(), Instructions = form.Note?.Trim(),
            TokenHash = Hash(token), ExpiresAt = DateTime.UtcNow.AddDays(7)
        };
        db.EmployeeTaskInvitations.Add(invitation);
        await db.SaveChangesAsync(ct);
        var result = await email.SendDirectTaskAsync(employee, new DirectEmployeeTaskDto(invitation.Project, invitation.Role, invitation.Instructions),
            new Uri(site, "/employee-task/reply?token=" + token).AbsoluteUri, ct);
        invitation.EmailSent = result.Sent;
        await db.SaveChangesAsync(CancellationToken.None);
        return result.Sent ? $"{employee.Name} · {employee.Email}" : throw new InvalidOperationException(result.Error);
    }

    /// <summary>Asks the chosen employees to approve a request. Returns false when some emails were not sent.</summary>
    public async Task<bool> Assign(string userId, AssignTeamForm form, string origin, CancellationToken ct)
    {
        var request = await Requests.SingleOrDefaultAsync(x => x.Id == form.RequestId && x.Provider.UserId == userId && x.Provider.ProviderType == "Company", ct)
            ?? throw new KeyNotFoundException("Company request not found.");
        if (request.Status != RequestStatus.Pending || request.ResponseDueAt <= DateTime.UtcNow)
            throw new InvalidOperationException("This request is no longer waiting for a company response.");
        var ids = form.EmployeeIds.Distinct().ToArray();
        var employees = await db.CompanyEmployees.Where(x => x.CompanyProviderProfileId == request.ProviderProfileId && x.IsActive && ids.Contains(x.Id)).ToListAsync(ct);
        if (employees.Count != ids.Length) throw new InvalidOperationException("Choose active employees from this company only.");
        if (form.Notes.Values.Any(note => note?.Length > 1000)) throw new InvalidOperationException("Instructions must fit within 1000 characters.");

        db.CompanyRequestAssignments.RemoveRange(await db.CompanyRequestAssignments.Where(x => x.ProjectRequestId == request.Id).ToListAsync(ct));
        var created = employees.Select(employee =>
        {
            var token = NewToken();
            return (Token: token, Row: new CompanyRequestAssignment
            {
                Request = request, Employee = employee, Status = "Pending", TokenHash = Hash(token), TokenExpiresAt = request.ResponseDueAt ?? DateTime.UtcNow.AddHours(48),
                CompanyNote = (form.Notes.GetValueOrDefault(employee.Id) ?? form.Note)?.Trim()
            });
        }).ToList();
        db.CompanyRequestAssignments.AddRange(created.Select(x => x.Row));
        await db.SaveChangesAsync(ct);
        foreach (var (token, row) in created) await Invite(row, token, origin, ct);
        return created.All(x => x.Row.InvitationEmailSent);
    }

    public async Task Resend(string userId, int assignmentId, string origin, CancellationToken ct)
    {
        var row = await db.CompanyRequestAssignments.Include(x => x.Employee).Include(x => x.Request).ThenInclude(x => x.Project).ThenInclude(x => x.Client)
            .Include(x => x.Request).ThenInclude(x => x.Provider).SingleOrDefaultAsync(x => x.Id == assignmentId && x.Request.Provider.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Company request not found.");
        if (row.Status != "Pending" || row.Request.Status != RequestStatus.Pending || row.TokenExpiresAt <= DateTime.UtcNow)
            throw new InvalidOperationException("This employee invitation is no longer active.");
        var token = NewToken();
        row.TokenHash = Hash(token);
        await Invite(row, token, origin, ct);
        if (!row.InvitationEmailSent) throw new InvalidOperationException(row.InvitationEmailError);
    }

    /// <summary>Finds an invitation by the secret in its link. The link is the only proof of who answers.</summary>
    public Task<CompanyRequestAssignment?> Invitation(string? token, CancellationToken ct)
    {
        var hash = Hash(token ?? "");
        return db.CompanyRequestAssignments.Include(x => x.Employee).Include(x => x.Request).ThenInclude(x => x.Project).ThenInclude(x => x.Client)
            .Include(x => x.Request).ThenInclude(x => x.Provider).SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
    }

    /// <summary>Saves an employee's answer and tells the company owner. Returns true when the whole team approved.</summary>
    public async Task<bool> Answer(CompanyRequestAssignment row, bool accept, CancellationToken ct)
    {
        if (row.Status != "Pending") throw new InvalidOperationException("You have already responded to this project.");
        if (row.TokenExpiresAt <= DateTime.UtcNow || row.Request.ResponseDueAt <= DateTime.UtcNow || row.Request.Status != RequestStatus.Pending)
            throw new InvalidOperationException("The project request response window has expired.");
        row.Status = accept ? "Approved" : "Declined";
        row.RespondedAt = DateTime.UtcNow;
        var ready = accept && await db.CompanyRequestAssignments.Where(x => x.ProjectRequestId == row.ProjectRequestId && x.Id != row.Id).AllAsync(x => x.Status == "Approved", ct);
        var (name, project, answer) = (row.Employee.Name, row.Request.Project.Name, accept ? "approved" : "declined");
        db.Notifications.Add(new Notification
        {
            UserId = row.Request.Provider.UserId, Kind = ready ? "company-team-ready" : "company-team-response",
            Title = ready ? "Your team approved the project" : $"{name} responded to a project",
            Body = ready ? $"Request #{row.ProjectRequestId}: all selected employees approved {project}. You can now accept the client request."
                : $"Request #{row.ProjectRequestId}: {name} {answer} the request for {project}."
        });
        await db.SaveChangesAsync(ct);
        if ((await users.FindByIdAsync(row.Request.Provider.UserId))?.Email is { Length: > 0 } owner)
            await email.SendCompanyAsync(row.Request.ProviderProfileId, owner, ready ? "TEAMLY: your full team approved a project" : "TEAMLY: an employee responded to a project",
                ready ? "Your full team approved" : $"{name} {answer} the project",
                EmailLayout.Text($"{name} {answer} the project {project}.") + EmailLayout.Text(ready
                    ? "All selected employees approved. Sign in to TEAMLY to accept the request and open the client chat."
                    : "Sign in to TEAMLY to review the remaining team responses."), ct);
        return ready;
    }

    private IQueryable<ProjectRequest> Requests => db.ProjectRequests.Include(x => x.Project).ThenInclude(x => x.Client).Include(x => x.Provider);
    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim())));

    private async Task Invite(CompanyRequestAssignment row, string token, string origin, CancellationToken ct)
    {
        var result = await email.SendCompanyAsync(row.Request.ProviderProfileId, row.Employee.Email, $"TEAMLY project review: {row.Request.Project.Name}",
            "You are invited to a project", InvitationEmail(row.Employee, row.Request, row.CompanyNote, $"{origin}/Company/EmployeeReview/Index?token={token}"), ct);
        row.InvitationEmailSent = result.Sent;
        row.InvitationEmailError = result.Error;
        await db.SaveChangesAsync(ct);
    }

    private static string InvitationEmail(CompanyEmployee employee, ProjectRequest request, string? note, string link)
    {
        static string Date(DateTime? value) => value?.ToString("dddd, dd MMM yyyy h:mm tt", CultureInfo.InvariantCulture) ?? "Not provided";
        return EmailLayout.Text($"Hello {employee.Name}, {request.Provider.DisplayBusinessName} would like you to work on this project as {employee.Position}. Please review the details and confirm your availability.")
            + EmailLayout.Rows(("Project", request.Project.Name), ("Client", request.Project.Client.DisplayName), ("Service", request.Project.ServiceCategory),
                ("Location", request.Project.Location), ("Event date", Date(request.Project.EventDate)), ("Requested time", Date(request.ScheduledFor?.ToLocalTime())),
                ("Budget", request.Project.Budget is { } budget ? budget.ToString("0.00", CultureInfo.InvariantCulture) + " JOD" : "Not provided"),
                ("Client details", request.Project.Description), ("Client message", request.Message))
            + (string.IsNullOrWhiteSpace(note) ? "" : EmailLayout.Panel("Your instructions", note))
            + EmailLayout.Button(link, "Review & approve")
            + """<p style="margin:16px 0 0;color:#55695a;font-size:14px">Choose Approve or Decline before the response deadline.</p>""";
    }
}
