using Microsoft.EntityFrameworkCore;

namespace TEAMLY.Web.Models;

[Index(nameof(ProviderProfileId), nameof(StartUtc))]
public class ProviderBusyTime
{
    public int Id { get; set; }
    public int ProviderProfileId { get; set; }
    public ProviderProfile ProviderProfile { get; set; } = null!;
    public DateTime StartUtc { get; set; }
    public int DurationHours { get; set; }
}
