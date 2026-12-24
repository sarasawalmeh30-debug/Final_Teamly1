# TEAMLY MVC structure

The project follows the role-oriented MVC organization used by the Cosmetics Management System.

```text
Areas/
  Admin/         Admin page controllers, API, views, and view models
  Client/        Client pages, shared chat/project API, and view models
  Provider/      Provider pages, profile, requests, and view models
  Company/       Company-only team pages and view models
Controllers/     Public Home, Contact, and Identity endpoints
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

Each migrated page has its own Area controller and a matching `Index.cshtml` (or named Account action view). The Razor views preserve existing HTML, JavaScript, and CSS by using a base URL for the original static assets. The main navigation and role sidebars open the Area routes.

## Code First database workflow

`Data/Entities/Entities.cs` and `Data/TeamlyDbContext.cs` define the database model. EF Core migrations in `Migrations/` record schema changes. Moving code into folders did not change the schema, so no migration was created.

For a future schema change, update the entity/context code, create a migration with `dotnet ef migrations add <Name> --project TEAMLY.Mvc.csproj`, then apply it with `dotnet ef database update --project TEAMLY.Mvc.csproj`. Development startup applies existing migrations automatically. Seed data runs only when `SeedDemoData` is enabled. The copied connection string points to `TEAMLYDB`.

The original HTML files remain in `wwwroot` as a fallback and as the current source of the Razor page markup. They can be removed after the Razor versions are fully verified.
