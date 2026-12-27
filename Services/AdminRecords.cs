using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Admin.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

/// <summary>Reads the records that the admin controllers pass to their views.</summary>
public sealed class AdminRecords(TeamlyDbContext db)
{
    public async Task<List<ClientRow>> Clients(string? id = null)
    {
        var clients = from user in db.Users.AsNoTracking()
            join link in db.UserRoles on user.Id equals link.UserId
            join role in db.Roles on link.RoleId equals role.Id
            where role.Name == "Client" && (id == null || user.Id == id)
            select user;
        return await clients.OrderByDescending(x => x.CreatedAt).Select(x => new ClientRow(x.Id, x.DisplayName, x.Email, x.PhoneNumber, "client",
            x.LockoutEnd != null && x.LockoutEnd > DateTimeOffset.UtcNow ? "inactive" : "active",
            x.CreatedAt, x.ClientProfile != null ? x.ClientProfile.Location : null)).ToListAsync();
    }

    public async Task<List<ProviderRow>> Providers(int? id = null) => await db.ProviderProfiles.AsNoTracking()
        .Where(x => id == null || x.Id == id).OrderByDescending(x => x.CreatedAt)
        .Select(x => new ProviderRow(x.Id, x.DisplayBusinessName, x.User.Email, x.User.PhoneNumber,
            x.ProviderType == "Company" ? "company" : "individual", x.IsActive ? "active" : "inactive", x.CreatedAt,
            x.ServiceCategory.Split(", ", StringSplitOptions.RemoveEmptyEntries), x.Location, x.StartingPrice)).ToListAsync();

    public async Task<List<ProjectRow>> Projects(IQueryable<Project>? source = null)
    {
        var rows = await (source ?? db.Projects).AsNoTracking().OrderByDescending(x => x.CreatedAt).Select(x => new
        {
            x.Id, x.Name, x.ClientUserId, Client = x.Client.DisplayName, x.Client.Email, x.ServiceCategory, x.Budget, x.Status, x.CreatedAt,
            Providers = x.Requests.OrderBy(r => r.Id).Select(r => new { r.ProviderProfileId, r.Provider.DisplayBusinessName }).ToList()
        }).ToListAsync();
        return rows.Select(x =>
        {
            // A provider can have an earlier rejected request and a newer one on the same project.
            var providers = x.Providers.DistinctBy(p => p.ProviderProfileId).ToList();
            var status = x.Status switch
            {
                ProjectStatus.Completed => "completed", ProjectStatus.Cancelled => "cancelled", ProjectStatus.Draft => "pending", _ => "active"
            };
            return new ProjectRow(x.Id, x.Name, x.ClientUserId, x.Client, x.Email, providers.Select(p => p.ProviderProfileId).ToArray(),
                string.Join(", ", providers.Select(p => p.DisplayBusinessName)), [x.ServiceCategory], x.Budget ?? 0, status, x.CreatedAt);
        }).ToList();
    }

    public async Task<List<RequestRow>> Requests(IQueryable<ProjectRequest>? source = null) => (await (source ?? db.ProjectRequests).AsNoTracking()
        .OrderByDescending(x => x.CreatedAt).Select(x => new
        {
            x.Id, x.ProjectId, Project = x.Project.Name, Client = x.Project.Client.DisplayName, x.ProviderProfileId,
            Provider = x.Provider.DisplayBusinessName, x.Project.ServiceCategory, Offered = x.Provider.ServiceCategory,
            Agreed = x.Booking == null ? null : x.Booking.Snapshot, x.Status, x.CreatedAt, x.RespondedAt, x.ExpiredAt
        }).ToListAsync()).Select(x => new RequestRow(x.Id, x.ProjectId, x.Project, x.Client, x.ProviderProfileId, x.Provider,
            Service(x.Agreed, x.Offered, x.ServiceCategory), x.Status.ToString().ToLowerInvariant(), x.CreatedAt) { Answered = x.RespondedAt ?? x.ExpiredAt }).ToList();

    /// <summary>What this provider was asked for: the booked service, or what the provider offers. A project's own category can be another service.</summary>
    private static string Service(string? agreed, string offered, string project)
    {
        if (!string.IsNullOrEmpty(agreed) && JsonSerializer.Deserialize<Terms>(agreed)?.Service is { Length: > 0 } booked) return booked;
        return offered.Length == 0 || offered.Split(", ").Contains(project, StringComparer.OrdinalIgnoreCase) ? project : offered;
    }

    public async Task<List<PaymentRow>> Payments(IQueryable<PaymentRecord>? source = null) => (await (source ?? db.Payments).AsNoTracking()
        .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Select(x => new
        {
            x.Id, Payer = x.Client.DisplayName, Project = x.Project.Name, x.ProjectId, x.PaymentType, x.BookingId, x.BalanceAfter, x.ProviderReference,
            Provider = x.Booking == null ? null : x.Booking.Request.Provider.DisplayBusinessName, x.Amount, x.Method, x.Status, x.CreatedAt
        }).ToListAsync()).Select(x =>
        {
            var status = x.Status.Trim().ToLowerInvariant();
            var sandbox = status == "simulatedcompleted";
            return new PaymentRow(x.Id, x.Payer, x.Project, x.ProjectId, x.PaymentType, x.BookingId, x.BalanceAfter, x.ProviderReference, x.Provider,
                x.Amount, x.PaymentType == "TEAMLY fee" ? x.Amount : 0m, x.Method.ShownMethod(), sandbox || status == "paid" ? "successful" : status, sandbox, x.CreatedAt);
        }).ToList();

    public async Task<List<MeetingRow>> Meetings(string userId) => await db.Meetings.AsNoTracking()
        .Where(x => x.Conversation.Participants.Any(p => p.UserId == userId)).OrderByDescending(x => x.StartedAt)
        .Select(x => new MeetingRow(x.Id, x.Conversation.Project.Name, x.Conversation.ProjectId, x.StartedBy.DisplayName, x.StartedAt, x.EndedAt,
            x.Conversation.Participants.Where(p => p.UserId != userId).Select(p => p.User.DisplayName).ToList())).ToListAsync();

    public async Task<List<SubscriptionRow>> Subscriptions(int? providerId = null) => (await db.Subscriptions.AsNoTracking()
        .Where(x => providerId == null || x.ProviderProfileId == providerId).OrderByDescending(x => x.StartedAt)
        .Select(x => new { x.Id, x.ProviderProfileId, x.Provider.DisplayBusinessName, x.Provider.ProviderType, x.PlanName, x.Price, x.Currency, x.Status, x.StartedAt, x.RenewsAt })
        .ToListAsync()).Select(x => new SubscriptionRow(x.Id, x.ProviderProfileId, x.DisplayBusinessName, x.ProviderType.ToLowerInvariant(),
            x.PlanName, x.Price, x.Currency, x.Status.ToLowerInvariant(), x.StartedAt, x.RenewsAt)).ToList();

    public static decimal Paid(IEnumerable<PaymentRow> payments) => payments.Where(x => x.Status == "successful").Sum(x => x.Amount);

    /// <summary>Requests and payments as one history, newest first.</summary>
    public static List<ActivityRow> Activity(IEnumerable<ActivityRow> first, IEnumerable<RequestRow> requests, IEnumerable<PaymentRow> payments, Func<RequestRow, string> about) =>
        first.Concat(requests.Select(x => new ActivityRow(x.Created, "Request sent", $"{x.Id} · {about(x)}")))
            .Concat(requests.Where(x => x.Status != "pending").Select(x => new ActivityRow(x.Answered ?? x.Created, $"Request {x.Status}", $"{x.Id} · {about(x)}")))
            .Concat(payments.Select(x => new ActivityRow(x.Created, $"Payment {x.Status}", $"{x.Id} · {Show.Number(x.Amount)} JOD")))
            .OrderByDescending(x => x.At).ToList();
}
