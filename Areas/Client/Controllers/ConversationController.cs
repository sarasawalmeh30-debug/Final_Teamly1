using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>The project chats of a client or a provider. A chat opens when a provider accepts a request.</summary>
[Authorize]
public sealed class ConversationController(TeamlyDbContext db, IWebHostEnvironment environment) : ClientController
{
    private const string Members = "Client,IndividualProvider,CompanyProvider";
    private const long MaxImageBytes = 5 * 1024 * 1024;
    private static readonly Dictionary<string, string> ImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp", [".gif"] = "image/gif"
    };

    /// <summary>The page also reloads itself in the background to show new messages.</summary>
    [HttpGet, Authorize(Roles = Members)]
    public Task<IActionResult> Index(string? conversation, int? projectId, string? payment) =>
        Page(conversation, projectId, payment == "success", null, TempData["MeetingError"] as string);

    private async Task<IActionResult> Page(string? conversation, int? projectId, bool justPaid = false, string? draft = null, string? error = null)
    {
        var chats = await db.ConversationParticipants.AsNoTracking().Where(x => x.UserId == UserId).OrderByDescending(x => x.Conversation.CreatedAt)
            .Select(x => new ChatRow(x.ConversationId, x.Conversation.ProjectId, x.Conversation.Project.Name, x.Conversation.Project.Location,
                x.Conversation.Project.EventDate, x.Conversation.Project.Budget ?? 0, x.Conversation.Participants.Select(p => p.User.DisplayName).ToList(),
                db.UnlockedProjects.Any(p => p.Id == x.Conversation.ProjectId),
                x.Conversation.Messages.Count(m => m.SenderUserId == x.Conversation.Project.ClientUserId),
                x.Conversation.Messages.OrderByDescending(m => m.SentAt).Select(m => m.Body).FirstOrDefault()))
            .ToListAsync();
        // Older links write the number as db-12.
        var open = chats.FirstOrDefault(x => conversation == x.Id.ToString() || conversation == $"db-{x.Id}")
            ?? chats.FirstOrDefault(x => x.ProjectId == projectId) ?? chats.FirstOrDefault();
        var messages = open is null ? [] : await db.Messages.AsNoTracking().Where(x => x.ConversationId == open.Id).OrderBy(x => x.SentAt)
            .Select(x => new ChatMessage(x.Id, x.SenderUserId == UserId, x.Sender.DisplayName, x.Body, x.AttachmentUrl, x.SentAt)).ToListAsync();
        return View("Index", new ConversationPageViewModel
        {
            Provider = !IsClient, Chats = chats, Open = open, Messages = messages, JustPaid = justPaid, Draft = draft, Error = error
        });
    }

    [HttpPost, Authorize(Roles = Members), ValidateAntiForgeryToken, RequestSizeLimit(MaxImageBytes + 64 * 1024)]
    public async Task<IActionResult> Send(int id, string? body, IFormFile? image, CancellationToken cancellationToken)
    {
        var chat = await db.Conversations.Include(x => x.Participants).Include(x => x.Project)
            .SingleOrDefaultAsync(x => x.Id == id && x.Participants.Any(p => p.UserId == UserId), cancellationToken);
        if (chat is null) return NotFound();
        body = body?.Trim() ?? "";
        if (image is null && body.Length == 0) ModelState.AddModelError("", "Write a message first.");
        else if (body.Length > (image is null ? 4000 : 250)) ModelState.AddModelError("", $"Messages can contain up to {(image is null ? 4000 : 250)} characters.");
        else if (image is not null && Refuse(image) is { } problem) ModelState.AddModelError("", problem);
        if (!ModelState.IsValid) return await NotSent();

        string? path = null;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            // Counted inside the transaction, so two quick messages cannot both be the last free one.
            if (!await db.UnlockedProjects.AnyAsync(p => p.Id == chat.ProjectId, cancellationToken)
                && await db.Messages.CountAsync(x => x.ConversationId == id && x.SenderUserId == chat.Project.ClientUserId, cancellationToken) >= ChatRow.FreeMessages)
            {
                await transaction.RollbackAsync(cancellationToken);
                ModelState.AddModelError("", "The four free client messages have been used. The client must pay the required deposits to unlock project chat.");
                return await NotSent();
            }
            var message = new Message { ConversationId = id, SenderUserId = UserId, Body = body };
            if (image is not null)
            {
                var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
                var stored = $"{Guid.NewGuid():N}{extension}";
                path = Path.Combine(Folder(id), stored);
                Directory.CreateDirectory(Folder(id));
                await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    await image.CopyToAsync(stream, cancellationToken);
                var name = Path.GetFileName(image.FileName);
                message.AttachmentUrl = $"/uploads/messages/{id}/{stored}";
                message.AttachmentName = name[..Math.Min(name.Length, 255)];
                message.AttachmentContentType = ImageTypes[extension];
            }
            db.Messages.Add(message);
            db.Notifications.AddRange(chat.Participants.Where(x => x.UserId != UserId).Select(x => new Notification
            {
                UserId = x.UserId, Kind = "message", Title = "New message", Body = $"New message about {chat.Project.Name}."
            }));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Done(() => RedirectToAction(nameof(Index), Link(id)), new { message.Id, message.Body, message.SentAt });
        }
        catch
        {
            if (path is not null) System.IO.File.Delete(path);
            throw;
        }

        async Task<IActionResult> NotSent() => WantsData ? Conflict(new { error = FormErrors }) : await Page(id.ToString(), null, false, body, FormErrors);
    }

    private static string? Refuse(IFormFile image) => image.Length == 0 ? "Choose an image to attach."
        : image.Length > MaxImageBytes ? "Images must be 5 MB or smaller."
        : !ImageTypes.TryGetValue(Path.GetExtension(image.FileName), out var type) || !type.Equals(image.ContentType, StringComparison.OrdinalIgnoreCase)
            ? "Choose a JPG, PNG, WebP, or GIF image." : null;

    /// <summary>Opens the project's meeting room after the deposits are paid. Everyone in the chat gets the same room.</summary>
    [HttpPost, Authorize(Roles = Members), ValidateAntiForgeryToken]
    public async Task<IActionResult> Meeting(int id)
    {
        var chat = await db.Conversations.SingleOrDefaultAsync(x => x.Id == id && x.Participants.Any(p => p.UserId == UserId));
        if (chat is null) return NotFound();
        if (!await db.UnlockedProjects.AnyAsync(x => x.Id == chat.ProjectId)) return await Page(id.ToString(), null, false, null, MeetingController.Locked);
        if (string.IsNullOrWhiteSpace(chat.RoomName))
        {
            chat.RoomName = $"teamly-{Guid.NewGuid():N}";
            await db.SaveChangesAsync();
        }
        return RedirectToAction("Index", "Meeting", new { room = chat.RoomName, projectId = chat.ProjectId, role = IsClient ? null : "provider" });
    }

    /// <summary>A chat image. <see cref="Services.PrivateUploads"/> stops static files from serving it, so only the chat's members and administrators see it.</summary>
    [HttpGet("/uploads/messages/{id:int}/{fileName}")]
    public async Task<IActionResult> Image(int id, string fileName, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin") && !await db.ConversationParticipants.AnyAsync(x => x.ConversationId == id && x.UserId == UserId, cancellationToken)) return NotFound();
        var url = $"/uploads/messages/{id}/{fileName}";
        var type = await db.Messages.AsNoTracking().Where(x => x.ConversationId == id && x.AttachmentUrl == url)
            .Select(x => x.AttachmentContentType).FirstOrDefaultAsync(cancellationToken);
        var path = Path.Combine(Folder(id), Path.GetFileName(fileName));
        if (type is null || !System.IO.File.Exists(path)) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(path, type);
    }

    private string Folder(int id) => Path.Combine(environment.WebRootPath, "uploads", "messages", id.ToString());

    private object Link(int id) => new { conversation = id, role = IsClient ? null : "provider" };
}
