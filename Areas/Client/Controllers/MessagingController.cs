using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

[ApiController]
[Area("Client")]
[Authorize]
public sealed class MessagingController(TeamlyDbContext db, UserManager<AppUser> users, IWebHostEnvironment environment,
    ILogger<MessagingController> logger) : ControllerBase
{
    private const int FreeClientMessageLimit = 4;
    private const long MaxAttachmentBytes = 5 * 1024 * 1024;
    private string UserId => users.GetUserId(User)!;

    [HttpGet("/api/notifications")]
    public async Task<IActionResult> Notifications([FromQuery] int? page = null)
    {
        var query = db.Notifications.AsNoTracking().Where(x => x.UserId == UserId);
        var rows = query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Select(x => new { x.Id, x.Kind, x.Title, x.Body, x.Link, x.CreatedAt, x.ReadAt });
        // Other clients still consume a plain list for recent alerts.
        if (page == null) return Ok(await rows.Take(100).ToListAsync());
        const int pageSize = 15;
        var counts = await query.GroupBy(x => x.UserId)
            .Select(g => new { Total = g.Count(), Unread = g.Count(n => n.ReadAt == null) })
            .SingleOrDefaultAsync();
        var total = counts?.Total ?? 0;
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var current = Math.Clamp(page.Value, 1, pages);
        var items = await rows.Skip((current - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { items, total, unread = counts?.Unread ?? 0, page = current, pages, pageSize });
    }

    [HttpPost("/api/notifications/{id:int}/read")]
    public async Task<IActionResult> MarkNotificationRead(int id)
    {
        var n = await db.Notifications.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);
        if (n is null) return NotFound();
        n.ReadAt ??= DateTime.UtcNow; await db.SaveChangesAsync(); return NoContent();
    }

    [HttpPost("/api/notifications/read-all")]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        await db.Notifications.Where(x => x.UserId == UserId && x.ReadAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.ReadAt, DateTime.UtcNow));
        return NoContent();
    }

    [HttpGet("/api/conversations")]
    public async Task<IActionResult> Conversations() => Ok(await db.ConversationParticipants.AsNoTracking()
        .Where(x => x.UserId == UserId).OrderByDescending(x => x.Conversation.CreatedAt)
        .Select(x => new { x.Conversation.Id, x.Conversation.ProjectId, Project = x.Conversation.Project.Name,
            Location = x.Conversation.Project.Location, x.Conversation.Project.EventDate, x.Conversation.Project.Budget,
            Service = x.Conversation.Project.ServiceCategory, Members = x.Conversation.Participants.Select(p => p.User.DisplayName),
            IsPaid = db.UnlockedProjects.Any(p=>p.Id==x.Conversation.ProjectId),
            ClientMessageCount = x.Conversation.Messages.Count(m => m.SenderUserId == x.Conversation.Project.ClientUserId),
            FreeClientMessageLimit,
            LastMessage = x.Conversation.Messages.OrderByDescending(m => m.SentAt).Select(m => m.Body).FirstOrDefault(),
            UpdatedAt = x.Conversation.Messages.Max(m => (DateTime?)m.SentAt) ?? x.Conversation.CreatedAt })
        .ToListAsync());

    [HttpGet("/api/conversations/{id:int}/access")]
    public async Task<IActionResult> ConversationAccess(int id)
    {
        var allowed = await db.ConversationParticipants.AnyAsync(x => x.ConversationId == id && x.UserId == UserId);
        if (!allowed) return Forbid();
        var access = await GetChatEntitlement(id);
        return access is null ? NotFound() : Ok(access);
    }

    [HttpPost("/api/conversations/{id:int}/messages")]
    public async Task<IActionResult> SendMessage(int id, SendMessageDto d)
    {
        var convo = await db.Conversations.Include(x => x.Participants).Include(x => x.Project).SingleOrDefaultAsync(x => x.Id == id);
        if (convo is null) return NotFound();
        if (!convo.Participants.Any(x => x.UserId == UserId)) return Forbid();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var access = await GetChatEntitlement(id);
        if (access is null) return NotFound();
        if (!access.CanSend)
            return Conflict(new { error = "The four free client messages have been used. The client must pay the required deposits to unlock project chat.", paymentRequired = true, access.IsPaid, access.ClientMessageCount, access.FreeClientMessageLimit });
        var msg = new Message { ConversationId = id, SenderUserId = UserId, Body = d.Body.Trim() };
        db.Messages.Add(msg);
        var recipientIds = convo.Participants.Where(x => x.UserId != UserId).Select(x => x.UserId).ToArray();
        foreach (var recipient in recipientIds)
            db.Notifications.Add(new Notification { UserId = recipient, Kind = "message", Title = "New message", Body = $"New message about {convo.Project.Name}." });
        await db.SaveChangesAsync();
        var updatedAccess = await GetChatEntitlement(id);
        await transaction.CommitAsync();
        return Created($"/api/conversations/{id}/messages/{msg.Id}", new { msg.Id, msg.Body, msg.SentAt, Access = updatedAccess });
    }

    [HttpPost("/api/conversations/{id:int}/messages/attachment")]
    [RequestSizeLimit(MaxAttachmentBytes + 64 * 1024)]
    public async Task<IActionResult> SendMessageAttachment(int id, [FromForm] SendMessageAttachmentDto d, CancellationToken cancellationToken)
    {
        var convo = await db.Conversations.Include(x => x.Participants).Include(x => x.Project).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (convo is null) return NotFound();
        if (!convo.Participants.Any(x => x.UserId == UserId)) return Forbid();
        var body = d.Body?.Trim() ?? "";
        if (body.Length > 250) return BadRequest(new { error = "Messages can contain up to 250 characters." });
        if (d.File is null || d.File.Length == 0) return BadRequest(new { error = "Choose an image to attach." });
        if (d.File.Length > MaxAttachmentBytes) return BadRequest(new { error = "Images must be 5 MB or smaller." });

        var extension = Path.GetExtension(d.File.FileName).ToLowerInvariant();
        var allowedTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp", [".gif"] = "image/gif"
        };
        if (!allowedTypes.TryGetValue(extension, out var contentType)
            || !string.Equals(d.File.ContentType, contentType, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "Choose a JPG, PNG, WebP, or GIF image." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var access = await GetChatEntitlement(id);
        if (access is null) return NotFound();
        if (!access.CanSend)
            return Conflict(new { error = "The four free client messages have been used. The client must pay the required deposits to unlock project chat.", paymentRequired = true, access.IsPaid, access.ClientMessageCount, access.FreeClientMessageLimit });

        var directory = Path.Combine(environment.WebRootPath, "uploads", "messages", id.ToString());
        Directory.CreateDirectory(directory);
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var diskPath = Path.Combine(directory, storedName);
        try
        {
            await using (var stream = new FileStream(diskPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                await d.File.CopyToAsync(stream, cancellationToken);
            var message = new Message
            {
                ConversationId = id,
                SenderUserId = UserId,
                Body = body,
                AttachmentUrl = $"/uploads/messages/{id}/{storedName}",
                AttachmentName = Path.GetFileName(d.File.FileName)[..Math.Min(Path.GetFileName(d.File.FileName).Length, 255)],
                AttachmentContentType = contentType
            };
            db.Messages.Add(message);
            foreach (var recipient in convo.Participants.Where(x => x.UserId != UserId).Select(x => x.UserId))
                db.Notifications.Add(new Notification { UserId = recipient, Kind = "message", Title = "New message", Body = $"New message about {convo.Project.Name}." });
            await db.SaveChangesAsync(cancellationToken);
            var updatedAccess = await GetChatEntitlement(id);
            await transaction.CommitAsync(cancellationToken);
            return Created($"/api/conversations/{id}/messages/{message.Id}", new { message.Id, message.Body, message.AttachmentUrl, message.AttachmentName, message.AttachmentContentType, message.SentAt, Access = updatedAccess });
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            if (System.IO.File.Exists(diskPath)) System.IO.File.Delete(diskPath);
            throw;
        }
    }

    [HttpGet("/api/conversations/{id:int}/messages")]
    public async Task<IActionResult> Messages(int id)
    {
        var allowed = await db.ConversationParticipants.AnyAsync(x => x.ConversationId == id && x.UserId == UserId);
        if (!allowed) return Forbid();
        return Ok(await db.Messages.AsNoTracking().Where(x => x.ConversationId == id).OrderBy(x => x.SentAt)
            .Select(x => new { x.Id, x.SenderUserId, Sender = x.Sender.DisplayName, x.Body, x.AttachmentUrl, x.AttachmentName, x.AttachmentContentType, x.SentAt, x.ReadAt }).ToListAsync());
    }

    // Saved messages keep their original URL. PrivateUploads stops static files from serving it.
    [HttpGet("/uploads/messages/{id:int}/{fileName}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MessageAttachment(int id, string fileName, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin") &&
            !await db.ConversationParticipants.AnyAsync(x => x.ConversationId == id && x.UserId == UserId, cancellationToken))
            return NotFound();
        var url = $"/uploads/messages/{id}/{fileName}";
        var contentType = await db.Messages.AsNoTracking().Where(x => x.ConversationId == id && x.AttachmentUrl == url)
            .Select(x => x.AttachmentContentType).FirstOrDefaultAsync(cancellationToken);
        if (contentType is null) return NotFound();
        var path = Path.Combine(environment.WebRootPath, "uploads", "messages", id.ToString(), Path.GetFileName(fileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(path, contentType);
    }

    private async Task<ChatEntitlement?> GetChatEntitlement(int conversationId)
    {
        var project = await db.Conversations.AsNoTracking().Where(x => x.Id == conversationId)
            .Select(x => new { x.ProjectId, x.Project.ClientUserId }).SingleOrDefaultAsync();
        if (project is null) return null;
        var isPaid = await db.UnlockedProjects.AnyAsync(p=>p.Id==project.ProjectId);
        var clientMessageCount = await db.Messages.AsNoTracking().CountAsync(x => x.ConversationId == conversationId
            && x.SenderUserId == project.ClientUserId);
        return new ChatEntitlement(isPaid, clientMessageCount, FreeClientMessageLimit,
            isPaid || clientMessageCount < FreeClientMessageLimit);
    }

    private sealed record ChatEntitlement(bool IsPaid, int ClientMessageCount, int FreeClientMessageLimit, bool CanSend);

    [HttpGet("/api/ai/conversations")]
    public async Task<IActionResult> AiConversations() => Ok(await db.AiConversations.AsNoTracking()
        .Where(x => x.UserId == UserId).OrderByDescending(x => x.UpdatedAt)
        .Select(x => new { x.Id, x.Title, x.CreatedAt, x.UpdatedAt, MessageCount = x.Messages.Count }).ToListAsync());

    [HttpPost("/api/ai/conversations")]
    public async Task<IActionResult> CreateAiConversation(CreateAiConversationDto d)
    {
        var conversation = new AiConversation { UserId = UserId, Title = d.Title.Trim() };
        db.AiConversations.Add(conversation); await db.SaveChangesAsync();
        return Created($"/api/ai/conversations/{conversation.Id}", new { conversation.Id, conversation.Title, conversation.CreatedAt });
    }

    [HttpGet("/api/ai/conversations/{id:int}/messages")]
    public async Task<IActionResult> AiMessages(int id)
    {
        var ownsConversation = await db.AiConversations.AnyAsync(x => x.Id == id && x.UserId == UserId);
        if (!ownsConversation) return NotFound();
        return Ok(await db.AiMessages.AsNoTracking().Where(x => x.AiConversationId == id).OrderBy(x => x.CreatedAt)
            .Select(x => new { x.Id, x.Role, x.Content, x.CreatedAt }).ToListAsync());
    }

    [HttpPost("/api/ai/conversations/{id:int}/messages")]
    public async Task<IActionResult> SaveAiMessage(int id, SaveAiMessageDto d)
    {
        var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);
        if (conversation is null) return NotFound();
        var message = new AiMessage { AiConversationId = id, Role = "user", Content = d.Content.Trim() };
        db.AiMessages.Add(message); conversation.UpdatedAt = DateTime.UtcNow;
        if (conversation.Title == "New project chat") conversation.Title = d.Content.Trim()[..Math.Min(46, d.Content.Trim().Length)];
        await db.SaveChangesAsync();
        return Created($"/api/ai/conversations/{id}/messages/{message.Id}", new { message.Id, message.Role, message.Content, message.CreatedAt });
    }

    [HttpPut("/api/ai/conversations/{id:int}/messages/{messageId:int}")]
    public async Task<IActionResult> EditAiMessage(int id, int messageId, [FromBody] SaveAiMessageDto d)
    {
        try
        {
            var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);
            if (conversation is null) return NotFound();
            var message = await db.AiMessages.SingleOrDefaultAsync(x => x.Id == messageId
                && x.AiConversationId == id && x.Role == "user");
            if (message is null) return NotFound();

            var content = d.Content.Trim();
            message.Content = content;
            conversation.UpdatedAt = DateTime.UtcNow;
            var firstUserMessageId = await db.AiMessages.Where(x => x.AiConversationId == id && x.Role == "user")
                .OrderBy(x => x.Id).Select(x => x.Id).FirstOrDefaultAsync();
            if (firstUserMessageId == messageId)
                conversation.Title = content[..Math.Min(46, content.Length)];

            await db.SaveChangesAsync();
            return Ok(new { message.Id, message.Content, message.CreatedAt, conversation.Title });
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not edit AI message {MessageId} in conversation {ConversationId} for user {UserId}.", messageId, id, UserId);
            var error = environment.IsDevelopment()
                ? $"Could not save edited message ({exception.GetType().Name}): {exception.Message}"
                : "Could not save the edited message. Please try again.";
            return StatusCode(StatusCodes.Status500InternalServerError, new { error });
        }
    }

    [HttpPut("/api/ai/conversations/{id:int}")]
    public async Task<IActionResult> RenameAiConversation(int id, CreateAiConversationDto d)
    {
        var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);
        if (conversation is null) return NotFound();
        conversation.Title = d.Title.Trim(); conversation.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(); return Ok(new { conversation.Id, conversation.Title, conversation.UpdatedAt });
    }

    [HttpDelete("/api/ai/conversations/{id:int}")]
    public async Task<IActionResult> DeleteAiConversation(int id)
    {
        var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);
        if (conversation is null) return NotFound();
        db.AiConversations.Remove(conversation); await db.SaveChangesAsync(); return NoContent();
    }
}
