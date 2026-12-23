using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Models;

public sealed class EmployeeTaskInvitation
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public CompanyEmployee Employee { get; set; } = null!;
    [MaxLength(160)] public string Project { get; set; } = "";
    [MaxLength(100)] public string Role { get; set; } = "";
    [MaxLength(1000)] public string? Instructions { get; set; }
    [MaxLength(64)] public string TokenHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public bool EmailSent { get; set; }
    public bool? Available { get; set; }
    [MaxLength(1000)] public string? ResponseNote { get; set; }
    public DateTime? RespondedAt { get; set; }
}
