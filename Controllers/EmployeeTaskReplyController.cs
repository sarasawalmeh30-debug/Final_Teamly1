using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;

namespace TEAMLY.Web.Controllers;

public sealed record EmployeeReplyPage(string Project, string Role, string Company, string? Instructions, string Token, bool Answered);

[AllowAnonymous, Route("employee-task/reply"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EmployeeTaskReplyController(TeamlyDbContext db) : Controller
{
    private IQueryable<TEAMLY.Web.Models.EmployeeTaskInvitation> Invitation(string? token)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token ?? "")));
        return db.EmployeeTaskInvitations.Where(x => x.TokenHash == hash && x.Employee.IsActive && x.ExpiresAt > DateTime.UtcNow);
    }

    [HttpGet]
    public async Task<IActionResult> Index(string token)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var page = await Invitation(token).Select(x => new EmployeeReplyPage(x.Project, x.Role,
            x.Employee.Company.DisplayBusinessName, x.Instructions, token, x.RespondedAt != null)).SingleOrDefaultAsync();
        return page is null ? NotFound("رابط المهمة غير صالح أو انتهت صلاحيته.") : View(page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([FromForm] string token, [FromForm, Required] bool? available,
        [FromForm, MaxLength(1000)] string? note)
    {
        if (!ModelState.IsValid || !available.HasValue) return BadRequest("اختر متاح أو غير متاح. الحد الأقصى للملاحظة ١٠٠٠ حرف.");
        await Invitation(token).Where(x => x.RespondedAt == null).ExecuteUpdateAsync(set => set
            .SetProperty(x => x.Available, available)
            .SetProperty(x => x.ResponseNote, string.IsNullOrWhiteSpace(note) ? null : note.Trim())
            .SetProperty(x => x.RespondedAt, DateTime.UtcNow));
        return RedirectToAction(nameof(Index), new { token });
    }
}
