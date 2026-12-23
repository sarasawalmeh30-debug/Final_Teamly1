using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Admin.Controllers;

public record ProjectChatRow(int Id, string Name, string Client, int Rooms, int Count, DateTime Latest);
public record AdminInbox(List<ContactMessage> Contacts, List<ProjectChatRow> Projects);

[Area("Admin"), Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MessagesController(TeamlyDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken token)
    {
        var contacts = await db.ContactMessages.AsNoTracking().OrderByDescending(x => x.SubmittedAt).ToListAsync(token);
        var projects = await db.Messages.AsNoTracking()
            .GroupBy(m => new { m.Conversation.ProjectId, m.Conversation.Project.Name, Client = m.Conversation.Project.Client.DisplayName })
            .OrderByDescending(g => g.Max(m => m.SentAt))
            .Select(g => new ProjectChatRow(g.Key.ProjectId, g.Key.Name, g.Key.Client,
                g.Select(m => m.ConversationId).Distinct().Count(), g.Count(), g.Max(m => m.SentAt)))
            .ToListAsync(token);
        return View(new AdminInbox(contacts, projects));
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
