using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

[AllowAnonymous]
public sealed class HelpController(TeamlyDbContext db) : ClientController
{
    [HttpGet]
    public IActionResult Index(string? project, string? provider)
    {
        ModelState.Clear();
        return View(new HelpViewModel { Project = project, Provider = provider });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(HelpViewModel form)
    {
        if (!string.IsNullOrEmpty(form.Issue) && !HelpViewModel.Issues.Contains(form.Issue)) ModelState.AddModelError(nameof(form.Issue), "Select a message type.");
        if (form.Issue == "Others" && string.IsNullOrWhiteSpace(form.Subject)) ModelState.AddModelError(nameof(form.Subject), "Please complete all required fields.");
        if (!ModelState.IsValid) return View(form);

        var context = string.Join(" | ", new[] { ("Project", form.Project), ("Provider", form.Provider) }
            .Where(x => !string.IsNullOrWhiteSpace(x.Item2)).Select(x => $"{x.Item1}: {x.Item2!.Trim()}"));
        var email = form.Email.Trim();
        var message = new ContactMessage
        {
            Name = email.Split('@')[0] is var name && name.Length > 120 ? name[..120] : name, Email = email,
            Subject = form.Issue == "Others" ? form.Subject!.Trim() : form.Issue,
            Body = form.Description.Trim() + (context.Length > 0 ? "\n\n" + context : ""),
            Source = "Help Center", Status = "New", SubmittedAt = DateTime.UtcNow
        };
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.ContactMessages.Add(message);
        await db.SaveChangesAsync();
        var admins = await (from role in db.Roles join link in db.UserRoles on role.Id equals link.RoleId
            where role.Name == "Admin" select link.UserId).Distinct().ToListAsync();
        db.Notifications.AddRange(admins.Select(admin => new Notification
        {
            UserId = admin, Kind = "contact", Title = "New Contact Us message",
            Body = $"Contact message #{message.Id} from {message.Email}: {message.Subject}", CreatedAt = message.SubmittedAt
        }));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Sent"] = true;
        return RedirectToAction(nameof(Index));
    }
}
