namespace TEAMLY.Web.Areas.Admin.Models;

public record ContactNotice(string Kind, DateTime? ReadAt);
public record DashboardViewModel(string AdminName, List<string> Services, List<ClientRow> Clients, List<ProviderRow> Providers,
    List<ProjectRow> Projects, List<RequestRow> Requests, List<PaymentRow> Transactions, List<SubscriptionRow> Subscriptions,
    List<ContactNotice> Notifications);
