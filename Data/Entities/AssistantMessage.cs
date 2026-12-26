using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Models;

/// <summary>One line of an account's chat with Sara in the workspace popup.</summary>
public class AssistantMessage
{
    public int Id { get; set; }
    [MaxLength(450)] public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    /// <summary>Either "user" or "assistant".</summary>
    [MaxLength(20)] public string Role { get; set; } = "";
    [MaxLength(4000)] public string Content { get; set; } = "";
    /// <summary>The chart under this answer. It is drawn again with today's numbers.</summary>
    [MaxLength(40)] public string? Figure { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
