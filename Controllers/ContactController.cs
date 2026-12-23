using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using TEAMLY.Web.Contracts;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Controllers;

[ApiController]
public sealed class ContactController(TeamlyDbContext db) : ControllerBase
{
    [HttpPost("/api/contact")]
    public async Task<IActionResult> Submit(SubmitContactMessageDto dto)
    {
        var source = string.IsNullOrWhiteSpace(dto.Source) ? "Contact Us" : dto.Source.Trim();
        if (source.Length > 40) return BadRequest(new { error = "Invalid message source." });

        await using var transaction = await db.Database.BeginTransactionAsync();
        var contactMessage = new ContactMessage
        {
            Name = dto.Name.Trim(),
            Email = dto.Email.Trim(),
            Subject = dto.Subject.Trim(),
            Body = dto.Message.Trim(),
            Source = source,
            Status = "New",
            SubmittedAt = DateTime.UtcNow
        };
        db.ContactMessages.Add(contactMessage);
        await db.SaveChangesAsync();

        var adminRoleId = await db.Roles.AsNoTracking().Where(x => x.Name == "Admin").Select(x => x.Id).FirstOrDefaultAsync();
        if (adminRoleId is not null)
        {
            var adminIds = await db.UserRoles.AsNoTracking().Where(x => x.RoleId == adminRoleId)
                .Select(x => x.UserId).Distinct().ToListAsync();
            db.Notifications.AddRange(adminIds.Select(adminId => new Notification
            {
                UserId = adminId,
                Kind = "contact",
                Title = "New Contact Us message",
                Body = $"Contact message #{contactMessage.Id} from {contactMessage.Email}: {contactMessage.Subject}",
                CreatedAt = contactMessage.SubmittedAt
            }));
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(new { message = "Your message was sent to TEAMLY support." });
    }
}
