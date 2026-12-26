using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Models;

/// <summary>One line of a provider's work history.</summary>
public class ProviderExperience
{
    public int Id { get; set; }
    public int ProviderProfileId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    [MaxLength(100)] public string Project { get; set; } = "";
    [MaxLength(100)] public string Role { get; set; } = "";
    /// <summary>Free text, such as "2022 – 2024".</summary>
    [MaxLength(80)] public string Period { get; set; } = "";
    [MaxLength(500)] public string Description { get; set; } = "";
    public int SortOrder { get; set; }
}
