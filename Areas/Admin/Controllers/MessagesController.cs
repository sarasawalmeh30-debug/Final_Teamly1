using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Admin.Controllers;

public record ProjectChatRow(int Id, string Name, string Client, int Rooms, int Count, DateTime Latest);
public record AdminInbox(List<ContactMessage> Contacts, List<ProjectChatRow> Projects)
{
    /// <summary>The reply that was not sent, so the admin does not type it again.</summary>
    public ContactReplyForm? Unsent { get; init; }
}

public sealed class ContactReplyForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Write your reply first."), StringLength(2000, ErrorMessage = "Your reply must fit within 2000 characters.")]
    public string Body { get; set; } = "";
}

[Area("Admin"), Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MessagesController(TeamlyDbContext db, TeamlyEmailSender email) : Controller
{
    public async Task<IActionResult> Index(CancellationToken token) => View(await Inbox(token));

    /// <summary>Emails the reply, then saves it and shows it in the sender's notifications. A reply that was not sent is not saved.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(ContactReplyForm form, CancellationToken token)
    {
        var contact = await db.ContactMessages.SingleOrDefaultAsync(x => x.Id == form.Id, token);
        if (contact is null) return NotFound();
        if (ModelState.IsValid)
        {
            var body = form.Body.Trim();
            var problem = await email.SendContactReplyAsync(contact, body, token);
            if (problem is null)
            {
                db.ContactReplies.Add(new ContactReply
                {
                    ContactMessageId = contact.Id, Body = body, AdminUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!
                });
                contact.Status = "Replied";
                // The owner of that email address also finds the reply in the notifications on the site.
                var address = contact.Email.Trim().ToUpperInvariant();
                if (await db.Users.Where(x => x.NormalizedEmail == address).Select(x => x.Id).FirstOrDefaultAsync(CancellationToken.None) is { } owner)
                    db.Notifications.Add(new Notification
                    {
                        UserId = owner, Kind = "support-reply", Title = $"Reply from TEAMLY · {contact.Subject}",
                        Body = body.Length > 1000 ? body[..999] + "…" : body
                    });
                await db.SaveChangesAsync(CancellationToken.None);
                TempData["ContactReplied"] = contact.Email;
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(nameof(form.Body), problem);
        }
        return View(nameof(Index), await Inbox(token) with { Unsent = form });
    }

    private async Task<AdminInbox> Inbox(CancellationToken token)
    {
        var contacts = await db.ContactMessages.AsNoTracking().Include(x => x.Replies.OrderBy(r => r.SentAt)).OrderByDescending(x => x.SubmittedAt).ToListAsync(token);
        var projects = await db.Messages.AsNoTracking()
            .GroupBy(m => new { m.Conversation.ProjectId, m.Conversation.Project.Name, Client = m.Conversation.Project.Client.DisplayName })
            .OrderByDescending(g => g.Max(m => m.SentAt))
            .Select(g => new ProjectChatRow(g.Key.ProjectId, g.Key.Name, g.Key.Client,
                g.Select(m => m.ConversationId).Distinct().Count(), g.Count(), g.Max(m => m.SentAt)))
            .ToListAsync(token);
        return new AdminInbox(contacts, projects);
    }

    [HttpGet]
    public async Task<IActionResult> Search(string? q, CancellationToken token)
    {
        if(string.IsNullOrWhiteSpace(q)) return Ok(Array.Empty<int>());
        return Ok(await db.Messages.Where(m => m.Body.Contains(q) || m.Sender.DisplayName.Contains(q)
            || (m.Sender.Email != null && m.Sender.Email.Contains(q)) || (m.AttachmentName != null && m.AttachmentName.Contains(q))
            || (m.Conversation.RoomName != null && m.Conversation.RoomName.Contains(q)))
            .Select(m => m.Conversation.ProjectId).Distinct().ToListAsync(token));
    }

    [HttpGet]
    public async Task<IActionResult> Thread(int id, CancellationToken token)
    {
        var rooms = await db.Conversations.AsNoTracking().AsSplitQuery()
            .Where(c => c.ProjectId == id && c.Messages.Any())
            .OrderByDescending(c => c.Messages.Max(m => m.SentAt)).ThenBy(c => c.Id)
            .Select(c => new ChatRoom(c.Id, c.RoomName, c.Participants.Select(p => p.User.DisplayName).ToList(),
                c.Messages.OrderBy(m => m.SentAt).ThenBy(m => m.Id)
                    .Select(m => new ChatEntry(m.Sender.DisplayName, m.Sender.Email, m.SenderUserId == c.Project.ClientUserId,
                        m.SentAt, m.ReadAt, m.Body, m.AttachmentName, m.AttachmentUrl)).ToList()))
            .ToListAsync(token);
        return PartialView("_Thread", rooms);
    }
}

public record ChatRoom(int Id, string? Name, List<string> Participants, List<ChatEntry> Messages);
public record ChatEntry(string Sender, string? Email, bool Client, DateTime Sent, DateTime? Read, string Body, string? FileName, string? Url);
