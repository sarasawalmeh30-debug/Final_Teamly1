namespace TEAMLY.Web.Areas.Admin.Models;

public record ReviewRow(int Id, int Rating, string Comment, DateTime CreatedAt, string Project, string Client, string? ClientEmail, string Provider, string Service);
