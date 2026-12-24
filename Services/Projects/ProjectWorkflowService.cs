using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

public class ProjectWorkflowService(TeamlyDbContext db)
{
    public async Task<ProjectRequest> RequestAsync(string clientId, int projectId, int providerId, string? message,
        int reservationId, DateTime scheduledFor, int scheduledDurationHours,
        int? offerId = null, string? location = null, string? notes = null, int packageCount = 1)
    {
        if(packageCount is < 1 or > 500) throw new InvalidOperationException("Choose between 1 and 500 packages.");
        var project = await db.Projects.SingleOrDefaultAsync(x => x.Id == projectId && x.ClientUserId == clientId)
            ?? throw new KeyNotFoundException("Project not found.");
        if (project.Status is ProjectStatus.Completed or ProjectStatus.Cancelled)
            throw new InvalidOperationException("This project is closed.");
        var provider = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.Id == providerId && x.IsActive)
            ?? throw new KeyNotFoundException("Provider not found.");

        var utcScheduledFor = scheduledFor.ToUniversalTime();
        if (utcScheduledFor <= DateTime.UtcNow)
            throw new InvalidOperationException("Choose a future date and time for the provider request.");
        if (scheduledDurationHours is < 1 or > 8760)
            throw new InvalidOperationException("Choose a valid booking duration.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockProviderSchedule(providerId);
        var offers = db.Offers.Include(o => o.ServiceCategory).Where(o => o.ProviderId == providerId &&
            o.State == "Approved" && o.ServiceCategory.IsActive && o.Provider.IsActive);
        var offer = await offers.SingleOrDefaultAsync(o => o.Id == offerId);
        if (offer == null && (offerId != null || await offers.AnyAsync()))
            throw new InvalidOperationException("Review the current service terms on the provider profile.");
        var reservation = await db.ProviderSlotReservations.SingleOrDefaultAsync(x => x.Id == reservationId
            && x.ProviderProfileId == providerId && x.ClientUserId == clientId && x.ProjectRequestId == null
            && x.ExpiresAt > DateTime.UtcNow && x.ScheduledFor == utcScheduledFor
            && x.DurationHours == scheduledDurationHours)
            ?? throw new InvalidOperationException("Your time selection expired. Choose the time again.");
        var slotEnd = utcScheduledFor.AddHours(scheduledDurationHours);
        var slotStart = utcScheduledFor;
        var unavailable = await db.ProjectRequests.AnyAsync(r => r.ProviderProfileId == providerId &&
            r.Status == RequestStatus.Accepted && r.ScheduledFor != null &&
            r.ScheduledFor < slotEnd && r.ScheduledFor.Value.AddHours(r.ScheduledDurationHours) > slotStart);
        if (unavailable || await db.ProviderBusyTimes.AnyAsync(b => b.ProviderProfileId == providerId && b.StartUtc < slotEnd && b.StartUtc.AddHours(b.DurationHours) > slotStart))
            throw new InvalidOperationException("This time is unavailable. Please choose another date or time.");
        var now = DateTime.UtcNow;
        
        var request = new ProjectRequest
        {
            ProjectId = project.Id, ProviderProfileId = provider.Id, Message = message?.Trim(),
            PackageCount = packageCount, ScheduledFor = utcScheduledFor, ScheduledDurationHours = scheduledDurationHours,
            ResponseDueAt = now.AddHours(48), CreatedAt = now
        };
        if (offer != null)
            request.Booking = new Booking {
                OfferId = offer.Id, Snapshot = offer.Content, Mode = offer.Terms.Override ?? offer.ServiceCategory.FulfillmentType,
                Starts = slotStart, Ends = slotEnd, Notes = notes ?? "",
                Location = string.IsNullOrWhiteSpace(location) ? project.Location : location.Trim()
            };
        db.ProjectRequests.Add(request);
        db.RequestStatusHistory.Add(new RequestStatusHistory { Request = request, NewStatus = RequestStatus.Pending, Note = "Initial client request." });
        var requestNotice = db.Notifications.Add(new Notification
        {
            UserId = provider.UserId, Kind = "project-request", Title = "New project request",
            Body = $"A client requested {project.Name} for {request.ScheduledFor!.Value.ToLocalTime():dd MMM yyyy h:mm tt}. Respond within 48 hours."
        });
        await db.SaveChangesAsync();
        requestNotice.Entity.Link = $"/Provider/Requests/Index?requestId={request.Id}";
        reservation.ProjectRequestId = request.Id;
        reservation.ExpiresAt = request.ResponseDueAt.Value;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return request;
    }

    public async Task<ProjectRequest> DecideAsync(string userId, int requestId, bool accept, string? reason = null)
    {
        var providerId = await db.ProviderProfiles.Where(p => p.UserId == userId).Select(p => (int?)p.Id).SingleOrDefaultAsync()
            ?? throw new KeyNotFoundException("Provider not found.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockProviderSchedule(providerId);
        var request = await db.ProjectRequests.Include(x=>x.Booking).Include(x => x.Project).Include(x => x.Provider)
            .SingleOrDefaultAsync(x => x.Id == requestId && x.Provider.UserId == userId)
            ?? throw new KeyNotFoundException("Request not found.");
        if (request.Status != RequestStatus.Pending)
            throw new InvalidOperationException("Only pending requests can be answered.");
        // The client receives this reason, so a rejection cannot be saved without one.
        reason = accept ? null : reason?.Trim();
        if (!accept && string.IsNullOrEmpty(reason))
            throw new InvalidOperationException("Write the reason before rejecting this request.");
        if (reason?.Length > 300)
            throw new InvalidOperationException("Keep the reason within 300 characters.");
        if (accept && request.Project.Status is ProjectStatus.Completed or ProjectStatus.Cancelled)
            throw new InvalidOperationException("The client closed this project, so the request can no longer be accepted.");
        if (accept && request.Provider.ProviderType == "Company")
        {
            var approvals = await db.CompanyRequestAssignments.Where(x => x.ProjectRequestId == request.Id).Select(x => x.Status).ToListAsync();
            if (approvals.Count == 0 || approvals.Any(status => status != "Approved"))
                throw new InvalidOperationException("Assign this request to your employees and wait until every selected employee approves before accepting it.");
        }

        if (request.ResponseDueAt is not null && request.ResponseDueAt <= DateTime.UtcNow)
        {
            var reservation = await db.ProviderSlotReservations.SingleOrDefaultAsync(x => x.ProjectRequestId == request.Id);
            if (reservation is not null) db.ProviderSlotReservations.Remove(reservation);
            request.Status = RequestStatus.Expired;
            request.ExpiredAt = DateTime.UtcNow;
            request.History.Add(new RequestStatusHistory
            {
                ChangedByUserId = null, PreviousStatus = RequestStatus.Pending, NewStatus = RequestStatus.Expired,
                Note = "The 48-hour response window expired."
            });
            db.Notifications.Add(new Notification
            {
                UserId = request.Project.ClientUserId, Kind = "request-expired", Title = "Provider request expired",
                Body = $"The request for {request.Project.Name} expired without a response. You can choose another provider."
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            throw new InvalidOperationException("The response window expired; the client can choose another provider.");
        }

        if (accept)
        {
            var tier = await ProviderPlans.Tier(db, providerId);
            if (ProviderPlans.MonthlyRequests(tier) is int limit && await ProviderPlans.AcceptedThisMonth(db, providerId) >= limit)
                throw new InvalidOperationException($"You reached your {ProviderPlans.Name(tier)} plan limit for this month. Upgrade your plan to accept this request.");
        }

        var oldStatus = request.Status;
        request.Status = accept ? RequestStatus.Accepted : RequestStatus.Rejected;
        request.RespondedAt = DateTime.UtcNow;
        request.History.Add(new RequestStatusHistory
        {
            ChangedByUserId = userId, PreviousStatus = oldStatus, NewStatus = request.Status,
            Note = accept ? "Provider accepted the request." : reason
        });
        if (!accept)
        {
            var reservation = await db.ProviderSlotReservations.SingleOrDefaultAsync(x => x.ProjectRequestId == request.Id);
            if (reservation is not null) db.ProviderSlotReservations.Remove(reservation);
        }

        if (accept)
        {
            if (request.ScheduledFor is DateTime start)
            {
                var end = start.AddHours(request.ScheduledDurationHours);
                var overlaps = db.ProjectRequests.Where(r => r.Id != request.Id && r.ProviderProfileId == request.ProviderProfileId
                    && r.ScheduledFor < end && r.ScheduledFor.Value.AddHours(r.ScheduledDurationHours) > start);
                if (await db.ProviderBusyTimes.AnyAsync(b => b.ProviderProfileId == providerId &&
                    b.StartUtc < end && b.StartUtc.AddHours(b.DurationHours) > start))
                    throw new InvalidOperationException("This time is blocked in your calendar.");
                if (await overlaps.AnyAsync(r => r.Status == RequestStatus.Accepted))
                    throw new InvalidOperationException("This time is already booked.");
                var conflicts = await overlaps.Include(r => r.Project).Where(r => r.Status == RequestStatus.Pending).ToListAsync();
                foreach (var conflict in conflicts)
                {
                    conflict.Status = RequestStatus.Rejected;
                    conflict.RespondedAt = request.RespondedAt;
                    conflict.History.Add(new RequestStatusHistory { PreviousStatus = RequestStatus.Pending,
                        NewStatus = RequestStatus.Rejected, Note = "The provider confirmed an overlapping booking." });
                    db.Notifications.Add(new Notification {
                        UserId = conflict.Project.ClientUserId, Kind = "booking-conflict", Title = "Time no longer available",
                        Body = $"Your request for {conflict.Project.Name} could not be accepted because {request.Provider.DisplayBusinessName} confirmed another booking at the same time. Choose another day or time and send it again."
                    });
                }
                var ids = conflicts.Select(r => r.Id).ToArray();
                if (ids.Length > 0)
                    await db.ProviderSlotReservations.Where(r => r.ProjectRequestId.HasValue && ids.Contains(r.ProjectRequestId.Value)).ExecuteDeleteAsync();
            }
            request.Project.Status = ProjectStatus.InProgress;
            request.Project.UpdatedAt = DateTime.UtcNow;
            if(request.Booking!=null) WorkflowNotices.Both(db,request.Booking,"Request accepted · review booking agreement");
            var conversation = await db.Conversations.Include(x => x.Participants)
                .SingleOrDefaultAsync(x => x.ProjectId == request.ProjectId);
            if (conversation is null)
            {
                conversation = new Conversation
                {
                    ProjectId = request.ProjectId,
                    Participants = [new ConversationParticipant { UserId = request.Project.ClientUserId }, new ConversationParticipant { UserId = userId }]
                };
                db.Conversations.Add(conversation);
            }
            else if (conversation.Participants.All(x => x.UserId != userId))
            {
                conversation.Participants.Add(new ConversationParticipant { UserId = userId });
            }
        }

        db.Notifications.Add(new Notification
        {
            UserId = request.Project.ClientUserId, Kind = "request-response",
            Title = accept ? "Provider accepted" : "Provider declined",
            Body = $"Your request for {request.Project.Name} was {(accept ? "accepted" : "declined")}. Project #{request.ProjectId}." + (accept ? "" : $"\nReason: {reason}"),
            Link = accept ? null : $"/Client/Tracking/Index?projectId={request.ProjectId}&requestId={request.Id}"
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return request;
    }

    public async Task CancelAsync(string clientId, int projectId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Take the same locks as DecideAsync, so a provider cannot accept while the project closes.
        var providerIds = await db.ProjectRequests.Where(r => r.ProjectId == projectId && r.Project.ClientUserId == clientId
                && r.Status == RequestStatus.Pending)
            .Select(r => r.ProviderProfileId).Distinct().OrderBy(id => id).ToListAsync();
        foreach (var providerId in providerIds)
            await db.LockProviderSchedule(providerId);
        var project = await db.Projects.Include(p => p.Requests).ThenInclude(r => r.Provider)
            .SingleOrDefaultAsync(p => p.Id == projectId && p.ClientUserId == clientId)
            ?? throw new KeyNotFoundException("Project not found.");
        if (project.Status is ProjectStatus.InProgress or ProjectStatus.Completed
            || project.Requests.Any(r => r.Status == RequestStatus.Accepted))
            throw new InvalidOperationException("A project with accepted work cannot be cancelled.");

        var now = DateTime.UtcNow;
        var pending = project.Requests.Where(r => r.Status == RequestStatus.Pending).ToList();
        foreach (var request in pending)
        {
            request.Status = RequestStatus.Withdrawn;
            request.History.Add(new RequestStatusHistory
            {
                ChangedByUserId = clientId, PreviousStatus = RequestStatus.Pending, NewStatus = RequestStatus.Withdrawn,
                Note = "The client cancelled the project."
            });
            db.Notifications.Add(new Notification
            {
                UserId = request.Provider.UserId, Kind = "request-withdrawn", Title = "Client cancelled the project",
                Body = $"The request for {project.Name} was withdrawn. No reply is needed.",
                Link = $"/Provider/Requests/Index?requestId={request.Id}"
            });
        }
        var requestIds = pending.Select(r => r.Id).ToArray();
        if (requestIds.Length > 0)
            await db.ProviderSlotReservations.Where(r => r.ProjectRequestId.HasValue && requestIds.Contains(r.ProjectRequestId.Value))
                .ExecuteDeleteAsync();
        project.Status = ProjectStatus.Cancelled;
        project.UpdatedAt = now;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<int> ExpireDueRequestsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var providerIds = await db.ProjectRequests.Where(r => r.Status == RequestStatus.Pending && r.ResponseDueAt <= now)
            .Select(r => r.ProviderProfileId).Distinct().OrderBy(id => id).ToListAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var providerId in providerIds)
            await db.LockProviderSchedule(providerId);
        var due = await db.ProjectRequests.Include(r => r.Project)
            .Where(r => providerIds.Contains(r.ProviderProfileId) && r.Status == RequestStatus.Pending && r.ResponseDueAt <= now)
            .ToListAsync(cancellationToken);
        foreach (var request in due)
        {
            var reservation = await db.ProviderSlotReservations.SingleOrDefaultAsync(x => x.ProjectRequestId == request.Id);
            if (reservation is not null) db.ProviderSlotReservations.Remove(reservation);
            request.Status = RequestStatus.Expired;
            request.ExpiredAt = now;
            request.History.Add(new RequestStatusHistory
            {
                PreviousStatus = RequestStatus.Pending, NewStatus = RequestStatus.Expired,
                Note = "The 48-hour response window expired."
            });
            db.Notifications.Add(new Notification
            {
                UserId = request.Project.ClientUserId, Kind = "request-expired", Title = "Provider request expired",
                Body = $"The request for {request.Project.Name} expired without a response. Choose another provider to continue."
            });
        }
        var expiredHolds = await db.ProviderSlotReservations.Where(x => x.ProjectRequestId == null && x.ExpiresAt <= now).ToListAsync(cancellationToken);
        db.ProviderSlotReservations.RemoveRange(expiredHolds);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return due.Count;
    }
}
