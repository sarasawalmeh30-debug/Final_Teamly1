namespace TEAMLY.Web.Areas.Admin.Models;

public record ClientListItem(ClientRow Client, int Projects, int Requests, decimal Paid);
public record ClientsPageViewModel(List<ClientListItem> Clients, int Projects, decimal Collected);
public record ClientDetailsViewModel(ClientRow Client, List<ProjectRow> Projects, List<RequestRow> Requests, List<PaymentRow> Payments, List<ActivityRow> Activity, List<ReviewRow> Reviews, List<MeetingRow> Meetings)
{
    /// <summary>Only providers who accepted. A rejected or waiting provider is not part of the team.</summary>
    public string Team(int? projectId = null) => string.Join(", ", Accepted(projectId).Select(x => x.Provider).Distinct());
    public string Services(ProjectRow project) => string.Join(", ", Accepted(project.Id).Select(x => x.Service).DefaultIfEmpty(string.Join(", ", project.Services)).Distinct());
    private IEnumerable<RequestRow> Accepted(int? projectId) => Requests.Where(x => x.Status == "accepted" && (projectId == null || x.ProjectId == projectId)).OrderBy(x => x.Id);
}
