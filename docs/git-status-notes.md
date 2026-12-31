# Git status notes

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Git Status Notes

This history (`bc260ce` … `2e88a8b`) is from the prior `D:\GYM` / `GymRepos.git` / `develop` workspace and predates this repo's history; it's kept here only as background on prior feature work, not as this repo's log.

This repo (`GymProyectChanges.git`) history, oldest to newest:

- `1ab8650 Create Test` (initial placeholder commit made via the GitHub UI)
- `8f6a11a Add Gym SaaS dashboard project (frontend + backend)` (imported the full project from the `D:\GYM` workspace onto `main`)
- `17e65d6 Switch backend from SQL Server to PostgreSQL`
- `cb95d15 Add initial EF Core migration and frontend Docker deployment`
- `439d5f6 Add invite-code gate for gym registration`
- `4155c8f Add real backend authentication and harden security posture` (the July 15, 2026 work — this **is** committed; an earlier version of this file wrongly said it was still pending)

- `9a99385 Persist real per-gym data in PostgreSQL` (the July 16, 2026 work — the whole persistence layer; **this is committed**, an earlier version of this file said it was still pending)
- `ebd71cd Add verified database backup script`

Current branch for ongoing feature work:

- **`main`**, at `09e0503 Add integration tests, CI, subscription enforcement and registration fields`.
  (An earlier version of this file said `feat/real-persistence-tier1-tier2` at `ebd71cd` with the
  July 18 work uncommitted — that is out of date: it **was** committed as `09e0503`.)
- Uncommitted as of July 19, 2026 — two features from that day plus this CONTEXT.md update:
  - **Charge at client registration**: `CreateMemberRequest`, `MembersController`, `ClientForm.jsx`,
    `App.jsx`, `FinancialDashboard.jsx`, `MemberRegistrationPaymentTests.cs`.
  - **Automatic close of forgotten check-outs**: `Attendance.cs`,
    `IAttendanceMaintenanceService.cs`, `Infrastructure/CheckIns/*`, `CheckInController`,
    `AttendanceLogDto`, `DependencyInjection`, `appsettings.json`, the
    `AddAttendanceAutoClosed` migration, `adapters.js`, `CheckInDashboard.jsx`,
    `AttendanceAutoCloseTests.cs`.
  - `scripts/list-users.sh`, still untracked.
- Uncommitted as of July 20, 2026 — four UI changes from that day (all frontend, no backend/schema):
  - **Login screen**: demo picker removed and the failed-login message fixed. `components/AuthScreen.jsx`,
    `apiClient.js`, `App.jsx`.
  - **Membership dates read-only in the client profile**: `components/MembershipCalendar.jsx`,
    `components/MemberDetail.jsx`, `App.jsx`.
  - **Client registration charge fixed to the plan price + optional discount**: `components/ClientForm.jsx`.
  - This CONTEXT.md update (three new "July 20, 2026" sections above, plus inline corrections).
- Uncommitted as of July 26, 2026 — the landing/`/app/` split from July 24 (see that section) is
  **still uncommitted too**, plus this day's work:
  - **A payment renews from the day it was received**: `API/Controllers/FinanceController.cs` and the
    new `tests/GymSaaS.IntegrationTests/PaymentRenewalDateTests.cs`. The only backend behaviour
    change of the day; no migration, no schema change.
  - **Rebrand to Gym Assist**: 15 files across `frontend/src`, `landing/` (including both legal
    pages) and `API/Controllers/AuthController.cs` (email subjects/body).
  - **Configuracion**: owner labels + the Rol dropdown removed. `components/GymSetup.jsx`.
  - **Login screen**: show/hide password. `components/AuthScreen.jsx`.
  - **Dev CORS**: `localhost:5174` added to `Cors:AllowedOrigins` in
    `API/appsettings.Development.json`, so entering through the landing works.
  - This CONTEXT.md update (four new "July 26, 2026" sections, the dev-run block, and the inline
    corrections marking the brand split and the backdated-payment bug as fixed).
- Uncommitted as of July 29, 2026 — frontend only, no backend/schema:
  - **Finanzas MetricCards**: neutral shadow at rest, tone colour and `shadow-xl` on hover, and the
    looping `animate-icon-nudge` replacing the one-shot `icon-pop`. `components/FinancialDashboard.jsx`,
    `index.css`.
  - **Trainer assignment block in the Classes tab** (see that section above):
    `components/ClassSchedule.jsx` and `App.jsx`.
  - This CONTEXT.md update (the new "July 29, 2026" section plus the Classes-tab bullet).
- Also uncommitted as of July 29, 2026 — **the two steps of `especificacion-gimnasio.md` shipped that
  day, and these do touch the schema** (two migrations):
  - **Member app access: gym code + client accounts** (see that section): `Gym.Code`, `Role.Client`,
    `User.MemberId`, `Domain/Common/GymCodeRules.cs`, `GymCodesController`, `ClientController`,
    `MembersController.GrantAccess`, `StaffController`, `Program.cs`, migration
    `AddGymCodeAndClientAccounts`; frontend `GymCodeGate.jsx`, `ClientHome.jsx`, `AuthScreen.jsx`,
    `gymCodeApi.js`, `clientApi.js`, `session.js`, `App.jsx`, `authApi.js`; `ClientAccountTests.cs`.
  - **Training domain: machines and the exercise library** (see that section for the full file list):
    the three new entities, five enums, `MachineRules`/`ExerciseMediaRules`, `IExerciseMediaStore` +
    `PostgresExerciseMediaStore`, `MachinesController`, `ExercisesController`, the three new policies,
    migration `AddTrainingDomain`; frontend `MachinesDashboard.jsx`, `ExerciseLibrary.jsx`,
    `ExerciseMedia.jsx`, plus `apiClient.js` / `gymApi.js` / `auth.js` / `App.jsx` /
    `OperationsDashboard.jsx`; tests `MachineInventoryTests.cs`, `ExerciseLibraryTests.cs`,
    `TrainingFixtures.cs`, `SqlRecorder.cs` and the helper additions to `GymSession.cs` /
    `GymApiFactory.cs`.
  - **Routines: the trainer assigns exercises to a member** (see that section for the full file list):
    `Routine`/`RoutineExercise`, `RoutineScope`, `RoutineRules`, `ExercisePresets`,
    `IRoutineReadService` + `RoutineReadService`, `RoutinesController`, `Member.TrainerId` +
    `MembersController.AssignTrainer`, the preset endpoints on `ExercisesController`,
    `ClientController.Routines`, migration `AddRoutines`; frontend `RoutineBuilder.jsx` plus
    `ClassSchedule.jsx` / `ExerciseLibrary.jsx` / `ExerciseMedia.jsx` / `ClientHome.jsx` /
    `gymApi.js` / `clientApi.js` / `adapters.js` / `auth.js` / `App.jsx`; tests `RoutineTests.cs`,
    `ExercisePresetTests.cs`.
  - 🔴 **Deploying these applies three migrations, and one of them alters `Equipment`.** Take a backup
    first. `AddTrainingDomain` adds four columns with hand-corrected defaults and drops the unused
    shadow `GymId` column — read that section before pushing. `AddRoutines` is the safe one: two new
    tables plus a nullable column.
- What `09e0503` contains, for reference — all from July 18, 2026:
  - **Tests + CI**: `backend/tests/GymSaaS.IntegrationTests/` (42 tests), `.github/workflows/ci.yml`,
    and `public partial class Program;` at the end of `Program.cs` so the test host can boot it.
  - **Security**: `SubscriptionController` deleted along with the 6 files it was the only consumer
    of (`Application/Payments/*`, `Application/DTOs/Subscriptions/*`).
  - **Subscription enforcement**: `ISubscriptionAccessService`, `Infrastructure/Billing/*`,
    `SubscriptionEnforcementMiddleware`, the `Billing` section in `appsettings.json`.
  - **Duplicate-SKU fix** in `InventoryController`.
  - **Country + password**: `Gym.Country` and the `AddGymCountry` migration, `RegisterGymRequest` /
    `GymProfileDtos` / `AuthController` / `GymProfileController`; frontend `locations.js`,
    `passwordStrength.js`, `components/SearchableSelect.jsx`, a rewritten `GymRegistrationForm.jsx`,
    plus `authApi.js`, `adapters.js` and two small `App.jsx` edits to pass the country through.
  - A CONTEXT.md update.

- Uncommitted as of Aug 8, 2026 — see "The member sees the movement, and what it works":
  - **The animation reaches the member**: `Application/DTOs/Training/RoutineDtos.cs`,
    `Infrastructure/Training/RoutineReadService.cs`, `components/ClientWorkout.jsx`.
  - **The muscle map and the exercise detail model**: `Domain/Enums/Muscle.cs`,
    `Domain/Enums/EquipmentCategory.cs`, `Domain/Common/MuscleRules.cs`, `Domain/Entities/Exercise.cs`,
    `Application/DTOs/Training/ExerciseDtos.cs`, `Infrastructure/Persistence/GymSaaSDbContext.cs`,
    `API/Controllers/ExercisesController.cs`, migration `AddExerciseMuscleDetail`;
    `components/MuscleMap.jsx` (new), `components/ExerciseLibrary.jsx`.
  - This CONTEXT.md update.
  - No new tests. The suite stayed at 219 and still passes; `MuscleRules` is not covered.

- Uncommitted as of Aug 11, 2026 — see "The muscle filter shows a close-up, not ten identical
  bodies". Frontend only, no backend and no migration: `components/MuscleMap.jsx` (the crop plus the
  redrawn body), `components/MuscleGroupFilter.jsx`, `tailwind.config.js`, `src/index.css`.

  Run `git status --short` for the exact set. The user asked to decide when to commit — ask first.
- Nothing since `9a99385` has been deployed to Coolify yet.

July 16, 2026 session — turning the prototype into a real system:

- The starting problem: the app looked feature-complete but **almost nothing persisted**. All business data lived in React `useState` seeded from demo constants — not even in `localStorage` — so a gym could register 50 clients and lose everything on refresh. Only auth talked to the backend, and `DashboardController`/`SubscriptionController`/`CheckInController` existed but nothing called them.
- Built the whole missing persistence layer (entities, migrations, controllers) and rewired every frontend handler to it, keeping demo accounts local.
- Added Tier 2 account lifecycle: password reset, email verification, `/auth/me`, global exception + request logging middleware.
- Ported SaaS billing from the user's SQL Server design and decided to stay on PostgreSQL (see that section).
- Installed PostgreSQL 16.6 locally and verified everything, including multi-tenant isolation (33/33).
- Bugs/gaps found and fixed along the way:
  - `Member.Email` was required while the client form marks Correo optional -> made nullable.
  - The UI let you change plan when renewing, but the membership endpoint could not -> added optional `PlanName` to `UpdateMembershipRequest`.
  - The registration form collected a SaaS plan that was **never sent** to the backend -> now sent and stored.
  - Truncating finance lists to 10 would have silently skewed the frontend's analytics and category totals (they are derived from those lists) -> lists are returned in full.
  - No `launchSettings.json`, so `dotnet run` used Production and never loaded user-secrets -> added.
  - Making handlers async broke 5 component call sites that consumed their return values synchronously (`AccessManagement`, `CheckInDashboard` x2, `ClassSchedule` x2, `InventoryDashboard`) -> they now `await`. `ClassSchedule` also needed the server-assigned class id returned so it selects the right class.

Most recent frontend changes:

- Aug 11, 2026: the exercise library's muscle filter now shows a **close-up of each zone** instead of
  ten copies of the whole body, and the silhouette plus the 17 muscles were redrawn with curves so
  they hold up magnified. See "The muscle filter shows a close-up, not ten identical bodies".

- Aug 8, 2026: the member's exercise card can finally show **how the movement is done** and **what it
  works** — the animation reaches the phone (fetched on tap, never autoplayed) and `MuscleMap.jsx`
  paints a front/back body map from the exercise's muscle lists. See "The member sees the movement,
  and what it works".

- July 29, 2026: added the "Asignacion de entrenadores" block to the Classes tab — a multi-select
  client table whose selection survives filtering, six `Entrenador N` buttons, `Asignar`, and a
  per-trainer filter with counts. State lives in `App.jsx` and does not persist. See "Trainer
  assignment block in the Classes tab" above.

- July 18, 2026: rewrote the gym registration form — country and city as filterable dropdowns backed
  by `locations.js` and the new `SearchableSelect.jsx`, plus live password strength, a rule checklist,
  a match indicator and a show/hide toggle (`passwordStrength.js`). See "Registration form" above.

- Added self-service gym registration and automatic owner provisioning.
- Added locally persisted tenant registration records and clean workspaces for newly registered gyms.
- Added pending approval, email verification, plan, and trial status indicators.
- Isolated user management by gym tenant and kept registered accounts out of the demo-account picker.
- Added role-aware product inventory management.
- Added product creation, editing, deletion, searching, category filtering, and low-stock alerts.
- Added quantity-only inventory controls for reception.
- Added advanced analytics for member movement, retention, churn, revenue mix, and peak attendance hours.
- Added six-month and twelve-month analytics periods with generated business insights.
- Added an analytics permission for owners and administrators.
- Added member progress tracking with measurement history, trend charts, goals, and trainer notes.
- Added a dedicated progress permission for owners, administrators, and trainers.
- New progress measurements update the member's current body metrics.
- Added frontend demo authentication with Owner, Administrator, Reception, and Trainer roles.
- Added permission-filtered navigation and protected actions.
- Added user creation and account activation/deactivation.
- Added class scheduling, capacity management, client reservations, and cancellations.
- Added Operations for expense budgets, equipment maintenance, shifts, and commissions.
- Expanded expense registration with Infrastructure, Machinery, and Services categories.
- Added expense date, payment method, and optional provider fields.
- Added expense totals grouped by category.
- Replaced the revenue-only chart with a combined income, expenses, and users chart.
- Registering an expense now updates the current month's expense bar immediately.
- CSV finance exports now include the additional expense fields.
- Expanded the `Finanzas` tab with income, expense, net-profit, and receivables metrics.
- Added a six-month revenue chart and overdue receivables panel.
- Added working quick actions for payment registration, expense registration, and CSV report download.
- Finance quick actions update the in-memory dashboard data immediately.
- Added `Check-in` tab for entrance validation and attendance logging.
- Blocked access is recorded when a member plan is expired.
- Check-in dashboard shows daily allowed entries, blocked attempts, expiring plans, and recent history.
- Added `Gimnasio` tab for gym profile and admin user data.
- Added plan registration and registered plans table.
- Client creation form now uses registered plans as its plan options.
- Tabs layout now adapts to more than three tabs.
- Added suggested next features in the gym setup screen:
  - Automatic renewal reminders.
  - Check-in and access control.
  - Payments and overdue balances.
  - Client progress tracking.
- Frontend validated with `npm run build`.
- Updated `CONTEXT.md` with the current continuation notes.
- Renamed the "Mensualidad" members-table filter column label to "Membresia".
- Redesigned the "Crear cliente" form: reordered fields into a Nombre/Genero/Edad row, then Peso/Altura, then Telefono/Correo (Correo is now optional); added a new Edad field.
- Added a "Biometria" section to the client form with Pecho, Brazo, Cintura, Cadera, and Pierna measurements (Brazo and Pierna are new fields).
- Replaced the client form's dynamic plan dropdown with a "Membresia" section offering fixed plan choices (Diario, Semanal, Mensual, Anual, VIP) plus a "Valor de la suscripcion" input.
- Uppercased all field and section titles in the client form; renamed its submit button to "Finalizar registro" and moved it under the Membresia section.
- Removed the now-unused dynamic `planOptions` wiring between `App.jsx` and `ClientForm`.
- Added plan management to the Gym Setup "Planes registrados" table: edit (pre-fills the plan form) and delete actions with minimalist custom SVG icons instead of text/emoji.
- Made plan updates match by plan `id` first, falling back to name-based dedupe only for genuinely new plans, so renaming a plan while editing no longer creates a duplicate.
- Replaced the native browser confirm dialog for plan deletion with a custom modal matching the app's card design (rounded-lg, gray borders, rose destructive button).
- Renamed the "Gimnasio" navigation tab to "Configuracion".
- Verified all changes by fetching each changed file's compiled output from the running Vite dev server (in-browser visual verification tools were unavailable this session).
- Updated `CONTEXT.md` again with this session's continuation notes.
- Redesigned the Check-in tab (July 6, 2026): replaced the search-cards-plus-side-panel layout with a members-database-style table (Miembro, Membresia, Estado, Vence, Acciones) keeping only the name filter.
- Added per-row `Validar entrada` / `Validar salida` buttons; entry records the pressed date/time and is disabled for expired or suspended plans or while the client is inside.
- Added a `Suspendida` status to check-in, connected to the Finanzas suspend/reactivate action, and blocked suspended entries with reason "Plan suspendido".
- Added a `Revisar pago` button on expired/suspended rows (finance-permission roles only) that opens Finanzas with the Registrar pago panel auto-opened and pre-filtered by the member's name (`financeIntent` state in `App.jsx`, `initialAction`/`initialPaymentQuery`/`onInitialActionConsumed` props in `FinancialDashboard`).
- Verified in the browser preview: entry/exit flows, suspension reflection, Revisar pago navigation, intent consumption (manual Finanzas visits do not auto-open the panel), and reception role hiding Revisar pago. `npm run build` passes.
- Redesigned the "Programar clase" panel (July 6, 2026): left member picker with name search (avatar, name, email, highlighted selection), vertical divider, class form on the right, and a single `Confirmar reserva` button replacing `Crear clase`.
- Creating a class now also registers the selected member's reservation in one step via `handleCreateClassWithReservation` in `App.jsx` (replaces `handleCreateClass`); member validation (missing, suspended, expired) rejects the submit without creating the class.
- Added suspended-membership blocking to `handleReserveClass` so suspended clients cannot reserve existing classes either.
- Verified in the browser preview: member filter, no-member and expired-member rejections, and the success flow (class count, active reservations, attendee list, and form reset). `npm run build` passes.
- Added a class catalog (July 6, 2026): `classCatalog` state in `App.jsx` seeded from the demo classes, reset per workspace like plans, with `handleSaveClassTemplate` / `handleDeleteClassTemplate` (id-first update, name dedupe).
- Added to Configuracion, below "Planes registrados": a "Registrar clase"/"Editar clase" form (name, trainer, duration, capacity, room) and a "Registro de clases" table with pencil/trash actions and a delete confirmation modal, mirroring the plans UX.
- "Programar clase" now takes its Clase field from the catalog as a select; selecting a class auto-fills trainer, duration, capacity, and room (editable), with an empty-catalog hint pointing to Configuracion.
- Verified in the browser preview: seeded catalog table, Pilates registration, Funcional edit (capacity 10 to 14), Spinning deletion via modal, catalog options and auto-fill in Programar clase, and a full class-plus-reservation creation from a template. `npm run build` passes.
- Added real backend authentication (July 15, 2026, see Authentication above): `handleLogin`/`handleRegisterGym` in `App.jsx` now call the real backend for registered-gym accounts via new `frontend/src/authApi.js`; demo accounts stay local-only by design. Plaintext passwords are no longer written to `localStorage`. `AuthScreen.jsx`'s login submit is now async (was a bug risk once `onLogin` became async — fixed with a loading state on the submit button). `redeemInviteCode` was removed from `inviteCodeApi.js` (dead code — redemption now happens server-side inside `register-gym`); `validateInviteCode` is unchanged. Verified in the browser preview: demo login/logout, and graceful failure of the invite-code check when the backend is unreachable. `npm run build` passes.

In the next chat, first run:

```bash
git status --short
```

Nothing has been committed since `55f7fe0` (an earlier version of this line said `1ccaadf`, which
predates it). As of Dec 30, 2026, the working tree holds ~305 pending paths including **16 untracked EF Core migrations** (through `AddGymLogo` and `AddInjuryZonesAndModifiableExercises`), the Resend email integration (`ResendEmailSender`, `GymEmailTemplates`, `EmailDeliveryTests`), and injury-zone protection (`ContraindicationRules`, `Exercise.IsModifiable`, `MemberAssessment.InjuredZones`, `InjuryProtectionTests`). The 10 older committed migrations show as `M` purely due to LF/CRLF line endings. Run `git status --short` for the exact set. The user asked to be the one who decides when to commit, so ask first. **Note pushing to `main` deploys straight to production and runs all pending migrations**, so take a DB backup in Coolify first and set `Email__ApiKey`/`Email__From` before deploying.
