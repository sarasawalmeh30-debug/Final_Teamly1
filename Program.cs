using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

var builder = WebApplication.CreateBuilder(args);
var draftKeys = new HashSet<string>(StringComparer.Ordinal)
{
    "project", "provider-selection", "provider-bookings", "registration", "tracking-return", "last-workspace-page", "admin-followed-projects"
};
builder.Services.AddDbContext<TeamlyDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Teamly")));
builder.Services.AddIdentityApiEndpoints<AppUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<TeamlyDbContext>();
builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.User.RequireUniqueEmail = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
});
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "TEAMLY.Identity";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.IsEssential = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
});
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.Name = "TEAMLY.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "TEAMLY.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddAuthorization();
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
builder.Services.AddHttpClient("ollama", client =>
{
    client.Timeout = TimeSpan.FromMinutes(3);
});
builder.Services.AddHttpClient<JoPaccSandbox>(client =>
{
    if (builder.Environment.IsDevelopment())
        client.BaseAddress = new Uri(builder.Configuration["JoPacc:BaseUrl"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<WorkflowNotices>();
builder.Services.AddScoped<ProjectWorkflowService>();
builder.Services.AddScoped<AssistantTools>();
builder.Services.AddSingleton<FirstLoginCodes>();
builder.Services.AddScoped<TeamlyEmailSender>();
builder.Services.AddHostedService<RequestExpiryWorker>();
builder.Services.AddProblemDetails();

var app = builder.Build();
app.UseExceptionHandler();
// Opening a protected page signed out leads to sign-in and back. Unknown or restricted pages explain themselves.
app.UseStatusCodePages(async context =>
{
    var (request, response) = (context.HttpContext.Request, context.HttpContext.Response);
    if (!HttpMethods.IsGet(request.Method) || request.Path.StartsWithSegments("/api")
        || !request.Headers.Accept.ToString().Contains("text/html")) return;
    if (response.StatusCode == StatusCodes.Status401Unauthorized)
        response.Redirect("/Client/Account/Login?returnTo=" + Uri.EscapeDataString(request.Path + request.QueryString));
    else if (response.StatusCode is StatusCodes.Status403Forbidden or StatusCodes.Status404NotFound)
    {
        response.ContentType = "text/html; charset=utf-8";
        await response.SendFileAsync(app.Environment.WebRootFileProvider.GetFileInfo("page-unavailable.html"));
    }
});
app.UseLegacyPageRedirects();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PrivateUploads(app.Environment.WebRootFileProvider, app.Environment.WebRootPath),
    OnPrepareResponse = context =>
    {
        if (app.Environment.IsDevelopment())
        {
            context.Context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            context.Context.Response.Headers.Pragma = "no-cache";
            context.Context.Response.Headers.Expires = "0";
        }
    }
});
app.UseSession();
// Anti-forgery tokens belong to the signed-in user, so identify the user before validating them.
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var unsafeMethod = HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method)
        || HttpMethods.IsPatch(context.Request.Method) || HttpMethods.IsDelete(context.Request.Method);
    var jsonAuthRequest = HttpMethods.IsPost(context.Request.Method)
        && (context.Request.Path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.Equals("/api/auth/register", StringComparison.OrdinalIgnoreCase))
        && context.Request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true;
    var origin = context.Request.Headers.Origin.ToString();
    var sameOrigin = string.IsNullOrEmpty(origin)
        || string.Equals(origin.TrimEnd('/'), $"{context.Request.Scheme}://{context.Request.Host}", StringComparison.OrdinalIgnoreCase);
    var fetchSite = context.Request.Headers["Sec-Fetch-Site"].ToString();
    var safeJsonAuth = jsonAuthRequest && sameOrigin && !string.Equals(fetchSite, "cross-site", StringComparison.OrdinalIgnoreCase);
    var browserApiContentType = context.Request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true
        || context.Request.ContentType?.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase) == true;
    var sameOriginBrowserFetch = browserApiContentType && sameOrigin
        && string.Equals(fetchSite, "same-origin", StringComparison.OrdinalIgnoreCase);
    if (unsafeMethod && context.Request.Path.StartsWithSegments("/api") && !safeJsonAuth && !sameOriginBrowserFetch)
    {
        try
        {
            await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new { error = "The anti-forgery token is missing or invalid. Reload the page and retry." });
            return;
        }
    }
    await next();
});
app.Use(async (context, next) =>
{
    var user = context.User;
    var path = context.Request.Path;
    if ((user.IsInRole("IndividualProvider") || user.IsInRole("CompanyProvider")) &&
        !path.StartsWithSegments("/api/auth") && !path.StartsWithSegments("/api/security") &&
        !path.StartsWithSegments("/Client/Settings") &&
        !path.StartsWithSegments("/Provider/Terms") && !path.StartsWithSegments("/api/terms") &&
        !path.Equals("/api/providers/me/portfolio/upload", StringComparison.OrdinalIgnoreCase) &&
        (path.StartsWithSegments("/api") || path.StartsWithSegments("/Provider") ||
         path.StartsWithSegments("/Bookings") || path.StartsWithSegments("/Client") || path.StartsWithSegments("/Company")))
    {
        var db = context.RequestServices.GetRequiredService<TeamlyDbContext>();
        var id = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!await db.ProviderProfiles.AnyAsync(p => p.UserId == id && p.IsActive && p.ApprovalStatus == "Approved"))
        {
            if (path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = 403;
                await context.Response.WriteAsJsonAsync(new { error = "Provider approval is required." });
            }
            else context.Response.Redirect("/Provider/Terms/Index");
            return;
        }
    }
    await next();
});
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "TEAMLY" }));
app.MapGet("/api/security/csrf", (HttpContext context, IAntiforgery antiforgery) =>
{
    var tokens = antiforgery.GetAndStoreTokens(context);
    context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
    context.Response.Headers.Pragma = "no-cache";
    return Results.Ok(new { requestToken = tokens.RequestToken });
}).AllowAnonymous();
app.MapGet("/api/session/drafts/{key}", (string key, HttpContext context) =>
{
    if (!draftKeys.Contains(key)) return Results.NotFound();
    var value = context.Session.GetString($"draft:{key}");
    return value is null ? Results.NoContent() : Results.Content(value, "application/json");
});
app.MapPut("/api/session/drafts/{key}", async (string key, HttpContext context) =>
{
    if (!draftKeys.Contains(key)) return Results.NotFound();
    if (!context.Request.HasJsonContentType()) return Results.StatusCode(415);
    using var reader = new StreamReader(context.Request.Body);
    var buffer = new char[64_001];
    var length = await reader.ReadBlockAsync(buffer.AsMemory(), context.RequestAborted);
    if (length == buffer.Length) return Results.BadRequest(new { error = "Draft is too large." });
    var json = new string(buffer, 0, length).Trim();
    // Earlier workspace pages sent the return path without JSON quotes.
    if (key == "last-workspace-page" && json.StartsWith('/'))
        json = JsonSerializer.Serialize(json);
    try
    {
        using var document = JsonDocument.Parse(json);
        if (key == "last-workspace-page")
        {
            var path = document.RootElement.ValueKind == JsonValueKind.String ? document.RootElement.GetString() : null;
            if (string.IsNullOrEmpty(path) || path.Length > 2000 || !path.StartsWith('/') ||
                path.StartsWith("//") || path.Contains('\\') || path.Any(char.IsControl))
                return Results.BadRequest(new { error = "Invalid workspace path." });
        }
    }
    catch (JsonException)
    {
        return Results.BadRequest(new { error = "Invalid draft JSON." });
    }
    context.Session.SetString($"draft:{key}", json);
    await context.Session.CommitAsync();
    return Results.NoContent();
});
app.MapDelete("/api/session/drafts/{key}", async (string key, HttpContext context) =>
{
    if (!draftKeys.Contains(key)) return Results.NotFound();
    context.Session.Remove($"draft:{key}");
    await context.Session.CommitAsync();
    return Results.NoContent();
});
app.MapControllerRoute(name: "areas", pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

if (app.Environment.IsDevelopment())
{
    await using var migrationScope = app.Services.CreateAsyncScope();
    var db = migrationScope.ServiceProvider.GetRequiredService<TeamlyDbContext>();
    await db.Database.MigrateAsync();
    if (app.Configuration.GetValue<bool>("SeedDemoData")) await TeamlySeeder.SeedAsync(app.Services, app.Logger);
}

app.Run();

