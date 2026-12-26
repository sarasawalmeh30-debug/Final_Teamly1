using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Areas.Admin.Models;

public record ServiceProviderName(int Id, string Name, bool IsCompany);
public record ServiceGroup(int? Id, string Name, string Description, bool IsActive, string? ImageUrl, List<ServiceProviderName> Providers);
public record ServicesPageViewModel(List<ServiceGroup> Services, ServiceFormViewModel Form);
public class ServiceFormViewModel
{
    [Required(ErrorMessage = "Enter a service name."), StringLength(80)] public string Name { get; set; } = "";
    [StringLength(400)] public string? Description { get; set; }
    public IFormFile? Image { get; set; }
}
