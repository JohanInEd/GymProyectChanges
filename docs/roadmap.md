# Roadmap

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Known gaps (as of July 18, 2026)

- **Product sales (POS) are not implemented.** The Inventario tab says "Registra productos vendidos en la recepcion" and shows inventory value, but nothing records a sale. Needs `Sale`/`SaleItem` entities, stock decrement on sale, and the sale feeding Finanzas income. The user's SQL Server design (`ETVentas`/`ETDetalleVentas`) modelled this; it was deliberately deferred.
- ~~**No real email provider.**~~ — **backend wired Dec 30, 2026:** `ResendEmailSender` sends over Resend's REST API when `Email:ApiKey` (or `RESEND_API_KEY`) is configured and falls back to `ConsoleEmailSender` when unset (tests/CI stay offline); branded templates live in `GymEmailTemplates.cs`. Still pending before sending to arbitrary users in prod: verify `mail.gymassist.online` in Resend and set `Email__ApiKey`/`Email__From` in Coolify.
- **Frontend does not consume the `?reset=` / `?verify=` links** the backend emails (nor has the *"Olvidé mi contraseña"* UI in `AuthScreen.jsx`).
- **Production backups are NOT configured yet** on Coolify, and there is no monitoring/alerting. A backup *tool* exists and is verified (see Backups below), but nothing is scheduled against the production database. Do this before any real gym puts data in.
- `FinanceController.GetSummary` returns **all** paid payments and expenses (not truncated) because the frontend derives analytics and per-category totals from those lists; a `Take(n)` would silently skew them. This will need pagination or server-side aggregation as data grows.
- No admin/super-user surface: invite codes and SaaS invoices are inserted straight into Postgres by the operator. There is also no super-user *concept*: `User.Role` is per-tenant (Owner/Admin/Reception/Trainer), so there is no principal that legitimately spans gyms.
- ~~**Members cannot see a routine or a meal plan**~~ — **routines shipped July 29, 2026** and the
  **meal plan Aug 5, 2026** (see "Routines" and the nutrition note there): the member's screen shows
  what they have to train and what they have to eat today. The member still has no browse screen for
  the machine and exercise catalogues, even though the endpoints already grant them read access.
- ~~**No trainer-facing adherence view**~~ — **shipped Aug 8, 2026** (see "The trainer's side" inside
  "The training log"): `GET /api/routines/adherence` and `AdherencePanel.jsx` at the top of the
  Rutinas tab, sorted worst first. What it still cannot show is *how much* was lifted — no screen
  collects weight or reps yet, which is the next item in the priority list.
- ~~**Trainer assignment does not persist**~~ — **fixed July 29, 2026** (see "Routines"):
  `Members.TrainerId` is a real column, the six `Entrenador N` labels became the gym's actual
  `Role.Trainer` users, and the assignment survives a refresh.

Found July 18, 2026 while simulating a real gym (12 clients, 27 payments, attendance, classes, inventory, operations) and then exercising every create/edit/delete path:

- ~~**"Cartera por cobrar" can never be populated.**~~ — **partly fixed July 19, 2026**: registering a client can now create a `Pending` payment (see "The client registration now charges"). What is still missing is recording a debt *after* enrolment: `FinanceController.RegisterPayment` still hard-codes `Status = PaymentStatus.Paid`, so an unpaid **renewal** has no way to be registered. Needs a flag on that endpoint.
- ~~**A backdated payment grants extra days.**~~ — **fixed July 26, 2026**, see "A payment renews from the day it was received" below.
- ~~Registering a product with an existing SKU silently overwrote that product~~ — **fixed the same day**, see below.
- The 6-month chart's "users" line counts members by `CreatedAt`, so imported or newly seeded members all land in the current month and history reads as zero. Correct for a gym that grows over time; misleading if data is ever migrated in.

Verified working correctly in that same pass (45 checks, all green once the test's own errors were corrected): check-in/check-out full cycle including re-entry after exit and 409 on double entry or exit-without-entry; expired and suspended members blocked with the right reason and the blocked attempt logged; class capacity enforced with 409 and a cancellation freeing the slot; deleting a plan that is in use hides it without breaking existing memberships; deleting a member keeps their payment history in the revenue totals.

Other notes:

- 🔴 **`Jwt:SigningKey` in the committed `appsettings.json` is the placeholder `REPLACE_WITH_A_STRONG_RANDOM_SECRET_AT_LEAST_32_CHARS_LONG`, and this repo is public.** If Coolify does not override `Jwt__SigningKey` with a real random secret, production signs tokens with a string anyone can read on GitHub — which means anyone can forge a token for any gym and every tenant-isolation guarantee becomes decorative. The app starts fine with the placeholder (it is 52 chars, so it passes validation), so there is **no visible symptom**. Verify this in Coolify before anything else.
- ~~The trial is stored but never enforced~~ — **fixed July 18, 2026, see "Subscription enforcement" below.** `ApprovalStatus` and email verification are still *not* enforced (deliberately: a pilot gym must work immediately).
- **No health-check endpoint** (`/health`), so Coolify has nothing to probe and no way to restart a wedged container.
- ~~Stale UI copy on the registration screen ("Demo local: la verificacion de correo y la aprobacion se simulan hasta conectar el backend")~~ — **removed July 18, 2026** when that form was rewritten.

Important backend note:

- `GymSaaS.Api.csproj` and `Program.cs` are committed; `dotnet build` succeeds with 0 errors after the PostgreSQL switch.
- `dotnet run --project backend/src/API/GymSaaS.Api.csproj` starts Kestrel successfully, but DB-backed endpoints (e.g. `/api/check-ins/recent`) return 500 without a reachable PostgreSQL server at the `DefaultConnection` string.
- As of July 16, 2026 **every business feature of a real gym goes through the backend** (see the two-mode note under Frontend). A missing database now blocks real gyms entirely; demo accounts still work offline.
- EF Core migrations under `backend/src/Infrastructure/Persistence/Migrations/`: **26 total** (10 committed up to `AddUserLoginLockout`, **16 untracked** from `AddProgressRecordArmAndLeg` onward, ending with `AddGymLogo` and `AddInjuryZonesAndModifiableExercises`). `Program.cs` runs `dbContext.Database.Migrate()` at startup so deploying to `main` applies pending migrations automatically — **take a DB backup before pushing**, because `AddTrainingDomain` alters `Equipment`.
- **EF tooling quirk to know about:** `dotnet ef migrations add` with `--output-dir ../Infrastructure/Persistence/Migrations --namespace GymSaaS.Infrastructure.Persistence.Migrations` writes the migration to the right place but drops an **extra `GymSaaSDbContextModelSnapshot.cs` into `backend/src/API/GymSaaS/Infrastructure/Persistence/Migrations/`**. Two snapshots = `CS0579 Duplicate 'DbContext' attribute` and the build breaks. After every `migrations add`, copy that stray snapshot over `backend/src/Infrastructure/Persistence/Migrations/GymSaaSDbContextModelSnapshot.cs` and delete the stray `backend/src/API/GymSaaS/` folder.
- **Verified end-to-end against a real PostgreSQL on July 16, 2026** (this replaces the earlier "not verified" caveat). Against the local Postgres described above: all 7 migrations applied cleanly (22 tables; the Postgres-syntax filtered unique index on `Attendances` created correctly), and a 33-check integration suite passed 33/33:
  - **Multi-tenant isolation** — two gyms (Alfa, Beta) registered through the real API. Beta sees none of Alfa's members/plans/products/revenue, and — the important part — direct **cross-tenant access by id** (edit, delete, suspend, check-in, stock update using Alfa's exact ids) all return **404**, with Alfa's data left intact. The isolation comes from the `HasQueryFilter` on every `ITenantScoped` entity plus the `tenant_id` JWT claim via `ClaimsTenantProvider`.
  - Clean workspace (a new gym starts empty), real persistence (a payment shows in that gym's revenue and not the other's), duplicate check-in blocked by the filtered unique index (409), single-use invite codes (409 on reuse), `401` without a token, and the SaaS trial subscription created at registration with the chosen plan.
  - **Browser end-to-end:** logged into the frontend as a real Postgres-backed gym, saw its data, **hard-refreshed the page, and stayed logged in with the data intact** — the exact behaviour that was broken before.
  - That test script lived in a temp scratchpad and was lost. **It has since been re-created as a permanent suite** — see "Automated tests" above.
- **Re-verified in the browser on July 18, 2026** against the real backend and local Postgres, on a freshly registered gym: invite gate rejects an invalid code and accepts a valid one; registration creates the gym in Postgres with the chosen plan (`starter`), `ApprovalStatus = Pending` and a 14-day trial; clean workspace; plan and client creation persist; **hard refresh keeps both session and data**; no console errors; logout clean; demo accounts unaffected.
- **Still not deployed.** The Coolify deployment still runs the pre-July-16 code. (The work itself *is* committed now — see Git Status Notes.)
- Deployment: a self-hosted Coolify instance ("Back-end Server") has this repo's `backend/` wired up as a Dockerfile-based application (Base Directory `/backend`, Ports Exposes `8080`), plus a separate PostgreSQL database resource, both running as of July 13, 2026. The real connection string/credentials live only in Coolify's Environment Variables for that app, never in this repo (the GitHub repo is public).
- Verified live end-to-end on July 13, 2026: the migration applied automatically on deploy (all tables + indexes created, including the Postgres-syntax filtered unique index on `Attendances`), and `/api/check-ins/recent` returns `200 []` with a tenant header.
- Domain: `https://gymassist.online` was reassigned to the frontend app (see Frontend > Deployment), so the backend now runs on Coolify's auto-generated domain, currently `http://rtd0nqdvy8gwlo6zwwrtigtr.67.207.90.99.sslip.io`. No DNS wildcard exists for `*.gymassist.online` (confirmed via `nslookup`), so a subdomain like `api.gymassist.online` would need an A record added at the registrar before it could be used here.

## Next steps, in priority order

**Before any real gym touches this:**

1. 🔴 **Set a real `Jwt__SigningKey` in Coolify.** The committed placeholder is public on GitHub; if production is still using it, anyone can forge a token for any gym. No visible symptom — you have to go and look. Changing it logs everyone out once, which is fine.
2. **Database backups on Coolify** (schedule + off-site + retention, then *test a restore*). Take a manual backup immediately before the first deploy of the July 16 migrations.
3. **Deploy pre-flight** — confirm `VITE_API_BASE_URL` is marked *Available at Buildtime* (since July 16 the whole frontend depends on it, not just the invite check), `Cors:AllowedOrigins` includes `https://gymassist.online`, `Frontend:BaseUrl` is right, and invite codes exist in the production database (there is no endpoint to mint them). Then deploy and watch the migration log. **Count the unapplied migrations against production before you go** — this line has said "12" since July and is now wrong; **eight have never even been committed** (`AddProgressRecordArmAndLeg` onward, see Git Status Notes). The ones that need care: `AddGymCodeAndClientAccounts` (backfills a code for every existing gym), `AddTrainingDomain` (alters `Equipment` and drops its unused shadow `GymId` column) and `AddExerciseMuscleDetail` (four columns on `Exercises`, three defaults hand-corrected). `AddRoutines`, `AddRoutineDays`, `AddMealPlans` and `AddWorkoutSets` are the harmless ones — new tables or nullable columns. Back up first, and read "Training domain" and "The member sees the movement" for what those hand-corrected defaults protect.

**To be able to run a real pilot:**

4. **Pick and wire a real email provider** *and* **make the frontend read `?reset=` / `?verify=`** — these are one job, neither works without the other. Until then a customer who forgets their password is locked out permanently and you fix it by hand in the database.
5. **Monitoring/alerting + a `/health` endpoint**, so you learn about an outage before a customer calls.

**To be able to charge:**

6. ~~Enforce the trial and the subscription status~~ — **done July 18, 2026** (see Subscription enforcement). What is still missing is the *collection* side: invoices are inserted into Postgres by hand, there is no card charging and no dunning.
7. **Operator surface** for invite codes and invoices (needs a super-user concept, which does not exist yet — `User.Role` is per-tenant). Note this is the one feature that deliberately crosses tenants, so it needs its own policy and its own tests.

**Product debt:**

8. **Product sales (POS)** — the Inventario tab promises it and nothing implements it.
9. Pagination / server-side aggregation for `FinanceController.GetSummary`.
10. Delete the dead `DashboardController`, and fix the stale registration-screen copy about the backend not being connected.
11. ~~**Persist trainer assignment**~~ — **done July 29, 2026** (see "Routines"). What is left on this thread: a member can still only have **one** trainer (`Members.TrainerId` is a column, not a join table), and no screen shows a trainer their own caseload outside the Rutinas filter.

**Untested code, which is its own kind of debt** (the suite is 219 and CI runs it on every push):

- `GET /api/me/routines/history` (Aug 8, 2026) was verified by hand but has no automated test. The
  three worth pinning are the 90-day window, the clamping of `?days=`, and that a staff token gets
  403. `ClientAccountTests` already holds the client-session and routine helpers.
- `MuscleRules` (Aug 8, 2026) has no unit test at all. Worth pinning: `GroupOf` is total, the
  `DefaultsFor` fallback fires when the list is empty, and a muscle declared both primary and
  secondary is stripped from the secondary list.
- The **nullable-means-keep** rule in `ExercisesController.ParsedForm` is the one that most deserves
  a test: it is what stops an edit from a screen that does not know the new fields wiping them, it
  was verified only by hand, and a future refactor that "tidies" those nullables back into plain
  lists would restore the data loss with no test turning red.

**The `especificacion-gimnasio.md` plan, where it stands:**

12. ✅ MVP #1 — multi-tenant, gym code, role auth (July 29, see "Member app access").
13. ✅ MVP #4–5 — exercise library and machines (July 29, see "Training domain").
14. ✅ Modules 6 and 8.2 — the trainer↔client relation and the routine builder with the
    day/week/month scopes (July 29, see "Routines"). What is **not** built from those modules:
    `plantillas_rutina` (templates), the fortnight view, and §7's deterministic generator — the
    inputs it needs (`MovementPattern`, `IsCompound`, `MinimumLevel`) are already captured.
15. ✅ **Training records** (§4.6) — **the write half shipped Aug 8, 2026** (see "The training log"):
    `WorkoutSet` records every series the member completes, server-side, with weight and reps columns
    already in place. ✅ **Nutrition** (§4.5) shipped Aug 5, 2026.
16. ✅ **The trainer's adherence view** — shipped Aug 8, 2026 (see "The trainer's side"):
    `GET /api/routines/adherence` and `AdherencePanel.jsx` at the top of the Rutinas tab.
 17. ✅ **The member can watch the movement and see what it works** — Aug 8, 2026, see "The member
    sees the movement, and what it works". The animation now reaches the phone (it never did before)
    and every exercise has a muscle map, including the 434 rows that predate the feature.
18. ✅ **Member performance dashboard ("Mi Rendimiento")** — Oct 4, 2026, see "Member performance
    dashboard": routine grouping by day, top-tab navigation, `GET /api/me/metrics`, KPIs, weight
    chart, day selector with status badges, exercise completion pills, and duration in minutes.
19. **Next:** collecting **weight and reps** in the workout screen — the columns and the endpoint
    already take them, so this is UI only, and it is what turns the log into personal records and
    progression charts. Then, in rough order of what a gym would notice:
    - **The form UI for the new exercise fields** (muscles, steps, category). The API takes them and
      nothing can set them from a screen, so the maps stay at the coarse fallback forever.
    - **Routine editing.** There is still no edit endpoint: fixing a typo means deleting the routine
      and building it again. This is the friction a trainer hits first and every day.
    - **Routine templates** (`plantillas_rutina`) — a trainer still builds every routine from
      scratch, which is painful to watch in a demo.
    - **Nutrition adherence** — the member can read the meal plan and cannot tick anything off, so
      the training half is measurable and the eating half is not.
    - **Media angle and model** on `ExerciseMedia`, which must land *before* any demo footage is
      produced, or it gets shot twice.
    - Per-trainer seat limits and the waiting list (module 8), which needs no new domain — just
      counters over the relation that already exists.
    - A member can still only have **one** trainer (`Members.TrainerId` is a column, not a join
      table).
