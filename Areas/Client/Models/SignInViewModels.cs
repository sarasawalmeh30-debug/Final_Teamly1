using System.ComponentModel.DataAnnotations;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Models;

public sealed class LoginForm
{
    [Required(ErrorMessage = "Enter a valid email address."), EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = "";
    [Required(ErrorMessage = "Enter your password.")]
    public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
}

public sealed class ClientRegistrationForm
{
    [Required(ErrorMessage = NameRule), StringLength(120, MinimumLength = 2, ErrorMessage = NameRule)]
    public string FullName { get; set; } = "";
    [Required(ErrorMessage = "Enter your city and country."), StringLength(160, ErrorMessage = "Enter your city and country.")]
    public string Location { get; set; } = "";
    [Required(ErrorMessage = "Enter a valid email address."), EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(256, ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = "";
    public string? ConfirmEmail { get; set; }
    [Required(ErrorMessage = Accounts.PasswordRule), RegularExpression(StrongPassword, ErrorMessage = Accounts.PasswordRule)]
    public string Password { get; set; } = "";
    [Compare(nameof(Password), ErrorMessage = "Re-enter the same password."), Required(ErrorMessage = "Re-enter the same password.")]
    public string ConfirmPassword { get; set; } = "";
    [Range(typeof(bool), "true", "true", ErrorMessage = "Please agree to the Terms & Conditions and Privacy Policy.")]
    public bool Terms { get; set; }

    private const string NameRule = "Enter your full name (2–120 characters).";
    public const string StrongPassword = @"^(?=.*[A-Z])(?=.*[a-z])(?=.*[0-9])(?=.*[^A-Za-z0-9\s])[\s\S]{10,}$";
}

/// <summary>The popup that asks a new client for the code sent by email.</summary>
public sealed record CodePrompt(string Email, string Delivery, string? Error);

/// <summary>The password reset popup. Step 4 is the confirmation that the password changed.</summary>
public sealed record ResetPrompt(int Step, string? Email = null, string? Message = null, string? Error = null);

public sealed class LoginPageViewModel
{
    public LoginForm Form { get; init; } = new();
    public string? ReturnTo { get; init; }
    public CodePrompt? Code { get; init; }
    public ResetPrompt? Reset { get; init; }
}

public sealed class RegisterPageViewModel
{
    public ClientRegistrationForm Form { get; init; } = new();
    public string? ReturnTo { get; init; }
    public CodePrompt? Code { get; init; }
}
