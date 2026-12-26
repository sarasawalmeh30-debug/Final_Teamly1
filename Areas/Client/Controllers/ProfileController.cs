using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Client.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Client.Controllers;

[Authorize(Roles = "Client")]
public sealed class ProfileController(TeamlyDbContext db) : ClientController
{
    private Task<ClientProfile?> Profile() => db.ClientProfiles.Include(x => x.User).SingleOrDefaultAsync(x => x.UserId == UserId);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (await Profile() is not { } profile) return NotFound();
        return View(Fill(new ProfileViewModel { DisplayName = profile.User.DisplayName, Location = profile.Location ?? "" }, profile));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel form)
    {
        if (await Profile() is not { } profile) return NotFound();
        if (!ModelState.IsValid) return Refused(() => View(Fill(form, profile)));
        profile.User.DisplayName = form.DisplayName.Trim();
        profile.Location = form.Location.Trim();
        await db.SaveChangesAsync();
        return Done(() =>
        {
            TempData["Saved"] = "Your profile was saved. You can now continue with your provider request.";
            return RedirectToAction(nameof(Index));
        });
    }

    private static ProfileViewModel Fill(ProfileViewModel form, ClientProfile saved)
    {
        form.Email = saved.User.Email; form.SavedName = saved.User.DisplayName; form.SavedLocation = saved.Location;
        return form;
    }
}
