# Browser storage policy

Application code under `wwwroot` must not use `localStorage` or `sessionStorage` for account or business data. Registration, profiles, project records, provider records, notifications, subscriptions, payment records, and admin edits use the authenticated API and SQL Server.

## Storage locations

| Data | Storage | Access path |
|---|---|---|
| User accounts, roles, profiles and provider contact details | SQL Server via ASP.NET Core Identity and EF Core | `/api/auth/*`, `/api/clients/me`, `/api/providers/me`, and admin APIs |
| Projects, provider requests, reservations, messages, notifications, payments, subscriptions and portfolio media | SQL Server | Feature APIs under `/api/*` |
| Authentication | HttpOnly ASP.NET Core Identity cookie | Same-origin API requests |
| Incomplete project/provider-selection workflows and current workspace return route | Server-side ASP.NET Core Session | `/api/session/drafts/*`; browser code stores no copy |
| Admin project follow state | Server-side ASP.NET Core Session | `admin-followed-projects` session draft |
| Temporary visual state while a page is open | JavaScript memory only | Cleared when the page closes |

## Verification

- Hand-written JavaScript in `wwwroot` was searched for `localStorage` and `sessionStorage`; no references remain.
- Client and provider registration use the Identity API instead of browser-created account records.
- Admin client/provider edits and notification read actions use protected APIs.
- Provider billing pages load provider type and active subscriptions from the API.
- Admin services and notification feeds no longer merge locally fabricated records into database results.
