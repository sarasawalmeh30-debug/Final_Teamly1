namespace TEAMLY.Web.Areas.Admin.Models;

public record MonthTotal(DateTime Month, decimal Total);
public record ProjectPaymentsViewModel(int ProjectId, string Client, string Project, decimal Paid, decimal Fee, DateTime Latest, List<PaymentRow> Items);
public record FinancialPageViewModel(List<PaymentRow> Payments, List<MonthTotal> Months, List<ProjectPaymentsViewModel> Projects, List<SubscriptionRow> Subscriptions);
