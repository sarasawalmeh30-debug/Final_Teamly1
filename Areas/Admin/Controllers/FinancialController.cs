using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Admin.Models;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public sealed class FinancialController(TeamlyDbContext db, UserManager<AppUser> users, AdminRecords records) : AdminController(users)
{
    public async Task<IActionResult> Index()
    {
        var payments = await records.Payments();
        var now = DateTime.UtcNow.AddHours(3);
        var firstMonth = new DateTime(now.Year, now.Month, 1).AddMonths(-5);
        var totals = payments.Where(x => x.Status == "successful").ToLookup(x => new DateTime(x.Created.AddHours(3).Year, x.Created.AddHours(3).Month, 1), x => x.Amount);
        var months = Enumerable.Range(0, 6).Select(i => firstMonth.AddMonths(i)).Select(month => new MonthTotal(month, totals[month].Sum())).ToList();
        return View(new FinancialPageViewModel(payments, months, payments.GroupBy(x => x.ProjectId).Select(x => Group(x.ToList())).ToList(), await records.Subscriptions()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var payments = await records.Payments(db.Payments.Where(x => x.ProjectId == id));
        return payments.Count == 0 ? NotFound() : PartialView("_Details", Group(payments));
    }

    // Payments arrive newest first.
    private static ProjectPaymentsViewModel Group(List<PaymentRow> items) => new(items[0].ProjectId, items[0].Payer, items[0].Project,
        AdminRecords.Paid(items), items.Where(x => x.Status == "successful").Sum(x => x.Commission), items[0].Created, items);
}
