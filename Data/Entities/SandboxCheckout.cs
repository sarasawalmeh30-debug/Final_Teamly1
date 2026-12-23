using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TEAMLY.Web.Models;

public sealed class SandboxCheckout
{
    [Key, MaxLength(120)] public string CheckoutKey { get; set; } = "";
    public Guid RequestId { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string UserId { get; set; } = "";
    [Precision(18, 2)] public decimal Amount { get; set; }
    [MaxLength(120)] public string? MessageId { get; set; }
    [MaxLength(100)] public string? GatewayStatus { get; set; }
}
