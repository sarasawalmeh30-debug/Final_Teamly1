using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Areas.Provider.Models;

/// <summary>A service that providers can offer, with its photo.</summary>
public sealed record ServiceChoice(string Name, string? Photo);

/// <summary>The registration form of individual and company providers.</summary>
public sealed class ProviderRegistrationForm
{
    public bool Company { get; set; }
    [Required(ErrorMessage = NameRule), StringLength(120, MinimumLength = 2, ErrorMessage = NameRule)]
    public string Name { get; set; } = "";
    [StringLength(120, ErrorMessage = "Enter the authorized representative's name.")]
    public string? Representative { get; set; }
    [Required(ErrorMessage = "Enter a valid email address."), EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(256, ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = "";
    [Required(ErrorMessage = PasswordRule), RegularExpression(@"^(?=.*[A-Z])(?=.*[a-z])(?=.*[0-9])(?=.*[^A-Za-z0-9])[\s\S]{8,}$", ErrorMessage = PasswordRule)]
    public string Password { get; set; } = "";
    [Required(ErrorMessage = PhoneRule), RegularExpression(@"^\D*(\d\D*){7,15}$", ErrorMessage = PhoneRule), StringLength(30, ErrorMessage = PhoneRule)]
    public string Phone { get; set; } = "";
    [Required(ErrorMessage = "Enter at least one service location."), StringLength(160, MinimumLength = 2, ErrorMessage = "Enter service locations (up to 160 characters).")]
    public string Location { get; set; } = "";
    public string[] Services { get; set; } = [];
    [StringLength(2000, ErrorMessage = "Description must be 2,000 characters or fewer.")]
    public string? Description { get; set; }
    /// <summary>The price, deposit and policies of each selected service, as the terms editor writes them.</summary>
    [Required(ErrorMessage = "Complete the price, deposit and policies for every selected service."), StringLength(400_000)]
    public string Terms { get; set; } = "";
    public List<IFormFile> Files { get; set; } = [];

    private const string NameRule = "Enter a name between 2 and 120 characters.";
    private const string PasswordRule = "Password must be at least 8 characters and include uppercase, lowercase, number, and symbol.";
    private const string PhoneRule = "Enter a phone number with 7 to 15 digits.";
}
