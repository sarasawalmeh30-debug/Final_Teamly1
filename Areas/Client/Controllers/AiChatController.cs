using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>The AI Chat page and the chats a client saved. Visitors can open the page, but only a client's chats are stored.</summary>
[Authorize(Roles = "Client")]
public sealed class AiChatController(TeamlyDbContext db) : ClientController
{
    private const string NewChat = "New project chat";

    [AllowAnonymous]
    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> Conversations() => Ok(await db.AiConversations.AsNoTracking()
        .Where(x => x.UserId == UserId).OrderByDescending(x => x.UpdatedAt)
        .Select(x => new { x.Id, x.Title, x.CreatedAt, x.UpdatedAt, MessageCount = x.Messages.Count }).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Messages(int id)
    {
        if (!await db.AiConversations.AnyAsync(x => x.Id == id && x.UserId == UserId)) return NotFound();
        return Ok(await db.AiMessages.AsNoTracking().Where(x => x.AiConversationId == id).OrderBy(x => x.CreatedAt)
            .Select(x => new { x.Id, x.Role, x.Content, x.CreatedAt }).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create()
    {
        var conversation = new AiConversation { UserId = UserId, Title = NewChat };
        db.AiConversations.Add(conversation);
        await db.SaveChangesAsync();
        return Ok(new { conversation.Id, conversation.Title, conversation.CreatedAt });
    }

    /// <summary>Adds a question to a chat, or changes one that was already sent.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(int id, int? messageId, [Required(ErrorMessage = "Write a message first."), StringLength(6000, ErrorMessage = "Keep the message within 6,000 characters.")] string content)
    {
        if (!ModelState.IsValid) return Conflict(new { error = FormErrors });
        var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);
        if (conversation is null) return NotFound();
        content = content.Trim();
        var message = messageId is null ? new AiMessage { AiConversationId = id, Role = "user" }
            : await db.AiMessages.SingleOrDefaultAsync(x => x.Id == messageId && x.AiConversationId == id && x.Role == "user");
        if (message is null) return NotFound();
        message.Content = content;
        if (messageId is null) db.AiMessages.Add(message);
        conversation.UpdatedAt = DateTime.UtcNow;
        // The first question names the chat.
        var first = await db.AiMessages.Where(x => x.AiConversationId == id && x.Role == "user").OrderBy(x => x.Id).Select(x => (int?)x.Id).FirstOrDefaultAsync();
        if (first is null || first == messageId) conversation.Title = content[..Math.Min(46, content.Length)];
        await db.SaveChangesAsync();
        return Ok(new { message.Id, message.Content, message.CreatedAt, conversation.Title });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);
        if (conversation is null) return NotFound();
        db.AiConversations.Remove(conversation);
        await db.SaveChangesAsync();
        return Ok(new { });
    }
}
