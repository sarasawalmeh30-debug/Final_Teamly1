# TEAMLY MVC

This is a separate ASP.NET Core MVC migration workspace created from `TEAMLY-VisualStudio`. The original project was not edited.

## Current migration state

- Page controllers and Razor views are organized into four Areas: Admin, Provider, Company, and Client. Public Home/About pages remain under root `Controllers` and `Views`.
- Role pages now have MVC routes and matching views. Existing CSS and JavaScript are preserved and loaded from `wwwroot`.
- API controllers are grouped with their area while retaining their existing `/api/...` routes.
- EF Core Code First entities are under `Data/Entities`, with `TeamlyDbContext` under `Data` and schema history under `Migrations`.
- Existing HTML files remain in `wwwroot` as compatibility fallbacks and as the source markup for the Razor views while migration continues.
- Development launch URLs are `https://localhost:7267` and `http://localhost:5065`, separate from the original project's ports.

## Open and run

Open `TEAMLY-MVC.sln` in Visual Studio, set `TEAMLY.Mvc` as the startup project, then run with the `https` profile.

The copied development configuration points to the existing `TEAMLYDB` connection string. Development startup applies existing EF migrations and runs the idempotent seeder. No migration was added for this folder/page reorganization because the data schema did not change.

## Code First changes

After changing an entity or `TeamlyDbContext`, create and apply a migration from this directory:

```powershell
dotnet ef migrations add <MigrationName> --project TEAMLY.Mvc.csproj
dotnet ef database update --project TEAMLY.Mvc.csproj
```

See [ARCHITECTURE.md](ARCHITECTURE.md) for the folder map and page-area assignments.
