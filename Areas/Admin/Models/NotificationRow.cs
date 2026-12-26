namespace TEAMLY.Web.Areas.Admin.Models;

public record NotificationRow(int Id, string Kind, string Title, string Actor, string Detail, DateTime Created, string? Link, bool IsRead);
