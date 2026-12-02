# SCMS — Knowledge Graph (`graphify-out/`)

> Read this before scanning files manually when answering architecture / file-relationship
> questions (per `.cursor/rules/graphify.mdc`). Keep it in sync when structure changes.

Project: **Sports Center Management System (SCMS)** — .NET 8 clean-architecture backend + Vite vanilla-JS SPA + PostgreSQL 15+.

---

## 1. Topology (layers & dependency direction)

```mermaid
flowchart TD
    FE["Frontend SPA<br/>frontend/ (Vite, vanilla JS)"]
    API["SportsCenterManagement.API<br/>Controllers · Extensions · Middlewares"]
    APP["SportsCenterManagement.Application<br/>Services · DTOs · Mappers · Common"]
    DOM["SportsCenterManagement.Domain<br/>Entities · Repository interfaces"]
    INF["SportsCenterManagement.Infrastructure<br/>EF Core · Repositories · Security"]
    DB[("PostgreSQL 15+<br/>database/schema.sql")]

    FE -->|"HTTP /api/v1 (proxy :5158)"| API
    API --> APP
    API --> INF
    APP --> DOM
    INF --> DOM
    INF --> DB
```

Dependencies point **inward** to Domain. Application defines interfaces; Infrastructure implements repositories/security; API wires everything via DI (`AddApplicationServices`, `AddInfrastructure`).

---

## 2. "Where do I change X?" (agent quick index)

| Task | Location |
|---|---|
| Add / edit HTTP endpoint | `src/SportsCenterManagement.API/Controllers/*Controller.cs` |
| Business rule | `Application/Services/Implementations/*Service.cs` (+ interface in `Services/Interfaces/`) |
| Request/response shape | `Application/DTOs/<Module>/{Requests,Responses,Queries}/` |
| Entity ↔ DTO mapping | `Application/Mappers/*Mapper.cs` |
| DB query / persistence | interface in `Domain/Repositories/`, impl in `Infrastructure/Repositories/` |
| Table / column config | `Domain/Entities/*` + `Infrastructure/Persistence/EntityConfigurations/*` + `database/schema.sql` |
| DI registration | `API/Extensions/ApplicationServiceExtensions.cs` (services), `Infrastructure/Extensions/InfrastructureServiceExtensions.cs` (repos/security) |
| Auth policies | `API/Extensions/AuthorizationExtensions.cs` |
| Frontend page | `frontend/src/pages/*.js` + register in `frontend/src/main.js` + nav in `frontend/src/components/navbar.js` |
| Frontend API call | `frontend/src/api/*.api.js` (uses `client.js`) |
| Labels / enums / config | `frontend/src/config.js` |
| Styling | `frontend/src/styles/main.css` |

---

## 3. Backend API surface (implemented = Flow 1)

Base route: `api/v1/[controller]` unless overridden. JSON envelope: `ApiResponse<T>` (`{ success, data, message }`). Errors mapped by `BaseApiController.ServiceError`.

**Auth** — `api/v1/auth` (`AuthController`)
- `POST /register`, `POST /login`, `POST /refresh`, `POST /google` (anon) · `POST /logout` (auth)

**Users** — `api/v1/users` (`UsersController`)
- `GET /me`, `PUT /me`, `PUT /me/member-profile` (Member), `POST /me/change-password`
- `GET` (Staff) · `GET /{id}` (Staff) · `POST` (Staff) · `PUT /{id}` (Staff) · `DELETE /{id}` (CenterManager)

**Memberships** — `api/v1/memberships` (`MembershipsController`)
- Plans: `GET /plans` (anon) · `GET /plans/paged` (Staff) · `POST /plans` (CM) · `GET /plans/{id}` · `PUT /plans/{id}` (CM)
- Subscriptions: `GET /subscriptions` (Staff) · `GET /subscriptions/{id}` (Staff) · `GET /my-subscription` (Member) · `POST /subscriptions` (Staff) · `POST /subscriptions/self` (Member) · `POST /subscriptions/{id}/activate` (Staff) · `POST /subscriptions/{id}/cancel` (Staff)

**Audit logs** — `api/v1/audit-logs` (`AuditLogsController`)
- `GET` (CenterManager) — filters: action, entityType, actorId, keyword, fromDate, toDate, page, pageSize

**Scaffold only (Flow 2/3 — stubs, no service impl yet)**: `api/v1/bookings`, `api/v1/classes`, `api/v1/payments`, `api/v1/reports`.

---

## 4. Backend component map

```mermaid
flowchart LR
    subgraph API
      C1[AuthController]
      C2[UsersController]
      C3[MembershipsController]
      C4[AuditLogsController]
    end
    subgraph APP
      S1[AuthService]
      S2[UserService]
      S3[MembershipService]
      S4[AuditLogService]
    end
    subgraph DOM
      R1[IUserRepository]
      R2[IMembershipPlanRepository]
      R3[ISubscriptionRepository]
      R4[IAuditLogRepository]
    end
    subgraph INF
      I1[UserRepository]
      I2[MembershipPlanRepository]
      I3[SubscriptionRepository]
      I4[AuditLogRepository]
      SEC[Jwt / Bcrypt / GoogleAuth]
    end

    C1 --> S1
    C2 --> S2
    C3 --> S3
    C4 --> S4
    S1 --> R1
    S2 --> R1
    S2 --> R4
    S3 --> R2
    S3 --> R3
    S3 --> R1
    S3 --> R4
    S4 --> R4
    R1 -.impl.-> I1
    R2 -.impl.-> I2
    R3 -.impl.-> I3
    R4 -.impl.-> I4
    S1 -.-> SEC
```

Auth policies (`AuthorizationExtensions`): `RequireCenterManager`, `RequireReceptionist`, `RequireCoach`, `RequireMember`, `RequireStaff` (Manager+Receptionist), `RequireStaffOrCoach`.

---

## 5. Data model (14 tables)

Entities in `Domain/Entities`: `Role`, `User`, `MemberProfile`, `CoachProfile`, `MembershipPlan`, `Subscription`, `AuditLog`, `Sport`, `Room`, `Class`, `ClassSession`, `ClassBooking`, `Payment`, `Invoice`.

Key relationships:
- `Role` 1—* `User`
- `User` 1—1 `MemberProfile` (role MEMBER) · 1—1 `CoachProfile` (role COACH)
- `User(member)` 1—* `Subscription` *—1 `MembershipPlan`
- `Subscription` 1—* `Payment` · `Subscription`/`Payment` → `Invoice`
- `Sport` 1—* `Class` *—1 `Room` ; `Class` 1—* `ClassSession` ; `User(coach)` 1—* `ClassSession`
- `ClassSession` 1—* `ClassBooking` *—1 `User(member)` ; `Subscription` 1—* `ClassBooking`
- `User(actor)` 1—* `AuditLog`

Concurrency guards live in `database/schema.sql`: `btree_gist` EXCLUDE overlap for room/coach scheduling; partial unique `(session_id, member_id) WHERE status='BOOKED'`; JSONB for `roles.permissions`, `invoices.customer_snapshot`/`line_items`, `member_profiles.ai_preferences`.

---

## 6. Frontend map (`frontend/src`)

```mermaid
flowchart LR
    MAIN[main.js] --> ROUTER[router.js]
    MAIN --> CSS[styles/main.css]
    ROUTER --> PAGES
    NAV[components/navbar.js] --> ROUTER
    PAGES --> API[api/*.api.js]
    API --> CLIENT[api/client.js]
    PAGES --> UI[components/ui.js]
    PAGES --> MODAL[components/modal.js]
    PAGES --> TOAST[components/toast.js]
    PAGES --> SESSION[auth/session.js]
    PAGES --> CONFIG[config.js]
    subgraph PAGES[pages/]
      login · register · dashboard · profile · users ·
      plans · subscriptions · my-subscription · audit-logs · notfound
    end
```

Routes (`main.js`): `/login`, `/register`, `/dashboard`, `/profile`, `/users` (staff), `/plans`, `/subscriptions` (staff), `/my-subscription` (member), `/audit-logs` (manager), `/404`.

---

## 7. Flow status

| Flow | Scope | Status |
|---|---|---|
| Flow 1 | Auth · RBAC · Users · Membership Plans · Subscriptions · Audit Log | ✅ Implemented (FE + BE) |
| Flow 2 | Sports · Rooms · Classes · Sessions · Bookings | 🟡 Scaffold (DTOs/interfaces/controllers stub) |
| Flow 3 | Payments · Invoices · Reports | 🟡 Scaffold (stubs) |
| Flow 4–6 | Training/Attendance · AI workout · AI assistant | ⬜ Extension hooks only |

---

## 8. How to run

```powershell
# DB
docker compose up -d
# Backend
dotnet run --project src/SportsCenterManagement.API
# Frontend
cd frontend; npm install; npm run dev   # http://localhost:5173, proxy /api -> :5158
```
