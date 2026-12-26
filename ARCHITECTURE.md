# TEAMLY MVC structure

The project follows the role-oriented MVC organization used by the Cosmetics Management System.

```text
Areas/
  Admin/         Controllers read the database, pass view models (Areas/Admin/Models) to Razor views, and save posted forms
  Client/        Controllers read the database, pass view models (Areas/Client/Models) to Razor views, and save posted forms.
                 Sign-in, registration and the project chat work the same way
  Provider/      Controllers read the database, pass view models (Areas/Provider/Models) to Razor views, and save posted forms.
                 Registration is one form with its portfolio files
  Company/       Company team and the employee review page, built the same way (Areas/Company/Models)
Controllers/     Home, bookings, the workspace assistant and the JoPACC test payment API
Views/           Public Home and shared layouts
Data/Entities/   Code First entity classes
Data/            TeamlyDbContext and seed initialization
Migrations/      EF Core Code First migrations
Services/
  Email/
  Projects/
  Requests/
wwwroot/         Existing CSS, JavaScript, images, and pages during migration
```

The JoPACC test payment in `JoPaccController` is the only feature with an API controller. Sara and the AI Chat page use ordinary MVC controllers with `[Authorize]` and `[ValidateAntiForgeryToken]`. Their actions return data because the chat answers without reloading the page.

Each migrated page has its own Area controller and a matching `Index.cshtml` (or named Account action view). The Razor views preserve existing HTML, JavaScript, and CSS by using a base URL for the original static assets. The main navigation and role sidebars open the Area routes.

## Code First database workflow

`Data/Entities/Entities.cs` and `Data/TeamlyDbContext.cs` define the database model. EF Core migrations in `Migrations/` record schema changes. Providers that a client or guest picks before sending a request are stored in `TeamSelections`, and the project name in `TeamDrafts`. A provider's work experience is stored in `ProviderExperiences`, and the chat with Sara in `AssistantMessages`.

For a future schema change, update the entity/context code, create a migration with `dotnet ef migrations add <Name> --project TEAMLY.Mvc.csproj`, then apply it with `dotnet ef database update --project TEAMLY.Mvc.csproj`. Development startup applies existing migrations automatically. Seed data runs only when `SeedDemoData` is enabled. The copied connection string points to `TEAMLYDB`.

The original HTML files remain in `wwwroot` as a fallback and as the current source of the Razor page markup. They can be removed after the Razor versions are fully verified.
