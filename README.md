<p align="center">
  <img src="Document/readme/hero.svg" alt="TEAMLY. A gift box opens, a butterfly flies out and writes the name in glitter. Your event. Your team. Every step." width="100%">
</p>

<h3 align="center">
  <a href="#-six-invitations-one-event">💌&nbsp;The&nbsp;event</a> &nbsp;
  <a href="#-two-signatures-then-the-van-moves">📝&nbsp;The&nbsp;promise</a> &nbsp;
  <a href="#-take-a-look-around">📷&nbsp;Screens</a> &nbsp;
  <a href="#-open-the-box">🎁&nbsp;Run&nbsp;it</a> &nbsp;
  <a href="Document/TEAMLY_Documentation.pdf?raw=true">📗&nbsp;Documentation</a> &nbsp;
  <a href="Document/TEAMLY_Presentation.pptx?raw=true">🎬&nbsp;Presentation</a> &nbsp;
  <a href="https://www.figma.com/design/UPB8zCnKtozuzGw96Fbf0i/masterpiece?node-id=197-5">🎨&nbsp;Figma&nbsp;design</a>
</h3>

<p align="center">
  <img src="https://img.shields.io/badge/.NET_10-ASP.NET_Core_MVC-2F6240?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 10 with ASP.NET Core MVC">
  <img src="https://img.shields.io/badge/SQL_Server-EF_Core-6F9B73?style=for-the-badge" alt="SQL Server with EF Core">
  <img src="https://img.shields.io/badge/AI-Ollama-C9A84C?style=for-the-badge&logo=ollama&logoColor=white" alt="Local AI with Ollama">
  <img src="https://img.shields.io/badge/العربية-English-2F6240?style=for-the-badge" alt="Arabic and English">
</p>

**TEAMLY is a website in Arabic and English for planning events in Jordan. The client builds a team of providers, and everyone follows the same event, from the first request to the last chair that goes back in the van.**

Graduation project by **Sara Sawalmeh**, Orange Coding Academy, 2026.

## 💌 Six invitations, one event

<p><img src="Document/readme/journey.svg" alt="Six invitation cards on a string of lights: plan, choose, ask, deposit, sign and celebrate. A butterfly flies from card to card." width="100%"></p>

**Rana** is planning a henna night in Irbid. She needs flowers, a cake and someone who takes good photos. She puts all of them in one project, and each provider gets a separate request with its own price, chat and status.

<sub>Rana is made up. The steps and the rules are the real ones.</sub>

Events never go exactly to plan, so TEAMLY has an answer ready:

| 🌧️ What went wrong | 🌿 What TEAMLY does |
|---|---|
| Two people want the same hour | A chosen time is held for 30 minutes |
| The provider says no | A reason is required, and Rana sees other providers for the same service |
| Nobody answers | The request ends after 48 hours |
| A detail in the agreement is wrong | Rana reports it instead of signing. The provider corrects it and signs again |
| A chair comes back broken | The fee was agreed before the event. Rana accepts it by signing, or TEAMLY decides |
| The provider raises prices later | The booking keeps its own copy of the terms |

## 📝 Two signatures, then the van moves

<p><img src="Document/readme/signatures.svg" alt="Three records, each with two signatures: before the trip, on delivery and on return. The provider signs first, then the client, and only then the van moves." width="100%"></p>

The deposit comes first. After that, every important moment has a record with **two signatures**. The provider writes what happened and signs. The client reads it, checks the photos and signs too. Until both names are there, the next button does not appear.

<p><img src="Document/readme/money.svg" alt="Example: a 200 JOD service. The client pays 70 JOD now, a 40 JOD deposit and a 30 JOD TEAMLY fee, and 160 JOD at delivery or completion." width="100%"></p>

Each provider sets the price and the deposit. TEAMLY adds 15% to the first payment, and the client sees every number before paying.

> [!NOTE]
> **Online payments are a test.** They run in the JoPACC/CliQ sandbox and no money moves. The card form accepts only a test card and does not save it.

## 🎀 Who is at the party

<p><img src="Document/readme/cast.svg" alt="One booking passes between four people: the client, the provider, the company and the admin." width="100%"></p>

| Who | What they do here |
|---|---|
| **Client** | Plans with AI or alone, compares providers, chats, signs, pays, tracks the delivery and leaves a review |
| **Provider** | Keeps a profile, prices and a calendar, answers requests and carries out bookings |
| **Company** | Does the same with a team. Every assigned employee approves before the company accepts |
| **Admin** | Approves new providers, follows payments and settles reports and disputes |

Clients pay nothing to join. Providers choose a monthly plan:

| Plan | Individual | Company | Accepted requests a month | In search |
|---|---|---|---|---|
| 🌱 **Free** | 0 JOD | 0 JOD | 1 | Standard position |
| 🌿 **Professional** | 7.08 JOD | 14.17 JOD | 10 | Above Free, highlighted card |
| 🌳 **Business** | 10.63 JOD | 21.26 JOD | No limit | First, Featured badge and performance insights |

<p align="center"><img src="Document/images/divider.webp" alt="" width="100%"></p>

## 📷 Take a look around

<p><img src="Document/readme/screens.svg" alt="Real screens of TEAMLY, one after another: find your team, follow requests, sign agreements, track delivery, the provider dashboard and the admin dashboard." width="100%"></p>

The screens started as drawings: **[🎨 see the design in Figma](https://www.figma.com/design/UPB8zCnKtozuzGw96Fbf0i/masterpiece?node-id=197-5)**.

<p align="center"><sub>Real screens with test data.</sub></p>

Clients never have to guess. Every delivery says what happens now, and shows a button when it is their turn.

Every page also works in Arabic, with the whole layout mirrored:

<table>
  <tr>
    <td width="50%"><img src="Document/images/screen-reviews-english.webp" alt="Reviews page in English" width="100%"></td>
    <td width="50%"><img src="Document/images/screen-reviews-arabic.webp" alt="Reviews page in Arabic, with the layout mirrored" width="100%"></td>
  </tr>
</table>

## 🎈 Say hi to Sara

<p><img src="Document/readme/sara.svg" alt="Sara, the assistant, draws a chart of requests by status and prepares a new project. It is saved only after the user presses Confirm." width="100%"></p>

Sara is the assistant with the balloons. She lives in every signed-in workspace, speaks both languages and knows only TEAMLY.

- 📊 **Answers from the database** and draws the chart. She sees only what the user may see.
- 🪄 **Prepares the work**, such as a new project. Nothing is saved until the user presses **Confirm**.
- 🙅‍♀️ **Never pays, signs or changes a password.** Those belong to people.

The AI runs on the same computer with [Ollama](https://ollama.com). Without it, Sara and the AI planner rest and everything else keeps working.

## 🤔 Guess before you click

<details>
<summary><b>Can a provider leave before the client signs?</b></summary>
<br>

No. Deposit, provider signature, client signature. Only then can the trip start.

</details>

<details>
<summary><b>Can they chat before paying?</b></summary>
<br>

A little. The client has **four free messages** in a project chat. It opens fully when the deposit of every accepted provider in the project is paid.

</details>

<details>
<summary><b>Can two providers in one project see each other's price?</b></summary>
<br>

No. Each one sees only their own request, price and status.

</details>

<details>
<summary><b>What happens if the client disagrees with a damage fee?</b></summary>
<br>

They report the problem instead of signing. The case goes to a TEAMLY admin, who sees the photos from both trips and decides.

</details>

<p align="center"><img src="Document/images/divider.webp" alt="" width="100%"></p>

## 🧵 Behind the ribbon

<p><img src="Document/readme/parts.svg" alt="How TEAMLY is built: a browser talks to an ASP.NET Core MVC application, which uses SQL Server, Ollama for local AI, Gmail for email and the JoPACC sandbox for test payments." width="100%"></p>

| Folder | What is inside |
|---|---|
| 🚪 [Areas](Areas/) and [Controllers](Controllers/) | Pages and requests for clients, providers, companies and admins |
| ⚙️ [Services](Services/) | The rules: requests, bookings, signatures, plans, email and Sara |
| 🗃️ [Data](Data/) and [Migrations](Migrations/) | 47 tables, created Code First |
| 🪟 [Views](Views/) | Public pages, booking pages and shared parts |
| 🎨 [wwwroot](wwwroot/) | Styles, scripts, pictures and the Arabic translation |
| 📚 [Document](Document/) | The documentation, the presentation and the drawings on this page |

Built with C# on .NET 10, ASP.NET Core Identity, Entity Framework Core, Razor, JavaScript and CSS. [ARCHITECTURE.md](ARCHITECTURE.md) explains how the parts fit together.

<details>
<summary><b>🗝️ Good files to open first</b></summary>
<br>

- `Services/Fulfillment.cs`: every booking stage, signature, payment and return
- `Services/Projects/ProjectWorkflowService.cs`: sending, answering and expiring requests
- `Areas/Client/Views/DeliveryTracking/Index.cshtml`: every delivery, and what happens now
- `Services/ProviderPlans.cs`: plan prices and limits
- `Services/AssistantTools.cs`: what Sara can read and prepare for each role
- `Services/Accounts.cs`: sign-in, registration, email codes and password reset
- `wwwroot/js/language.js` and `wwwroot/js/ar.json`: translation and text direction

The live pages are the Razor views. Old `.html` addresses redirect to them through `Services/LegacyPages.cs`.

</details>

## 🎁 Open the box

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and SQL Server on the local machine. Commands are PowerShell.

```powershell
git clone https://github.com/sarasawalmeh30-debug/Final_Teamly1.git
cd Final_Teamly1
dotnet run --project TEAMLY.Mvc.csproj --launch-profile https
```

Then open <https://localhost:7267>. In Development, the first run creates the database and applies the migrations. In Visual Studio, open `TEAMLY-MVC.sln` and run the `https` profile.

<details>
<summary><b>🌼 Add demo accounts</b></summary>
<br>

Turn seeding on for one run:

```powershell
$env:SeedDemoData = "true"
dotnet run --project TEAMLY.Mvc.csproj --launch-profile https
Remove-Item Env:SeedDemoData
```

The accounts are in `Data/TeamlySeeder.cs`. Use them only on a local database.

</details>

<details>
<summary><b>🎈 Wake up Sara (optional)</b></summary>
<br>

Install [Ollama](https://ollama.com), then download the model and keep Ollama running:

```powershell
ollama pull gemma4:12b
```

</details>

<details>
<summary><b>🔑 Settings</b></summary>
<br>

| Setting | What it controls |
|---|---|
| `ConnectionStrings:Teamly` | The SQL Server connection |
| `AccountEmail:From`, `AccountEmail:AppPassword` | The Gmail sender. New clients confirm their email with a code, so sign-up needs it |
| `AccountEmail:PublicBaseUrl` | The address used in email links |
| `Ollama:BaseUrl`, `Ollama:Model` | The local AI |
| `JoPacc:BaseUrl`, `JoPacc:InitiationPath` | The payment sandbox |

Keep the email password in user secrets, never in the code:

```powershell
dotnet user-secrets set "AccountEmail:AppPassword" "<app-password>" --project TEAMLY.Mvc.csproj
```

</details>

<details>
<summary><b>🧪 Change the database or run the checks</b></summary>
<br>

After changing an entity (needs the `dotnet-ef` tool):

```powershell
dotnet ef migrations add <MigrationName> --project TEAMLY.Mvc.csproj
dotnet ef database update --project TEAMLY.Mvc.csproj
```

`./tools/WorkflowChecks.ps1` runs the main booking flows on a temporary LocalDB database and deletes it afterwards. It does not touch `TEAMLYDB`.

</details>

## 🌙 Not yet

TEAMLY runs on a local computer and has no public address. Checkout works only in the Development environment, with test payments. Uploaded files stay on disk under `wwwroot/uploads` and are not in this repository.

<p align="center"><img src="Document/images/divider.webp" alt="" width="100%"></p>

<p align="center">💌 ➜ 💳 ➜ ✍️ ➜ 🚐 ➜ 🎉<br><sub><b>TEAMLY</b> · Designed and developed by Sara Sawalmeh</sub></p>
