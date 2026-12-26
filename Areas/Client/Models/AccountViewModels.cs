using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Areas.Client.Models;

public class ProfileViewModel
{
    [Required(ErrorMessage = "Enter your name."), StringLength(120)]
    public string DisplayName { get; set; } = "";
    [Required(ErrorMessage = "Enter your city and country to send provider requests."), StringLength(160)]
    public string Location { get; set; } = "";
    /// <summary>Shown only. The email cannot be changed on this page.</summary>
    public string? Email { get; set; }
    public string? SavedName { get; set; }
    public string? SavedLocation { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Enter your current password.")]
    public string CurrentPassword { get; set; } = "";
    [Required(ErrorMessage = "Enter a new password."), MinLength(8, ErrorMessage = "Use at least 8 characters.")]
    public string NewPassword { get; set; } = "";
    [Required(ErrorMessage = "Confirm your new password."), Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}

public class SettingsViewModel
{
    /// <summary>home, password, email, terms or privacy.</summary>
    public string View { get; set; } = "home";
    public string Email { get; set; } = "";
    /// <summary>client, provider, admin or empty for a guest who reads a policy.</summary>
    public string Role { get; set; } = "";
    public bool Policy { get; set; }
    public ChangePasswordViewModel Password { get; set; } = new();
}

public class HelpViewModel
{
    public static readonly string[] Issues = ["Positive Feedback", "Suggestion", "General Question", "Payment Issue", "Provider Issue", "Project Issue", "Communication Issue", "Booking or Scheduling", "Technical Issue", "Others"];

    [Required(ErrorMessage = "Enter a valid email address."), EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(256)]
    public string Email { get; set; } = "";
    [Required(ErrorMessage = "Select a message type.")]
    public string Issue { get; set; } = "";
    [StringLength(100)] public string? Subject { get; set; }
    [Required(ErrorMessage = "Please complete all required fields."), StringLength(2000, MinimumLength = 3, ErrorMessage = "Write your message in 3 to 2000 characters.")]
    public string Description { get; set; } = "";
    /// <summary>Optional details from the link that opened this page.</summary>
    [StringLength(180)] public string? Project { get; set; }
    [StringLength(180)] public string? Provider { get; set; }
}
