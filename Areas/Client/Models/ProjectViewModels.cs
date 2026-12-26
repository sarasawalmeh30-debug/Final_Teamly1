using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Areas.Client.Models;

public class ProjectFormViewModel
{
    [Required(ErrorMessage = "Enter a project name."), StringLength(180)] public string Name { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
    [Required(ErrorMessage = "Enter the project location."), StringLength(160)] public string Location { get; set; } = "";
    [Required(ErrorMessage = "Choose a service."), StringLength(100)] public string ServiceCategory { get; set; } = "";
    [Range(0, 100000000)] public decimal? Budget { get; set; }
    public DateTime? EventDate { get; set; }
}

public class SendRequestViewModel
{
    [Range(1, int.MaxValue)] public int ProviderId { get; set; }
    public DateTime StartsAt { get; set; }
    [Range(1, 8760)] public int DurationHours { get; set; } = 1;
    public int? OfferId { get; set; }
    [Range(1, 500)] public int PackageCount { get; set; } = 1;
    [StringLength(1000)] public string? Message { get; set; }
    [StringLength(300)] public string? DeliveryLocation { get; set; }
    [StringLength(1500)] public string? DeliveryNotes { get; set; }
}
