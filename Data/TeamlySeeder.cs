using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Data;

public static class TeamlySeeder
{
    public const string DemoPassword = "TeamlyLocal!2026";

    private static readonly (string Name, string Slug, string Description)[] Services =
    [
        ("Photography", "photography", "Event, portrait, and wedding photography."),
        ("Videography", "videography", "Event films and highlight videos."),
        ("Event Staff", "event-staff", "Professional event staff and crew."),
        ("Event Planners", "event-planners", "Planning and coordination for events."),
        ("Favors & Gifts", "favors-gifts", "Guest favors, gifts, and custom keepsakes."),
        ("Decoration", "decoration", "Event styling, decor, and installations."),
        ("Catering", "catering", "Food and beverage service for events."),
        ("Music & DJ", "music-dj", "DJs, musicians, and event audio."),
        ("Video Editing", "video-editing", "Post-production and video editing."),
        ("Venues & Halls", "venues-halls", "Event spaces and reception halls."),
        ("Special Effects", "special-effects", "Lighting and special event effects.")
    ];

    public static async Task SeedAsync(IServiceProvider services, ILogger logger, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeamlyDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await db.Database.CanConnectAsync(cancellationToken))
            throw new InvalidOperationException("TEAMLYDB is not reachable. Apply migrations and configure the database connection before starting Development.");
        foreach (var role in new[] { "Client", "IndividualProvider", "CompanyProvider", "CompanyEmployee", "Admin" })
        {
            if (!await roleManager.RoleExistsAsync(role))
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)), $"create role {role}");
        }

        foreach (var service in Services)
        {
            if (!await db.ServiceCategories.AnyAsync(x => x.Slug == service.Slug, cancellationToken))
                db.ServiceCategories.Add(new ServiceCategory { Name = service.Name, Slug = service.Slug, Description = service.Description });
        }
        await db.SaveChangesAsync(cancellationToken);

        var client = await GetOrCreateUser(users, "client.demo@teamly.local", "Demo Client", "Client");
        var individual = await GetOrCreateUser(users, "provider.demo@teamly.local", "Lina Haddad Photography", "IndividualProvider");
        var company = await GetOrCreateUser(users, "company.demo@teamly.local", "Olive & Oak Events", "CompanyProvider");
        var employee = await GetOrCreateUser(users, "employee.demo@teamly.local", "Sami Nasser", "CompanyEmployee");
        _ = await GetOrCreateUser(users, "admin.demo@teamly.local", "TEAMLY Development Admin", "Admin");

        if (!await db.ClientProfiles.AnyAsync(x => x.UserId == client.Id, cancellationToken))
            db.ClientProfiles.Add(new ClientProfile { UserId = client.Id, Location = "Amman, Jordan" });

        var photoService = await db.ServiceCategories.SingleAsync(x => x.Slug == "photography", cancellationToken);
        var decorService = await db.ServiceCategories.SingleAsync(x => x.Slug == "decoration", cancellationToken);
        var cateringService = await db.ServiceCategories.SingleAsync(x => x.Slug == "catering", cancellationToken);

        var photographer = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == individual.Id, cancellationToken);
        if (photographer is null)
        {
            photographer = new ProviderProfile
            {
                UserId = individual.Id, DisplayBusinessName = "Lina Haddad Photography", ProviderType = "Individual",
                ServiceCategory = photoService.Name, Category = photoService, Location = "Amman, Jordan",
                Description = "Warm, candid photography for weddings and family celebrations.", StartingPrice = 180m
            };
            db.ProviderProfiles.Add(photographer);
            await db.SaveChangesAsync(cancellationToken);
        }

        var companyProfile = await db.ProviderProfiles.SingleOrDefaultAsync(x => x.UserId == company.Id, cancellationToken);
        if (companyProfile is null)
        {
            companyProfile = new ProviderProfile
            {
                UserId = company.Id, DisplayBusinessName = "Olive & Oak Events", ProviderType = "Company",
                ServiceCategory = $"{decorService.Name}, {cateringService.Name}", Category = decorService,
                Location = "Amman, Jordan", Description = "A local event company for thoughtful styling and hospitality.", StartingPrice = 350m
            };
            db.ProviderProfiles.Add(companyProfile);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.CompanyEmployees.AnyAsync(x => x.UserId == employee.Id, cancellationToken))
            db.CompanyEmployees.Add(new CompanyEmployee { UserId = employee.Id, Name = employee.DisplayName, Email = employee.Email!, CompanyProviderProfileId = companyProfile.Id, Position = "Event Coordinator" });

        if (!await db.PortfolioItems.AnyAsync(x => x.ProviderProfileId == photographer.Id, cancellationToken))
        {
            db.PortfolioItems.AddRange(
                new PortfolioItem { ProviderProfileId = photographer.Id, Title = "Garden Ceremony", Description = "Natural light wedding story in Amman.", AssetUrl = "/img/photo1.jpeg", SortOrder = 1 },
                new PortfolioItem { ProviderProfileId = photographer.Id, Title = "Family Celebration", Description = "Candid moments from a family celebration.", AssetUrl = "/img/photography2.jpeg", SortOrder = 2 });
        }

        var activeProject = await db.Projects.SingleOrDefaultAsync(x => x.ClientUserId == client.Id && x.Name == "Garden Wedding Celebration", cancellationToken);
        if (activeProject is null)
        {
            activeProject = new Project
            {
                ClientUserId = client.Id, Name = "Garden Wedding Celebration",
                Description = "Outdoor ceremony and reception photography with family portraits.", Location = "Amman, Jordan",
                ServiceCategory = photoService.Name, Category = photoService, Budget = 900m,
                EventDate = DateTime.UtcNow.Date.AddDays(90), Status = ProjectStatus.Open
            };
            db.Projects.Add(activeProject);
        }

        var completedProject = await db.Projects.SingleOrDefaultAsync(x => x.ClientUserId == client.Id && x.Name == "Engagement Dinner Photography", cancellationToken);
        if (completedProject is null)
        {
            completedProject = new Project
            {
                ClientUserId = client.Id, Name = "Engagement Dinner Photography",
                Description = "Intimate family dinner coverage and edited gallery.", Location = "Amman, Jordan",
                ServiceCategory = photoService.Name, Category = photoService, Budget = 500m,
                EventDate = DateTime.UtcNow.Date.AddDays(-30), Status = ProjectStatus.Completed
            };
            db.Projects.Add(completedProject);
        }
        await db.SaveChangesAsync(cancellationToken);

        var pendingRequest = await db.ProjectRequests.SingleOrDefaultAsync(x => x.ProjectId == activeProject.Id && x.ProviderProfileId == photographer.Id, cancellationToken);
        if (pendingRequest is null)
        {
            pendingRequest = new ProjectRequest { ProjectId = activeProject.Id, ProviderProfileId = photographer.Id, Message = "We would love to discuss availability for our garden wedding." };
            db.ProjectRequests.Add(pendingRequest);
            await db.SaveChangesAsync(cancellationToken);
            db.RequestStatusHistory.Add(new RequestStatusHistory { ProjectRequestId = pendingRequest.Id, NewStatus = RequestStatus.Pending, Note = "Initial client request." });
        }

        var acceptedRequest = await db.ProjectRequests.SingleOrDefaultAsync(x => x.ProjectId == completedProject.Id && x.ProviderProfileId == photographer.Id, cancellationToken);
        if (acceptedRequest is null)
        {
            acceptedRequest = new ProjectRequest
            {
                ProjectId = completedProject.Id, ProviderProfileId = photographer.Id,
                Message = "Thank you for capturing our engagement dinner.", Status = RequestStatus.Accepted,
                CreatedAt = DateTime.UtcNow.AddDays(-45), RespondedAt = DateTime.UtcNow.AddDays(-44)
            };
            db.ProjectRequests.Add(acceptedRequest);
            await db.SaveChangesAsync(cancellationToken);
            db.RequestStatusHistory.Add(new RequestStatusHistory { ProjectRequestId = acceptedRequest.Id, NewStatus = RequestStatus.Accepted, Note = "Seeded completed project." });
        }

        if (!await db.Conversations.AnyAsync(x => x.ProjectId == completedProject.Id, cancellationToken))
        {
            var conversation = new Conversation
            {
                ProjectId = completedProject.Id,
                Participants = [new ConversationParticipant { UserId = client.Id }, new ConversationParticipant { UserId = individual.Id }]
            };
            db.Conversations.Add(conversation);
            await db.SaveChangesAsync(cancellationToken);
            db.Messages.AddRange(
                new Message { ConversationId = conversation.Id, SenderUserId = client.Id, Body = "We are excited to work with you.", SentAt = DateTime.UtcNow.AddDays(-44) },
                new Message { ConversationId = conversation.Id, SenderUserId = individual.Id, Body = "Thank you. I will share the gallery details shortly.", SentAt = DateTime.UtcNow.AddDays(-44).AddMinutes(20) });
        }

        if (!await db.Reviews.AnyAsync(x => x.ProjectId == completedProject.Id && x.ProviderProfileId == photographer.Id, cancellationToken))
            db.Reviews.Add(new Review { ProjectId = completedProject.Id, ProviderProfileId = photographer.Id, ReviewerUserId = client.Id, Rating = 5, Comment = "Beautiful candid photos and a smooth, professional experience." });

        if (!await db.Notifications.AnyAsync(x => x.UserId == individual.Id && x.Kind == "seed-welcome", cancellationToken))
            db.Notifications.Add(new Notification { UserId = individual.Id, Kind = "seed-welcome", Title = "Welcome to TEAMLY", Body = "Your provider profile is ready to receive project requests." });
        if (!await db.Notifications.AnyAsync(x => x.UserId == client.Id && x.Kind == "seed-welcome", cancellationToken))
            db.Notifications.Add(new Notification { UserId = client.Id, Kind = "seed-welcome", Title = "Welcome to TEAMLY", Body = "Your sample projects are ready to explore." });

        if (!await db.Subscriptions.AnyAsync(x => x.ProviderProfileId == companyProfile.Id, cancellationToken))
            db.Subscriptions.Add(new ProviderSubscription { ProviderProfileId = companyProfile.Id, PlanName = "Development Trial", Price = 0m, Currency = "JOD", StartedAt = DateTime.UtcNow.Date, Status = "Trial" });

        if (!await db.Payments.AnyAsync(x => x.ProjectId == completedProject.Id, cancellationToken))
            db.Payments.Add(new PaymentRecord
            {
                ProjectId = completedProject.Id, ClientUserId = client.Id,
                Amount = completedProject.Budget ?? 0m, Currency = "JOD", Status = "Pending",
                ProviderReference = null, CreatedAt = DateTime.UtcNow.AddDays(-30)
            });

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("TEAMLY development seed complete. Existing data was preserved; seed rows are guarded by unique keys.");
    }

    private static async Task<AppUser> GetOrCreateUser(UserManager<AppUser> users, string email, string displayName, string role)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = displayName };
            EnsureSucceeded(await users.CreateAsync(user, DemoPassword), $"create demo account {email}");
        }
        if (!await users.IsInRoleAsync(user, role))
            EnsureSucceeded(await users.AddToRoleAsync(user, role), $"assign demo role {role}");
        return user;
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"Unable to {operation}: {string.Join("; ", result.Errors.Select(x => x.Description))}");
    }
}
