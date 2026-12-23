# API notes

Cookie-authenticated API. JSON login/register are same-origin only and checked with Origin and Fetch Metadata. Other browser JSON writes are accepted only with same-origin Fetch Metadata; requests without those browser headers require the `X-CSRF-TOKEN` antiforgery header from `GET /api/security/csrf`. Explicit cross-origin writes are rejected.

| Method and path | Access | Behavior |
|---|---|---|
| POST `/api/auth/register`, `/api/auth/login`, `/api/auth/logout`, `/api/auth/change-password`; GET `/api/auth/me` | Public/authenticated as appropriate | Identity lifecycle and current user. Public registration cannot assign Admin or CompanyEmployee. |
| GET `/api/security/csrf` | Public | Issues a no-cache antiforgery request token. |
| GET/PUT/DELETE `/api/session/drafts/{key}` | Signed in | Temporary server Session drafts for whitelisted workflow keys; 20-minute idle timeout. |
| GET `/api/services` | Public | Active service categories from SQL Server. |
| GET `/api/providers?service=&location=&search=`, GET `/api/providers/{id}` | Public | Active provider directory/profile, rating, review count and published media. |
| GET/PUT `/api/providers/me`; POST `/api/providers/me/portfolio/upload`; POST/DELETE `/api/providers/me/portfolio` | Provider roles | Read/update own profile and manage own portfolio. Uploads allow bounded image/video types. |
| GET `/api/providers/{id}/portfolio`, GET `/api/providers/{id}/availability?from=&to=`, POST `/api/providers/{id}/reservations`, GET `/api/providers/{id}/reviews`, POST `/api/reviews` | Public read/client write | Published provider media and reviews; review creation requires a completed owned project and accepted provider. |
| GET/POST `/api/projects`; PUT/DELETE `/api/projects/{id}` | Signed in/client write | Role-filtered project list and owned client project CRUD (delete marks cancelled). |
| POST `/api/requests`; GET `/api/requests`, `/api/requests/inbox`; POST `/api/requests/{id}/decision` | Client/provider | Scheduled requests require a live slot reservation. Provider inbox includes the 48-hour deadline; decisions update status history and notifications. Rejected/expired slots are released. |
| GET `/api/projects/{id}/tracking`; GET `/api/projects/{projectId}/requests/{requestId}/recommendations` | Project participant/client | Authorized project request tracking; database-ranked alternatives after rejection/expiry. Ranking is heuristic, not a connected AI model. |
| GET `/api/projects/{id}/meeting` | Conversation participant | Gets/creates the stable project meeting room name for the existing Jitsi video page. |
| GET `/api/notifications`; POST `/api/notifications/{id}/read`, `/api/notifications/read-all` | Signed in | Own notifications and read state. |
| GET `/api/conversations`; GET/POST `/api/conversations/{id}/messages` | Conversation participant | Persistent conversation and text messages with participant checks. |
| GET/POST/PUT/DELETE `/api/ai/conversations...` | Signed in/owner | Persistent AI conversation metadata/messages. Assistant content is scripted; no AI provider is connected. |
| GET/POST/DELETE `/api/company/me/employees` | Company provider/admin as applicable | Company membership, scoped to the caller's company. |
| POST `/api/payments/demo`; GET `/api/payments`, `/api/subscriptions` | Client/provider/admin as applicable | Demo payment record for an owned project with an accepted provider; no external charge. Owner-scoped payment/subscription reads. |
| GET `/api/admin/summary`, `/api/admin/dashboard` | Admin | Database-derived counts, dashboard records, conversations, messages and notifications. |

DTO validation and server-side ownership checks apply. This list describes backend endpoints; separate legacy pages may still need frontend migration.

## Controller ownership

- AuthController: Identity registration, sign-in/out, current user and password change.
- ProjectsController: client profiles, projects, requests, tracking, alternatives and meeting room authorization.
- ProvidersController: categories, provider directory/profile, portfolios and reviews.
- MessagingController: notifications, conversations, messages and AI transcript persistence.
- CompanyController: employee records and payment/subscription APIs.
- AdminController: role-protected admin summaries and dashboard.
