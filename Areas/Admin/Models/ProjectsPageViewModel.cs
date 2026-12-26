namespace TEAMLY.Web.Areas.Admin.Models;

public record ProjectListItem(ProjectRow Project, bool Followed);
public record ProjectsPageViewModel(List<ProjectListItem> Projects);
public record ProjectDetailsViewModel(ProjectRow Project, bool Followed, string? ProviderType, string? ProviderEmail,
    List<RequestRow> Requests, List<PaymentRow> Payments, List<ActivityRow> Activity);
