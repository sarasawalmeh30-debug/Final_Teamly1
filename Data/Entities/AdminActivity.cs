using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TEAMLY.Web.Models;

/// <summary>A project that an admin keeps in the tracked list.</summary>
[Index(nameof(AdminUserId), nameof(ProjectId), IsUnique = true)]
public class FollowedProject
{
    public int Id { get; set; }
    [MaxLength(450)] public string AdminUserId { get; set; } = "";
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public DateTime FollowedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Marks another person's notification as seen by an admin.
/// The owner's own unread state stays in <see cref="Notification.ReadAt"/>.
/// </summary>
[Index(nameof(AdminUserId), nameof(NotificationId), IsUnique = true)]
public class AdminNotificationRead
{
    public int Id { get; set; }
    [MaxLength(450)] public string AdminUserId { get; set; } = "";
    public int NotificationId { get; set; }
    public Notification Notification { get; set; } = null!;
    public DateTime ReadAt { get; set; } = DateTime.UtcNow;
}
