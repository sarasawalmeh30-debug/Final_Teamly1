using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>The video meeting of a project chat. Only the chat's members enter, after the deposits are paid.</summary>
[Authorize(Roles = "Client,IndividualProvider,CompanyProvider")]
public sealed class MeetingController(TeamlyDbContext db) : ClientController
{
    public const string Locked = "The meeting opens after the client pays the deposit to every provider in the project.";

    [HttpGet]
    public async Task<IActionResult> Index(string? room)
    {
        var chat = string.IsNullOrWhiteSpace(room) ? null : await db.Conversations.AsNoTracking().Include(x => x.Project).Include(x => x.Participants)
            .FirstOrDefaultAsync(x => x.RoomName == room && x.Participants.Any(p => p.UserId == UserId));
        if (chat is null) return RedirectToAction("Index", "Conversation");
        if (!await db.UnlockedProjects.AnyAsync(x => x.Id == chat.ProjectId))
        {
            TempData["MeetingError"] = Locked;
            return RedirectToAction("Index", "Conversation", new { conversation = chat.Id });
        }
        ViewData["Meeting"] = await Enter(chat);
        ViewData["Room"] = chat.RoomName;
        return View();
    }

    /// <summary>Joins the meeting that is open now, or starts a new one and tells the others.</summary>
    private async Task<int> Enter(Conversation chat)
    {
        var now = DateTime.UtcNow;
        DateTime started = now.AddHours(-4), left = now.AddMinutes(-10);
        var meeting = await db.Meetings.Where(x => x.ConversationId == chat.Id && x.StartedAt > started && (x.EndedAt == null || x.EndedAt > left))
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync();
        if (meeting is not null) meeting.EndedAt = null;
        else
        {
            db.Meetings.Add(meeting = new Meeting { ConversationId = chat.Id, StartedByUserId = UserId, StartedAt = now });
            db.Notifications.AddRange(chat.Participants.Where(x => x.UserId != UserId).Select(x => new Notification
            {
                UserId = x.UserId, Kind = "message", Title = "Video meeting started",
                Link = $"/Client/Conversation/Index?projectId={chat.ProjectId}",
                Body = $"A video meeting started for {chat.Project.Name}. Join from the project chat."
            }));
        }
        await db.SaveChangesAsync();
        return meeting.Id;
    }

    /// <summary>The page calls this when someone leaves. The last one to leave sets the end of the meeting.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Leave(int id)
    {
        var meeting = await db.Meetings.SingleOrDefaultAsync(x => x.Id == id && x.Conversation.Participants.Any(p => p.UserId == UserId));
        if (meeting is null) return NotFound();
        meeting.EndedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
