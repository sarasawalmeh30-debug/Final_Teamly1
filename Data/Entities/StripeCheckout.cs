using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TEAMLY.Web.Models;

[Index(nameof(UserId), nameof(TargetId), nameof(Purpose))]
public class StripeCheckout
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string UserId { get; set; } = "";
    public int TargetId { get; set; }
    [MaxLength(20)] public string Purpose { get; set; } = "";
    public long UsdCents { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [MaxLength(255)] public string? SessionId { get; set; }
    public bool Closed { get; set; }
    public bool Paid { get; set; }
}
