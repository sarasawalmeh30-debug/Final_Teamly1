namespace TEAMLY.Web.Services;

// Sends old .html page addresses to their MVC routes, so bookmarks and earlier emails keep working.
public static class LegacyPages
{
    private static readonly Dictionary<string, string> Routes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["/About/About.html"] = "/About/Index",
        ["/account_profile/profile.html"] = "/Client/Profile/Index",
        ["/admain/Admin_dashboard.html"] = "/Admin/Dashboard/Index",
        ["/admain/Clients.html"] = "/Admin/Clients/Index",
        ["/admain/Financial.html"] = "/Admin/Financial/Index",
        ["/admain/Messages.html"] = "/Admin/Messages/Index",
        ["/admain/Notifications.html"] = "/Admin/Notifications/Index",
        ["/admain/Projects.html"] = "/Admin/Projects/Index",
        ["/admain/Providers.html"] = "/Admin/Providers/Index",
        ["/admain/Requests.html"] = "/Admin/Requests/Index",
        ["/admain/Reviews.html"] = "/Admin/Reviews/Index",
        ["/admain/Services.html"] = "/Admin/Services/Index",
        ["/ai_chat/ai_chat.html"] = "/Client/AiChat/Index",
        ["/ai_information/ai.html"] = "/Client/AiInformation/Index",
        ["/choose_account/choose_account.html"] = "/Client/Account/ChooseAccount",
        ["/home_page/home.html"] = "/",
        ["/login/login.html"] = "/Client/Account/Login",
        ["/needHelp/Help.html"] = "/Client/Help/Index",
        ["/notifications_client/notifications.html"] = "/Client/Notifications/Index",
        ["/payment_client/payment.html"] = "/Client/Payment/Index",
        ["/Provider/company-team.html"] = "/Company/Team/Index",
        ["/Provider/dashboard.html"] = "/Provider/Dashboard/Index",
        ["/Provider/employee-review.html"] = "/Company/EmployeeReview/Index",
        ["/Provider/notifications.html"] = "/Provider/Notifications/Index",
        ["/Provider/payment.html"] = "/Provider/Payment/Index",
        ["/Provider/profile.html"] = "/Provider/Profile/Index",
        ["/Provider/Provider_Register.html"] = "/Provider/Registration/Index",
        ["/Provider/requests.html"] = "/Provider/Requests/Index",
        ["/Provider/subscription.html"] = "/Provider/Subscription/Index",
        ["/Regester_Client/reg_client.html"] = "/Client/Account/Register",
        ["/reviews_client/reviews.html"] = "/Client/Reviews/Index",
        ["/select_provider/select_provider.html"] = "/Client/Marketplace/Index",
        ["/Settings/Settings.html"] = "/Client/Settings/Index",
        ["/Show_Profie_from_client/Profile.html"] = "/Client/ProviderProfile/Index",
        ["/sql/database.html"] = "/Admin/Database/Index",
        ["/Tracking/tracking.html"] = "/Client/Tracking/Index",
        ["/Zoom/zoom.html"] = "/Client/Meeting/Index",
    };

    public static IApplicationBuilder UseLegacyPageRedirects(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        var request = context.Request;
        if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)) &&
            Routes.TryGetValue(request.Path.Value ?? "", out var route))
        {
            context.Response.Redirect(request.PathBase + route + request.QueryString);
            return Task.CompletedTask;
        }
        return next(context);
    });
}
