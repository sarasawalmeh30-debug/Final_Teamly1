using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Areas.Company.Models;
using TEAMLY.Web.Controllers;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Company.Controllers;

/// <summary>A company's employees and the client requests they have to approve.</summary>
[Area("Company")]
[Authorize(Roles = "CompanyProvider")]
public sealed class TeamController(TeamlyDbContext db, CompanyTeam team, ProjectWorkflowService workflow) : PageController
{
    private string Origin => $"{Request.Scheme}://{Request.Host}";

    [HttpGet]
    public async Task<IActionResult> Index(int? requestId) => View(await team.Load(UserId) with { Focus = requestId });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Add(EmployeeForm form) => Run(async () =>
    {
        await team.Add(UserId, form);
        return "Employee added to your company team.";
    }, page => page with { Employee = form });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Remove(int id) => Run(async () =>
    {
        await team.Remove(UserId, id);
        return "Employee removed from active assignments.";
    });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> SendTask(TaskForm form, CancellationToken ct) => Run(async () => $"Task email sent to {await team.SendTask(UserId, form, ct)}.",
        page => page with { Task = form });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Assign(AssignTeamForm form, CancellationToken ct) => Run(async () => await team.Assign(UserId, form, Origin, ct)
        ? "Request details emailed to the selected employees by TEAMLY."
        : "Assignments saved, but one or more invitation emails were not sent. Use Resend to retry delivery.", page => page with { Focus = form.RequestId });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Resend(int id, CancellationToken ct) => Run(async () =>
    {
        await team.Resend(UserId, id, Origin, ct);
        return "Invitation email sent.";
    });

    /// <summary>Accepts the client's request after the whole team approved, then opens the project chat.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(int id)
    {
        int project = 0;
        var result = await Run(async () =>
        {
            project = (await workflow.DecideAsync(UserId, id, true)).ProjectId;
            return "All employees approved. The client request is accepted and the project chat is ready.";
        }, page => page with { Focus = id });
        var chat = project == 0 ? null : await db.Conversations.Where(x => x.ProjectId == project).Select(x => (int?)x.Id).FirstOrDefaultAsync();
        return chat is null ? result : RedirectToAction("Index", "Conversation", new { area = "Client", role = "provider", conversation = chat, projectId = project });
    }

    /// <summary>Runs one step, then shows its outcome. A refused form comes back with what was typed.</summary>
    private async Task<IActionResult> Run(Func<Task<string>> step, Func<TeamPageViewModel, TeamPageViewModel>? refill = null)
    {
        if (ModelState.IsValid)
            try
            {
                var message = await step();
                return Done(() =>
                {
                    TempData["TeamMessage"] = message;
                    return RedirectToAction(nameof(Index));
                }, new { message });
            }
            catch (KeyNotFoundException error) { return NotFound(new { error = error.Message }); }
            catch (InvalidOperationException error) { ModelState.AddModelError("", error.Message); }
        if (WantsData) return Conflict(new { error = FormErrors });
        var page = await team.Load(UserId);
        return View(nameof(Index), refill?.Invoke(page) ?? page);
    }
}
