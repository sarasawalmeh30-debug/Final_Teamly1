<p align="center">
  <img src="Document/images/teamly-header.webp" alt="TEAMLY. Plan your event, book your team and follow every step to the handover. By Sara Sawalmeh, Orange Coding Academy." width="100%">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET_10-ASP.NET_Core_MVC-355E3B?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 10 with ASP.NET Core MVC">
  <img src="https://img.shields.io/badge/SQL_Server-EF_Core-6F9B73?style=for-the-badge" alt="SQL Server with EF Core">
  <img src="https://img.shields.io/badge/AI-Ollama-C9A84C?style=for-the-badge&logo=ollama&logoColor=white" alt="Local AI with Ollama">
  <img src="https://img.shields.io/badge/Arabic-English-355E3B?style=for-the-badge" alt="Arabic and English">
</p>

<p align="center">
  <a href="#documents"><b>Documents</b></a> ·
  <a href="#who-it-is-for"><b>Users</b></a> ·
  <a href="#a-look-inside"><b>Screens</b></a> ·
  <a href="#how-a-booking-works"><b>Booking flow</b></a> ·
  <a href="#getting-started"><b>Get started</b></a> ·
  <a href="#current-limits"><b>Limits</b></a>
</p>

TEAMLY helps people in Jordan plan events, hire service providers and follow the work from the first request to the final review. A client planning a henna party in Irbid can book a photographer, a decorator and a caterer in one project. Each provider has a separate request, price and status.

Graduation project by **Sara Sawalmeh**, Orange Coding Academy.

## Documents

| | Read or download |
|---|---|
| **Project documentation** | [PDF](Document/TEAMLY_Documentation.pdf) · [Word](Document/TEAMLY_Documentation.docx) |
| **Presentation** | [PowerPoint](Document/TEAMLY_Presentation.pptx) · [Word, with speaker notes](Document/TEAMLY_Presentation.docx) |

<p align="center"><img src="Document/images/divider.webp" alt="" width="100%"></p>

## Who it is for

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="Document/images/role-client.webp" alt="" width="100%">
      <h3>Client</h3>
      Plans with the AI planner, compares providers, sends requests, chats, signs agreements, pays, tracks delivery and leaves reviews.
    </td>
    <td width="50%" valign="top">
      <img src="Document/images/role-provider.webp" alt="" width="100%">
      <h3>Provider</h3>
      Manages a profile, portfolio, service terms, calendar and plan. Answers requests and carries out bookings.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="Document/images/role-company.webp" alt="" width="100%">
      <h3>Company</h3>
      Does everything a provider does, manages employees, assigns them to requests and collects their approval.
    </td>
    <td width="50%" valign="top">
      <img src="Document/images/role-admin.webp" alt="" width="100%">
      <h3>Admin</h3>
      Reviews provider applications, manages users and services, follows payments and handles reports and disputes.
    </td>
  </tr>
</table>

<p align="center"><img src="Document/images/divider.webp" alt="" width="100%"></p>

## A look inside

### Find a team

<img src="Document/images/screen-marketplace.webp" alt="Find Your Team page with filters, provider cards and the selected team" width="100%">

### Ask Sara

Sara is the assistant in every signed-in workspace. She answers only about TEAMLY, reads only what the user may see and draws charts from the database. She prepares an action, and nothing is saved until the user presses **Confirm**.

<p align="center">
  <img src="Document/images/sara-chart.webp" alt="Sara shows a chart of requests by status" width="40%">
  &nbsp;&nbsp;&nbsp;
  <img src="Document/images/sara-action.webp" alt="Sara shows a Create a project card with Confirm and Not now" width="40%">
</p>

### Work in Arabic or English

<table>
  <tr>
    <td width="50%"><img src="Document/images/screen-reviews-english.webp" alt="Reviews page in English" width="100%"></td>
    <td width="50%"><img src="Document/images/screen-reviews-arabic.webp" alt="Reviews page in Arabic, with the layout mirrored" width="100%"></td>
  </tr>
</table>

### Choose a provider plan

| Plan | Individual | Company | Accepted requests a month | In search |
|---|---|---|---|---|
| **Free** | 0 JOD | 0 JOD | 1 | Standard position |
| **Professional** | 7.08 JOD | 14.17 JOD | 10 | Above Free, highlighted card |
| **Business** | 10.63 JOD | 21.26 JOD | No limit | First, Featured badge and performance insights |

<img src="Document/images/screen-plans.webp" alt="Choose Your Plan page with Free, Professional and Business" width="100%">

<p align="center"><img src="Document/images/divider.webp" alt="" width="100%"></p>

## How a booking works

```mermaid
flowchart LR
    A["Hold a time<br/>30 minutes"] --> B["Send request<br/>48 hours to answer"]
    B --> C{"Provider's<br/>answer"}
    C -- Accept --> D["Join the<br/>project chat"]
    C -- Decline or expire --> A
    D --> E["Sign and pay<br/>deposit + 15% fee"]
    E --> F["Deliver<br/>the service"]
    F --> G["Settle<br/>and review"]
    classDef dark fill:#355E3B,stroke:#355E3B,color:#ffffff
    classDef soft fill:#EAF4E8,stroke:#6F9B73,color:#26332A
    classDef gold fill:#FFF5D9,stroke:#C9A84C,color:#26332A
    class A,G dark
    class B,D,E,F soft
    class C gold
```

1. **Request.** The client holds a time slot for 30 minutes and sends the request. The provider has 48 hours to answer.
2. **Answer.** Accepting adds the provider to the project chat. A company can accept only after every assigned employee approves.
3. **Agreement and deposit.** Both sides sign. The client pays the deposit and a 15% TEAMLY fee.
4. **Work.** The steps depend on the service: service only, delivery only, or delivery and return.
5. **Completion.** The balance is settled, returned items are inspected where needed, and the client can leave a review once the project is complete.

<details>
<summary><b>Rules worth knowing</b></summary>

- A booking keeps a copy of the service terms, so later price changes do not affect it.
- The client can send four free messages in a project chat. After that, the chat continues only when the deposit is paid for every accepted provider in the project. Accepting another provider pauses it again until that deposit is paid.
- A provider must write a reason to reject a request. The client sees it in the notification and in Request Tracking.
- Cancelling a project withdraws its pending requests and frees the reserved times. A project with accepted work cannot be cancelled.
- Providers see only their own request, price and status in a shared project.
- Paid plans also come first in replacement suggestions. An ended paid plan returns to Free. Prices and limits are in `Services/ProviderPlans.cs`.
- Sara never pays, signs or changes a password. Her rules are in `Services/AssistantTools.cs`.
- Chat images open only for members of the conversation and admins.

</details>

## Built with

| Part | Technology |
|---|---|
| **Application** | ASP.NET Core MVC on .NET 10, C# and Razor |
| **Data** | SQL Server with Entity Framework Core (Code First) |
| **Accounts** | ASP.NET Core Identity with role-based access |
| **Interface** | JavaScript and CSS, with right-to-left and left-to-right layouts |
| **Services** | Ollama for local AI, MailKit for email, SkiaSharp for images |
| **Payments** | JoPACC/CliQ **sandbox**. No real money moves |

<p align="center"><img src="Document/images/divider.webp" alt="" width="100%"></p>

## Getting started

You need the .NET 10 SDK and SQL Server on the local machine. Visual Studio is optional, and [Ollama](https://ollama.com) is only for the AI features.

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

<details>
<summary><b>Turn on the AI features</b></summary>

```powershell
ollama pull gemma4:12b
```

Keep Ollama running at `http://localhost:11434`. The rest of the application works without it.

</details>

<details>
<summary><b>Add demo data</b></summary>

Seeding is off by default. To create roles, service categories and demo accounts, turn it on for one run:

```powershell
$env:SeedDemoData = "true"
dotnet run --project TEAMLY.Mvc.csproj --launch-profile https
Remove-Item Env:SeedDemoData
```

The demo accounts are defined in `Data/TeamlySeeder.cs`. Use them only on a local database.

</details>

<details>
<summary><b>Configuration</b></summary>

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

</details>

## For developers

<details>
<summary><b>Project structure</b></summary>

```text
Areas/
  Admin/  Client/  Company/  Provider/   Controllers and views for each role
  */Models/                              View models that the controllers pass to their views
Controllers/        Public pages, sign-in, bookings, payments, workspace assistant
Contracts/          The task form that is sent to an employee by email
Data/               TeamlyDbContext, entities and demo data
Database/           Database notes and SQL script
Document/           Project documentation, presentation and README images
Migrations/         EF Core migrations
Services/           Requests, bookings, plans, payments, notifications, assistant and email
Views/              Public pages, booking pages and shared layouts
tools/              Workflow checks and a return demo
wwwroot/            CSS, JavaScript, images and translations
```

Useful starting points:

- `Services/Accounts.cs`: sign-in, registration, email codes and password reset
- `Services/Projects/ProjectWorkflowService.cs`: sending, answering, cancelling and expiring requests
- `Services/Projects/ClientTeam.cs`: the providers a client or guest picks before sending, kept in the database
- `Services/ProviderWorkspace.cs`: what the provider pages show, limited to the signed-in provider
- `Services/CompanyTeam.cs`: employees, assignments, invitation emails and team approval
- `Services/PortfolioFiles.cs`: checks and stores portfolio photos and videos
- `Services/Fulfillment.cs`: booking stages, signatures, payments and returns
- `Services/ProviderPlans.cs`: plan prices, limits and renewals
- `Services/AssistantTools.cs`: what Sara can read and prepare for each role
- `wwwroot/js/teamly-client.js`: shared requests and dialogs
- `wwwroot/js/language.js` and `wwwroot/js/ar.json`: translation and text direction

The live pages are the Razor views. Old `.html` page addresses redirect to their MVC routes, listed in `Services/LegacyPages.cs`. Editing a matching HTML file under `wwwroot` does not change the live page, except `home_page/home.html`, which the home page uses. See [ARCHITECTURE.md](ARCHITECTURE.md) for more.

</details>

<details>
<summary><b>Database changes</b></summary>

After changing an entity or `TeamlyDbContext`:

```powershell
dotnet ef migrations add <MigrationName> --project TEAMLY.Mvc.csproj
dotnet ef database update --project TEAMLY.Mvc.csproj
```

These commands need the `dotnet-ef` tool.

</details>

<details>
<summary><b>Workflow checks</b></summary>

```powershell
./tools/WorkflowChecks.ps1
```

The script needs SQL Server LocalDB. It creates a temporary database, runs the main booking flows and deletes the database afterwards. It does not touch `TEAMLYDB`.

</details>

## Current limits

- **Payments are simulated.** JoPACC runs as a sandbox and no real money moves. Checkout is available only in the Development environment.
- **AI needs a local model.** The planner and Sara are unavailable when Ollama is not running.
- **Uploads are stored on disk** under `wwwroot/uploads` and are not part of the repository. Back them up separately.

<p align="center"><img src="Document/images/divider.webp" alt="" width="100%"></p>

<p align="center"><b>TEAMLY</b> · Designed and developed by Sara Sawalmeh · Orange Coding Academy, 2026</p>
