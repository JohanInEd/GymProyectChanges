# Backend

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Backend

Location: `backend/src/`

Backend now has a runnable ASP.NET project (`GymSaaS.Api.csproj` and `Program.cs`); see the "Important backend note" below for current caveats.

Main backend files:

- `backend/src/API/Controllers/DashboardController.cs` (dead: the frontend never calls `/api/dashboard`. Harmless — it is `[Authorize]`d and tenant-filtered — but it is dead weight)
- `backend/src/API/Controllers/CheckInController.cs`
- `backend/src/API/Controllers/InviteCodesController.cs`
- `backend/src/API/Controllers/AuthController.cs`
- Added July 16, 2026 (all `[Authorize(Policy = "TenantStaff")]`, all tenant-scoped):
  - `backend/src/API/Controllers/MembersController.cs` (`api/members`: list/create/update/soft-delete, `PUT {id}/membership` for dates + optional plan change, `POST {id}/suspend` toggle)
  - `backend/src/API/Controllers/PlansController.cs` (`api/plans`: list, upsert, delete)
  - `backend/src/API/Controllers/FinanceController.cs` (`api/finance`: `GET summary`, `POST payments`, `POST expenses`)
  - `backend/src/API/Controllers/InventoryController.cs` (`api/products`: list, upsert, `PUT {id}/stock`, delete)
  - `backend/src/API/Controllers/ClassesController.cs` (`api/classes`: templates CRUD, classes, reservations create/cancel)
  - `backend/src/API/Controllers/ProgressController.cs` (`api/progress`: records/goals/notes)
  - `backend/src/API/Controllers/OperationsController.cs` (`api/operations`: budgets/equipment/shifts. Its equipment rows are the same rows `api/machines` serves; its delete became **logical** on July 29, 2026)
- Added July 29, 2026 — the training catalogue, on the three new policies rather than `TenantStaff` (see "Training domain"):
  - `backend/src/API/Controllers/MachinesController.cs` (`api/machines`: list/get/zones/upsert, `PUT {id}/status`, logical delete)
  - `backend/src/API/Controllers/ExercisesController.cs` (`api/exercises`: filtered list, get, options, `multipart` create/update, `POST {id}/media`, `GET {id}/media/{kind}`, logical delete)
  - `backend/src/API/Controllers/StaffController.cs` (`api/staff`: list/create/toggle within the tenant)
  - `backend/src/API/Controllers/GymProfileController.cs` (`api/gym`: get/update)
  - `backend/src/API/Controllers/BillingController.cs` (`api/billing`: the gym's own SaaS subscription + invoices, read-only)
  - `backend/src/API/Middleware/ExceptionHandlingMiddleware.cs`
- `backend/src/API/Controllers/ClientController.cs` (`api/me`, policy `Client` — the only controller the member reaches and the only one staff cannot: `summary`, `routines`, `meal-plans`, and since Aug 8, 2026 `routines/history` for the exercise history. Every one resolves the member from the token, never from a route id)
- `backend/src/API/Properties/launchSettings.json` (added July 16, 2026 — sets `ASPNETCORE_ENVIRONMENT=Development` so `dotnet run` loads user-secrets; without it the app started in Production and the connection string was missing)
- `backend/src/API/GymSaaS.Api.csproj`
- `backend/src/API/Program.cs`
- `backend/src/API/appsettings.json`
- `backend/src/API/appsettings.Development.json`
- `backend/src/API/Program.example.cs`
- `backend/src/Application/Abstractions/ITenantProvider.cs`
- `backend/src/Application/Abstractions/IJwtTokenService.cs`
- `backend/src/Application/Abstractions/IInviteCodeService.cs`
- `backend/src/Application/Abstractions/IEmailSender.cs` + `backend/src/Infrastructure/Email/ConsoleEmailSender.cs` (added July 16, 2026)
- `backend/src/Application/DTOs/Dashboard/*`
- `backend/src/Application/DTOs/CheckIns/*`
- `backend/src/Application/DTOs/InviteCodes/*`
- `backend/src/Application/DTOs/Auth/*`
- `backend/src/Application/Services/IMembershipStatusService.cs`
- `backend/src/Application/Services/MembershipStatusService.cs`
- `backend/src/Domain/Common/ITenantScoped.cs`
- `backend/src/Domain/Entities/*`
- `backend/src/Domain/Enums/*`
- `backend/src/Infrastructure/DependencyInjection.cs`
- `backend/src/Infrastructure/Persistence/GymSaaSDbContext.cs`
- `backend/src/Infrastructure/Persistence/PostgresOptions.cs`
- `backend/src/Infrastructure/Persistence/InviteCodeService.cs`
- `backend/src/Infrastructure/Persistence/Migrations/*`
- `backend/src/Infrastructure/Tenancy/ClaimsTenantProvider.cs`
- `backend/src/Infrastructure/Auth/JwtTokenService.cs`
- `backend/src/Infrastructure/Auth/JwtOptions.cs`

Backend domain entities:

- `Gym` (extended July 16, 2026 with SaaS lifecycle: `SubscriptionPlan`, `ApprovalStatus`, `TrialEndsAt`, `EmailVerified`, `EmailVerifiedAt`)
- `Plan` (+ `MaxClasses`)
- `Member` (extended July 16, 2026: `Gender`, `Age`, and current body metrics `HeightCm`/`WeightKg`/`ChestCm`/`ArmCm`/`WaistCm`/`HipCm`/`LegCm`. **`Email` is now nullable** — the client form marks Correo optional. The unique index `(TenantId, Email)` is kept as-is because Postgres treats NULLs as distinct, so several members may have no email.)
- `Subscription` (a **member's membership**; do not confuse with `SaasSubscription`)
- `Payment`
- `Attendance`
- `InviteCode` (not tenant-scoped, no `ITenantScoped`/query filter — must be checkable before any Gym/tenant exists)
- `User` (not tenant-scoped, same reasoning)
- Added July 16, 2026 — all `ITenantScoped` with a tenant query filter:
  - `Expense` (finance expenses; there was no expense entity before)
  - `Product` (inventory)
  - `ClassTemplate` (the catalog registered in Configuracion), `GymClass` (a concrete scheduled class), `Reservation`
  - `ProgressRecord`, `ProgressGoal`, `ProgressNote`
  - `Budget` (monthly limit per category; "spent" is derived from `Expense` rows, not stored), `Equipment` (extended July 29, 2026 into the spec's `maquinas`: `InternalCode`, `Zone`, `Units`, `IsActive` — one table for one physical asset, see "Training domain"), `Shift`
  - `SaasSubscription` + `SaasInvoice` (see SaaS billing below)
- `UserToken` (added July 16, 2026 — not tenant-scoped; single-use expiring tokens for password reset and email verification. Only the SHA-256 hash is stored; the raw token exists only in the emailed link.)
- Added July 29, 2026 — all `ITenantScoped` with a tenant query filter (see "Training domain"):
  - `Exercise` (the gym's exercise library; `TenantId` required, so there is no global library yet.
    Extended Aug 8, 2026 with `PrimaryMuscles`/`SecondaryMuscles` (the drawable `Muscle` enum, for the
    body map), `InstructionSteps` and `EquipmentCategory` — see "The member sees the movement")
  - `ExerciseMedia` (the image and the animation as `bytea`, in a table of their own **on purpose** — a
    listing that included them would read hundreds of megabytes out of Postgres)
  - `ExerciseMachine` (the N:M link to `Equipment`, with `IsPrimary`)

Multi-tenant structure:

- Tenant is represented by `Gym`.
- Tenant-scoped entities use `TenantId`.
- `GymSaaSDbContext` includes global query filters using `ITenantProvider`.
- `ClaimsTenantProvider` (replaced `HeaderTenantProvider` on July 15, 2026) reads tenant id from the `tenant_id` claim on the authenticated JWT — no longer trusts a client-supplied header. `HeaderTenantProvider.cs` was deleted; the `Tenant:HeaderName` config entry was removed.
- `Attendance` records allowed and blocked check-in attempts per tenant/member.
- `Attendance` stores entry and optional exit timestamps for allowed visits, plus `AutoClosed` (July 19, 2026) for visits the system closed because nobody recorded the exit — see "Forgotten check-outs close themselves".
- `CheckInController` exposes `POST /api/check-ins`, `POST /api/check-ins/check-out`, and `GET /api/check-ins/recent`; `RecordedByUserId`/`CheckedOutByUserId` are now populated from the authenticated principal (`ClaimTypes.NameIdentifier`), not client-supplied request fields.
- The backend rejects a second active entry and has a filtered unique index per tenant/member.

Authentication (added July 15, 2026):

- Real backend authentication replaces what was previously a no-op authorization policy (`"TenantStaff"` was `RequireAssertion(_ => true)`, i.e. it authorized everything) and the client-trusted `X-Tenant-Id` header.
- New `User` entity/table (`Users`): `Id`, `TenantId`, `Email` (globally unique, case-insensitive), `PasswordHash`, `FullName`, `Role` (`Owner`/`Admin`/`Reception`/`Trainer`), `IsActive`, `CreatedAt`. Deliberately **not** `ITenantScoped` (same reasoning as `InviteCode`): login must resolve the tenant from the email lookup before any tenant context exists.
- Passwords hashed via `Microsoft.AspNetCore.Identity.PasswordHasher<User>` (ships in the ASP.NET Core shared framework, no extra package).
- `AuthController` (`api/auth`, anonymous, rate-limited — see below):
  - `POST /api/auth/login`: `{ email, password }` -> `{ token, user }`.
  - `POST /api/auth/register-gym`: `{ gymName, city, phone, ownerName, email, password, acceptTerms, inviteCode }` -> `{ token, user }`. Wraps invite-code redemption (via `IInviteCodeService`, shared with `InviteCodesController`) and `Gym`+owner `User` creation in one DB transaction; slug is auto-generated from the gym name plus a random suffix.
- JWTs are signed HMAC-SHA256, carry `sub`/`ClaimTypes.NameIdentifier` (user id), `tenant_id` (custom claim, read by `ClaimsTenantProvider`), `ClaimTypes.Role`, email, and name. Config lives under `Jwt:*` (`Issuer`, `Audience`, `SigningKey`, `ExpiryMinutes`) in `appsettings*.json`, same override-via-environment-variable convention as the DB connection string. Default expiry is 720 minutes (12h); no refresh tokens — the frontend keeps the token in memory only (lost on refresh, same as before) and the user re-logs in.
- The `"TenantStaff"` authorization policy now requires an authenticated user (`RequireAuthenticatedUser()`).
- Rate limiting (added July 15, 2026): all anonymous, credential-guessable endpoints (`AuthController`'s login/register-gym, `InviteCodesController`'s validate/redeem) carry `[EnableRateLimiting("auth")]` — a fixed-window limiter, 10 requests/minute per client IP, configured in `Program.cs` via `AddRateLimiter`/`UseRateLimiter`. Rejections return 429 with a plain-string JSON body the frontend already knows how to surface. Complemented since July 23, 2026 by a **per-account** login lockout that is independent of IP (see "Account lockout: per-account brute-force protection" below) — the rate limiter throttles a noisy client, the lockout stops a distributed guess against one account.
- **Local dev secrets**: `appsettings.json`/`appsettings.Development.json` no longer contain a `Password=` in `ConnectionStrings:DefaultConnection` (removed July 15, 2026 — a real-shaped credential sitting in a committed file, even as a placeholder, was flagged as a risk in a security review). The project now has `UserSecretsId` set (`GymSaaS.Api.csproj`); each developer must run, once, from `backend/src/API`:
  ```
  dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=GymSaaS_Dev;Username=postgres;Password=postgres"
  ```
  (or whatever their local Postgres credentials are). This is machine-local, never committed. Production is unaffected — Coolify already fully overrides `ConnectionStrings:DefaultConnection` via its own environment variable, as before.

Account lifecycle, added July 16, 2026 (all on `AuthController`, anonymous + rate-limited unless noted):

- `GET /api/auth/me` (`[Authorize]`, `[DisableRateLimiting]`) -> current `AuthUserDto` from the token. The frontend calls it on load to re-validate a restored session before trusting it.
- `POST /api/auth/forgot-password` `{ email }` -> always 200 with the same generic message, whether or not the email exists (so it cannot be used to discover which emails are registered). If the user exists, a `UserToken` (`PasswordReset`, 1h expiry) is created and a reset link is emailed.
- `POST /api/auth/reset-password` `{ token, password }` -> validates the token (unused, unexpired), re-hashes the password, marks the token used.
- `POST /api/auth/verify-email` `{ token }` -> marks `Gym.EmailVerified`/`EmailVerifiedAt`.
- `register-gym` now also: stores the chosen `SubscriptionPlan` (the frontend collected it but **never sent it** before), sets `ApprovalStatus = Pending`, `TrialEndsAt = now + 14d`, creates the trial `SaasSubscription`, and emails an email-verification link (sent **after** the transaction commits, never inside it).
- Tokens are 32 random bytes, hex-encoded; only their SHA-256 hash is stored.
- **Login is deliberately NOT gated on approval or email verification** — a pilot gym must be able to work immediately. The status is stored and displayed ("Registro recibido, aprobacion pendiente"), not enforced. Flipping that to a hard gate is a one-line policy change in `Login`.
- `IEmailSender` (`Application/Abstractions/IEmailSender.cs`) with `ConsoleEmailSender` (`Infrastructure/Email/`) which **logs the email instead of sending it**. No real provider is wired yet: pick one (Resend/SendGrid/SES/SMTP) and register a different `IEmailSender` in `DependencyInjection`. Until then, password-reset and verification links only appear in the backend log.
- `Frontend:BaseUrl` config (in `appsettings*.json`) builds the emailed links: `{BaseUrl}/?reset=TOKEN` and `{BaseUrl}/?verify=TOKEN`. **The frontend does not yet read those query params** — the backend side is done, the UI to consume the links is not.

SaaS billing (added July 16, 2026):

- `SaasSubscription` — how a **gym pays us** (the platform). Named this way on purpose: `Subscription` already means a member's membership at a gym, and the two would be confused. Kept as rows rather than fields on `Gym` so plan changes and renewals have history. Fields: `PlanType`, `StartDate`, `EndDate`, `Status` (`Trial`/`Active`/`PastDue`/`Cancelled`).
- `SaasInvoice` — invoices issued to a gym: `Amount` (decimal), `Currency`, `IssuedAt`, `DueDate`, `PaidAt`, `Status`, `InvoiceUrl`.
- `GET /api/billing` returns the gym's own subscription + invoices. **Read-only on purpose**: invoices are issued by the platform operator, never self-served by the customer, so there is no create/update endpoint (same reasoning as invite codes). Both entities are tenant-query-filtered, so a gym can only ever see its own.
- Ported from the design in the user's local SQL Server `GymApp` database (`Gestion_Modelo_Saas` / `Saas_Invoices`), fixing money to `decimal(18,2)` (it was `int`/`nchar` there) and durations to real date types.

Invite codes (added July 13, 2026):

- `InviteCodesController` exposes `POST /api/invite-codes/validate` (read-only check, `{ code }` -> `{ isValid }`) and `POST /api/invite-codes/redeem` (`{ code }` -> `{ success, message }`, atomic `ExecuteUpdateAsync` compare-and-swap that sets `IsUsed`/`UsedAt` only if still unused). Both are intentionally anonymous (no `[Authorize]`) since they run before any account/tenant exists, and both are rate-limited (see Authentication above). The validate/redeem logic itself now lives in `IInviteCodeService`/`InviteCodeService` (`backend/src/Infrastructure/Persistence/InviteCodeService.cs`), shared with `AuthController.RegisterGym`; the controller is now a thin wrapper.
- Codes are matched case-insensitively (trimmed + upper-invariant) against `InviteCodes.Code`.
- No admin endpoint exists to generate codes (deliberately, to avoid an unauthenticated way to mint unlimited codes and defeat the capacity cap); codes are seeded directly into Postgres as needed.
- CORS is now configured (`Cors:AllowedOrigins` in appsettings, wired via `AddCors`/`UseCors` in `Program.cs`) since the frontend calls this API cross-origin for the first time. Production allows `https://gymassist.online`; add more origins there (not code changes) if needed.

PostgreSQL structure added:

- `appsettings.json` has `ConnectionStrings:DefaultConnection` (Npgsql-format: `Host=...;Port=...;Database=...;Username=...;Password=...`).
- `appsettings.Development.json` has a local Postgres example (placeholder credentials).
- `DependencyInjection.cs` registers:
  - `GymSaaSDbContext`
  - PostgreSQL provider via `UseNpgsql` (package `Npgsql.EntityFrameworkCore.PostgreSQL`)
  - `ITenantProvider` (-> `ClaimsTenantProvider`)
  - `IMembershipStatusService`
  - `IInviteCodeService`, `IJwtTokenService`
  - `IEmailSender` (-> `ConsoleEmailSender`; swap this for a real provider in production)
  - `IPasswordHasher<User>`
  - `IHttpContextAccessor`
- `PostgresOptions` (`Infrastructure/Persistence/PostgresOptions.cs`) configures `EnableSensitiveDataLogging` and `CommandTimeoutSeconds` under the `Postgres` config section.
- `Program.example.cs` shows how to call `AddInfrastructure(builder.Configuration)`.
- The backend was originally built for SQL Server and was switched to PostgreSQL on July 13, 2026: package reference, `UseNpgsql`, connection string format, and the `Attendances` filtered-unique-index raw SQL in `GymSaaSDbContext.cs` (was T-SQL bracket/bit syntax `[AccessGranted] = 1`, now `"AccessGranted" = true`). At that point no EF Core migrations existed yet, so nothing needed porting; the migrations listed below were all created afterwards, Postgres-first.

## The day is the gym's day, not UTC's (Oct 31, 2026)

Every "today" in the app was the UTC date: `DateOnly.FromDateTime(DateTime.UtcNow)` in 13 backend
classes, and `new Date().toISOString().slice(0, 10)` in the frontend. In Colombia (UTC−5) the day
changed at **19:00**, the busiest hour of a gym:
- after 19:00 the member saw tomorrow's routine, and an evening session split across two days
  halfway through, so its progress dropped to zero;
- a payment registered at 20:00 counted from tomorrow;
- a membership ending today was refused at the door five hours early, and the reports for "today"
  (check-ins, dashboard, receivables) moved to tomorrow.

Both sides had used UTC on purpose, so that they agreed: the comments in `dates.js`, `RoutineBuilder`
and `RoutineDaysCalendar` explained the trade-off. Now both use the gym's time zone.

**Backend.**
- New `IGymClock` (`Application/Abstractions`) and `GymClock` (`Infrastructure/Time`), registered
  as a singleton. It exposes `Today` and `DateOf(instant)` in the zone set by `App:TimeZone`
  (default and `appsettings.json`: `America/Bogota`). One zone for every gym, because every gym is
  in Colombia today; a per-gym zone only has to change `GymClock`.
- **Resolving the zone.**
  - Production (Debian `aspnet:8.0` with tzdata) finds the IANA name directly.
  - On Windows with `InvariantGlobalization` the IANA name may not resolve, so `GymClock` falls back
    to the Windows name ("SA Pacific Standard Time"), and that path is exercised by the test run
    here.
  - An unknown zone **stops startup**. Staying on UTC silently is the bug this class removes.
- It reads the time through `TimeProvider`, which is `TryAdd`ed so tests can fix the clock.
- **Classes switched** from `DateOnly.FromDateTime(DateTime.UtcNow)` to `_gymClock.Today`:
  - Auth, CheckIn, Classes, Client, Dashboard, Finance, Members, Operations and Routines controllers;
  - `SubscriptionAccessService`;
  - the Adherence, MealPlan and Routine read services.
- `ClassesController.ValidateMemberForReservation` and `RoutinesController.ResolveDays` stopped
  being `static` so they can use the clock.
- **Finance.** `GetSummary`'s `today` is `_gymClock.DateOf(now)`. A payment's renewal anchor
  (`paidOn`) is the date reception chose, or the gym's today, and no longer the UTC date of "now".

**Frontend.**
- `dates.js` exports `GYM_TIME_ZONE = "America/Bogota"`, which must match `App:TimeZone`.
  `todayIso()` formats the date in that zone with `Intl`, not the browser's zone, so a phone with a
  wrong clock zone still agrees with the server.
- New `addDaysIso(iso, n)` does calendar arithmetic without going through any time zone.
- Every hand-made "today" now uses the two helpers:
  - membership renewal in `App.jsx`, new member in `ClientForm`, finance (which also lost its local
    copies), progress, the membership calendar, operations and classes;
  - `RoutineBuilder.today()` and `RoutineDaysCalendar`.
- No `toISOString().slice(0, 10)` remains outside `addDaysIso`.

**Tests.**
- New `GymDay.Today` helper in the integration tests, using the same clock. Its 32 UTC "today"s
  would have failed every evening.
- New `GymClockTests`, with no database: at 18:30, 19:30 and 23:59 in Bogotá the day is still the
  31st, and only at 00:00 is it the 1st. An unknown zone throws.
- `Marking_sets_is_what_the_member_reads_back` also checks that the session's `date` is the gym's
  today.
- 259/259 pass.
- In the browser, `todayIso()` with the clock at the same four instants gives 31, 31, 31 and 1.
  `addDaysIso` handles the month, year and February boundaries. The app loads with no console errors.

**Not changed.**
- Month boundaries in Finance and Dashboard were still midnight UTC at this point. They were fixed
  right after; see the next section.
- Stored instants (`PaidAt`, `CheckedInAt`, `CompletedAt`) stay in UTC, which is correct; only the
  conversion to a calendar day changed.
- A set marked after midnight still counts for the new day, which is expected.
- Not run in the 19:00–24:00 window against the live backend. The clock unit test and the browser
  simulation cover that logic.

## Finance months follow the gym's calendar too (Oct 31, 2026)

**The bug.**
- Finance (`GetSummary`) and Dashboard started each month at 00:00 UTC, which is 19:00 of the last
  day in Colombia. A payment at 20:00 on the last day counted as next month's income.
- A date chosen by reception was stored as that date at 00:00 UTC, which is 19:00 of the day
  before in Colombia. Finanzas, which formats `paidAt` in local time, showed it with the previous
  day. Once the months are local, a payment chosen for the 1st would also fall into the previous
  month.

**Backend.**
- `IGymClock.StartOf(date)` gives the gym's midnight of a date as an instant, with offset 0,
  because Npgsql refuses to write any other offset into `timestamptz`. If a zone has DST and
  midnight does not exist, it takes the first valid time of that day.
- `FinanceController.GetSummary` works on `DateOnly` months:
  - the current, previous and six-month windows and the history run from `StartOf(first of
    month)` to `StartOf(first of next month)`;
  - payments are grouped by `DateOf(PaidAt)`;
  - the gym's creation month is a local month as well.
- `DashboardController` uses the same boundaries, so both panels report the same income.
- `RegisterPayment` stores a chosen date as `StartOf(date)`.
- Migration `ChosenPaymentDatesAtGymMidnight` moves existing payments stored at exactly 00:00:00 UTC
  to Bogotá midnight of the same date. Only a chosen date produces that exact time. The zone is
  written into the SQL so the migration always does the same thing, and `Down` reverses it.
- On local Postgres it moved 42 of 62 payments and left none at UTC midnight.

**Frontend.**
- `dates.js` gained `gymDateOf(instant)`, which gives the gym day of a server timestamp.
- The payment date filter in `FinancialDashboard` uses it. It used to try `paidAt.slice(0, 10)`
  (the UTC day) first, so a payment at 19:41 on the 19th also matched the 20th.

**Tests.**
- New `FinanceMonthBoundaryTests`:
  - a chosen date is stored at the gym's midnight and reads back as the same date;
  - a payment at 20:00 Bogotá on the last day counts in that month (previous-month revenue and
    history), and one at 01:00 on the 1st counts in this month, in both Finance and Dashboard.
    The old boundaries put both in this month.
- New `GymClockTests.The_start_of_a_day_is_midnight_in_Bogota`.
- 262/262 pass.
- In the browser, `gymDateOf` gives 19/07 for a payment at 00:41 UTC on the 20th. A chosen date
  stored at 05:00Z reads as that date, where the old 00:00Z read as the day before. Finanzas loads
  with no console errors.

**Still UTC by design:** the vendor's own SaaS billing (`BillingController`, `SaasInvoices`) is not a
gym calendar.
