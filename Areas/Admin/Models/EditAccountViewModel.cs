using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Areas.Admin.Models;

/// <summary>Edit form sharedby client and provider accounts.</summary>
public class EditAccountViewModel
{
    public string Id { get; set; } = "";
    [Required(ErrorMessage = "Enter a name with at least 2 characters.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Enter a name with at least 2 characters.")]
    public string DisplayName { get; set; } = "";
    [Required(ErrorMessage = "Enter a valid email address."), EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(160)]
    public string Email { get; set; } = "";
    [Required, RegularExpression("^(active|inactive)$", ErrorMessage = "Choose an account status.")]
    public string Status { get; set; } = "active";
}
