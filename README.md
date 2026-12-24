# TEAMLY

TEAMLY helps people in Jordan plan projects and events, hire service providers or build a full team, and follow the work from the first request to the final review. A client planning a henna party in Irbid, for example, can book a photographer, a decorator and a caterer in one project. Each provider has a separate request, price and status.

Graduation project by **Sara Sawalmeh**, Orange Coding Academy.

## Contents

- [Features](#features)
- [Tech stack](#tech-stack)
- [Getting started](#getting-started)
- [Configuration](#configuration)
- [Project structure](#project-structure)
- [How a booking works](#how-a-booking-works)
- [Database changes](#database-changes)
- [Workflow checks](#workflow-checks)
- [Current limits](#current-limits)

## Features

| Role | What they can do |
|---|---|
| **Client** | Plan with the AI planner, compare providers, send requests, chat, sign agreements, pay, track delivery and returns, leave reviews |
| **Provider** | Manage a profile, portfolio, service terms, calendar and subscription, answer requests, carry out bookings |
| **Company** | Everything a provider does, plus manage employees, assign them to requests and collect their approval |
| **Admin** | Review provider applications, manage users and services, follow projects and payments, handle reports and disputes |

Across the application:

- Arabic and English interface, with right-to-left and left-to-right layouts
- An AI planner for clients and Sara, a workspace assistant for every role. Both answer only about TEAMLY, draw charts from the database, and prepare actions that run after the user confirms. Rules are in `Services/AssistantTools.cs`
- Notifications in the application and by email
- Prices in JOD and booking times shown in Amman time

## Tech stack

- ASP.NET Core MVC on .NET 10, C# and Razor
- SQL Server with Entity Framework Core (Code First)
- ASP.NET Core Identity with role-based access
- Plain JavaScript and CSS
- Ollama for local AI, MailKit for email, SkiaSharp for image processing
- JoPACC/CliQ **sandbox** for test payments

## Getting started

### Requirements

- .NET 10 SDK
- SQL Server on the local machine
- Visual Studio with .NET 10 support, or the command line
- [Ollama](https://ollama.com), only for the AI features

### Run the application

1. Clone the repository.

   ```powershell
   git clone https://github.com/sarasawalmeh30-debug/Final_Teamly1.git
   cd Final_Teamly1
   ```

2. Check the `Teamly` connection string in `appsettings.json`. It uses the default local SQL Server instance and a database named `TEAMLYDB`.

3. Start the application.

   ```powershell
   dotnet run --project TEAMLY.Mvc.csproj --launch-profile https
   ```

   In Visual Studio, open `TEAMLY-MVC.sln` and run the `https` profile.

4. Open <https://localhost:7267> or <http://localhost:5065>.

In Development, startup applies any pending migrations automatically.

### Add demo data (optional)

Seeding is off by default. To create roles, service categories and demo accounts, turn it on for one run:

```powershell
$env:SeedDemoData = "true"
dotnet run --project TEAMLY.Mvc.csproj --launch-profile https
Remove-Item Env:SeedDemoData
```

The demo accounts are defined in `Data/TeamlySeeder.cs`. Use them only on a local database.

### Enable the AI features (optional)

```powershell
ollama pull gemma4:12b
```

Keep Ollama running at `http://localhost:11434`. The rest of the application works without it.

## Configuration

| Setting | Purpose |
|---|---|
| `ConnectionStrings:Teamly` | SQL Server connection |
| `Ollama:BaseUrl`, `Ollama:Model` | Local AI endpoint and model |
| `AccountEmail:From` | Sender address |
| `AccountEmail:AppPassword` | Gmail app password for the sender. **Keep it out of Git.** |
| `AccountEmail:PublicBaseUrl` | Base address used in email links |
| `JoPacc:BaseUrl`, `JoPacc:InitiationPath` | Payment sandbox |
| `SeedDemoData` | Adds demo data at startup in Development |

Store the email password with user secrets:

```powershell
dotnet user-secrets set "AccountEmail:AppPassword" "<app-password>" --project TEAMLY.Mvc.csproj
```

New client accounts confirm their address with an emailed code, so email must be configured before they can sign in.

## Project structure

```text
Areas/
  Admin/  Client/  Company/  Provider/   Controllers and views for each role
Controllers/        Public pages, sign-in, bookings, payments, workspace assistant
Contracts/          Request models for the API
Data/               TeamlyDbContext, entities and demo data
Migrations/         EF Core migrations
Services/           Requests, bookings, payments, notifications and email
Views/              Public pages, booking pages and shared layouts
Database/           Database notes and SQL script
tools/              Workflow checks and a return demo
wwwroot/            CSS, JavaScript, images, translations and uploads
```

Useful starting points:

- `Services/Projects/ProjectWorkflowService.cs`: sending, answering, cancelling and expiring requests
- `Services/Fulfillment.cs`: booking stages, signatures, payments and returns
- `wwwroot/js/teamly-client.js`: shared API calls and dialogs
- `wwwroot/js/language.js` and `wwwroot/js/ar.json`: translation and text direction

The live pages are the Razor views. Old `.html` page addresses redirect to their MVC routes, listed in `Services/LegacyPages.cs`. Editing a matching HTML file under `wwwroot` does not change the live page, except `home_page/home.html`, which the home page uses. See [ARCHITECTURE.md](ARCHITECTURE.md) for more.

## How a booking works

1. **Request.** The client holds a time slot for 30 minutes and sends the request. The provider has 48 hours to answer.
2. **Answer.** Accepting adds the provider to the project chat. A company can accept only after every assigned employee approves.
3. **Agreement and deposit.** Both sides sign. The client pays the deposit and a 15% TEAMLY fee.
4. **Work.** The steps depend on the service: service only, delivery only, or delivery and return.
5. **Completion.** The balance is settled, returned items are inspected where needed, and the client can leave a review once the project is complete.

Rules worth knowing:

- A booking keeps a copy of the service terms, so later price changes do not affect it.
- The client can send four free messages in a project chat. After that, the chat continues only when the deposit is paid for every accepted provider in the project. Accepting another provider pauses it again until that deposit is paid.
- Cancelling a project withdraws its pending requests and frees the reserved times. A project with accepted work cannot be cancelled.
- Providers see only their own request, price and status in a shared project.
- Provider plans limit how many requests a provider can accept each month: 1 on Free, 10 on Professional, no limit on Business. Paid plans also appear first in search and replacement suggestions. An ended paid plan returns to Free. Prices and limits are in `Services/ProviderPlans.cs`.
- Chat images open only for members of the conversation and admins.

## Database changes

After changing an entity or `TeamlyDbContext`:

```powershell
dotnet ef migrations add <MigrationName> --project TEAMLY.Mvc.csproj
dotnet ef database update --project TEAMLY.Mvc.csproj
```

These commands need the `dotnet-ef` tool.

## Workflow checks

```powershell
./tools/WorkflowChecks.ps1
```

The script needs SQL Server LocalDB. It creates a temporary database, runs the main booking flows and deletes the database afterwards. It does not touch `TEAMLYDB`.

## Current limits

- **Payments are simulated.** JoPACC runs as a sandbox and no real money moves. Checkout is available only in the Development environment.
- **AI needs a local model.** The planner and assistant are unavailable when Ollama is not running.
- **Uploads are stored on disk** under `wwwroot/uploads` and are not part of the repository. Back them up separately.
