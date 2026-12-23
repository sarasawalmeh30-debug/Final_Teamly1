# TEAMLY data model

```mermaid
erDiagram
  AspNetUsers ||--o| ClientProfiles : has
  AspNetUsers ||--o| ProviderProfiles : has
  ServiceCategories ||--o{ ProviderProfiles : classifies
  ServiceCategories ||--o{ Projects : classifies
  AspNetUsers ||--o{ Projects : owns
  Projects ||--o{ ProjectRequests : receives
  ProviderProfiles ||--o{ ProjectRequests : receives
  ProjectRequests ||--o{ RequestStatusHistory : tracks
  ProviderProfiles ||--o{ CompanyEmployees : employs
  AspNetUsers o|--o{ CompanyEmployees : account_optional
  ProjectRequests ||--o{ CompanyRequestAssignments : assigned_to
  CompanyEmployees ||--o{ CompanyRequestAssignments : reviews
  ProviderProfiles ||--o{ PortfolioItems : showcases
  ProviderProfiles ||--o{ Reviews : receives
  AspNetUsers ||--o{ Reviews : writes
  Projects ||--o{ Conversations : discusses
  Conversations ||--o{ ConversationParticipants : includes
  AspNetUsers ||--o{ ConversationParticipants : joins
  Conversations ||--o{ Messages : contains
  AspNetUsers ||--o{ Messages : sends
  AspNetUsers ||--o{ Notifications : receives
  Projects ||--o{ Payments : records
  AspNetUsers ||--o{ Payments : pays
  ProviderProfiles ||--o{ Subscriptions : has
  AspNetUsers ||--o{ AiConversations : owns
  AiConversations ||--o{ AiMessages : contains
  AspNetUsers ||--o{ AspNetUserRoles : assigned
  AspNetRoles ||--o{ AspNetUserRoles : grants
```

EF Core migrations in this repository create/update the schema incrementally. Existing data is preserved. Identity uses hashed passwords and its normal claims, logins, tokens and role tables. Requests enforce a unique `(ProjectId, ProviderProfileId)` pair. Service categories have unique slugs; company membership, portfolio, review, message and AI-message records use foreign keys. Monetary columns use `decimal(18,2)`. See `BROWSER-STORAGE-INVENTORY.md` for the limits of current frontend integration.
