namespace TEAMLY.Web.Areas.Admin.Models;

public record ProviderListItem(ProviderRow Provider, int Projects);
public record ProvidersPageViewModel(List<ProviderListItem> Providers, int ProjectsServed);
public record EmployeeWork(string Project, string Client, string Service, string Status, string RequestStatus, bool EmailSent, DateTime? Date);
public record EmployeeRow(string Name, string Email, string Position, bool IsActive, List<EmployeeWork> Work);
public record ProviderDetailsViewModel(ProviderRow Provider, string Description, List<EmployeeRow> Employees, List<ProjectRow> Projects,
    List<RequestRow> Requests, List<PaymentRow> Payments, List<SubscriptionRow> Subscriptions, List<ReviewRow> Reviews, List<MeetingRow> Meetings);
