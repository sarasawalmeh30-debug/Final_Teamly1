using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Company.Models;

public sealed record TeamMemberRow(int Id, string Name, string Email, string Position);
public sealed record AssignmentRow(int Id, int EmployeeId, string Employee, string Status, bool Emailed, string? Note);

/// <summary>A pending client request that needs a team.</summary>
public sealed record TeamRequest(int Id, string Project, string Client, string Service, string Location, string? Text, decimal? Budget, DateTime? EventDate,
    DateTime? ScheduledFor, int Hours, DateTime? RespondBy, List<AssignmentRow> Assignments)
{
    public bool Ready => Assignments.Count > 0 && Assignments.All(x => x.Status == "Approved");
}

/// <summary>An employee's answer to a task that was sent by email.</summary>
public sealed record TaskReply(string Employee, string Project, string Role, bool Sent, bool? Available, string? Note, DateTime? RespondedAt, DateTime ExpiresAt)
{
    public (string Label, string Tone) State => Available switch
    {
        true => ("Available", "yes"), false => ("Unavailable", "no"),
        _ => !Sent ? ("Email not sent", "no") : ExpiresAt <= DateTime.UtcNow ? ("Expired", "closed") : ("Awaiting reply", "waiting")
    };
}

public sealed record TeamPageViewModel(List<TeamMemberRow> Employees, List<TeamRequest> Requests, List<TaskReply> Replies)
{
    public int? Focus { get; init; }
    public EmployeeForm Employee { get; init; } = new();
    /// <summary>The task email to show again after it could not be sent.</summary>
    public TaskForm? Task { get; init; }
}

public class EmployeeForm
{
    [Required(ErrorMessage = "Enter the employee's name."), StringLength(120)] public string Name { get; set; } = "";
    [Required(ErrorMessage = "Enter a valid email address."), EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(256)] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Enter the employee's position."), StringLength(100)] public string Position { get; set; } = "";
}

public class TaskForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Enter a project name."), StringLength(160)] public string Project { get; set; } = "";
    [Required(ErrorMessage = "Enter the role on this project."), StringLength(100)] public string Role { get; set; } = "";
    [StringLength(1000)] public string? Note { get; set; }
}

public class AssignTeamForm
{
    public int RequestId { get; set; }
    [MinLength(1, ErrorMessage = "Select at least one employee for this request.")] public List<int> EmployeeIds { get; set; } = [];
    /// <summary>One note for everyone. A note under <see cref="Notes"/> replaces it for that employee.</summary>
    [StringLength(1000)] public string? Note { get; set; }
    public Dictionary<int, string?> Notes { get; set; } = [];
}

/// <summary>What an invited employee sees from the emailed link.</summary>
public sealed record EmployeeReviewViewModel(string Token, string Title, string Intro)
{
    public CompanyRequestAssignment? Assignment { get; init; }
    public string? Message { get; init; }
    public bool Error { get; init; }
    public bool Open { get; init; }
}
