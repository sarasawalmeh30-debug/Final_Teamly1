using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Contracts;

public record DirectEmployeeTaskDto([Required, MaxLength(160)] string Project, [Required, MaxLength(100)] string Role, [MaxLength(1000)] string? Note);
