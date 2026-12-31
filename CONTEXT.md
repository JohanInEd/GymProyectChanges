# Project Context

Workspace path: `D:\Original Gym\GymProyectChanges-develop`

## Goal

Gym management SaaS with multi-tenant backend structure and a React/Tailwind admin dashboard.

## Stack

- Backend: C# ASP.NET Core Web API (net8.0), Entity Framework Core 8 + Npgsql, PostgreSQL.
- Frontend: React + Vite + Tailwind CSS.
- GitHub repo: `https://github.com/JohanInEd/GymProyectChanges.git`
- Current development branch: `main`

## Where the detail lives

This file is a short index. The full design record was split into `docs/` on Oct 18, 2026 without
changing its text. **Open only the file the task touches** — reading all of it costs ~90k tokens.
When a note says *see "Some section"*, find that title below.

- **[docs/frontend.md](docs/frontend.md)** — Run/build, deployment, main files, and every UI feature by tab.
  Sections: "Frontend"
- **[docs/backend.md](docs/backend.md)** — Controllers, entities, multi-tenancy, authentication, account lifecycle, SaaS billing rows, invite codes, PostgreSQL setup.
  Sections: "Backend"
- **[docs/testing-and-ci.md](docs/testing-and-ci.md)** — The integration suite (real Postgres, `WebApplicationFactory`), `SqlRecorder`, and the CI workflow.
  Sections: "Automated tests (added July 18, 2026)" · "CI (added July 18, 2026)"
- **[docs/accounts-and-auth.md](docs/accounts-and-auth.md)** — Registration form, login screen, account lockout, the deleted `SubscriptionController`.
  Sections: "Registration form: country, city and password (July 18, 2026)" · "Login screen: demo picker removed and failed-login message fixed (July 20, 2026)" · "Security fix: SubscriptionController deleted (July 18, 2026)" · "Account lockout: per-account brute-force protection (July 23, 2026)" · "Login screen: show/hide password (July 26, 2026)"
- **[docs/finance-and-billing.md](docs/finance-and-billing.md)** — Subscription enforcement (402), the charge at client registration, renewal dates, the Oct 11 finance tabs / pagination / duplicate-email work.
  Sections: "Subscription enforcement (added July 18, 2026)" · "The client registration now charges (July 19, 2026)" · "Client registration charge: fixed to the plan price, with an optional discount (July 20, 2026)" · "A payment renews from the day it was received (July 26, 2026)" · "Finance dashboard tabs & pagination, Registration UX, and Duplicate email prevention (Oct 11, 2026)"
- **[docs/members-checkin-inventory.md](docs/members-checkin-inventory.md)** — Duplicate-SKU fix, forgotten check-outs auto-closing, read-only membership dates, inventory pagination.
  Sections: "Data-loss fix: duplicate SKU (July 18, 2026)" · "Forgotten check-outs close themselves (July 19, 2026)" · "Membership dates are read-only in the client profile (July 20, 2026)" · "Inventory products are paginated, 10 per page (Oct 19, 2026)"
- **[docs/landing-and-branding.md](docs/landing-and-branding.md)** — Landing page at `/` and dashboard at `/app/`, legal pages, the Gym Assist rebrand, Configuracion owner labels, custom gym logos.
  Sections: "Landing page, /app/ split and legal pages (July 24, 2026)" · "Rebrand to Gym Assist (July 26, 2026)" · "Configuracion: owner labels, and the Rol field is gone (July 26, 2026)" · "Custom gym logo and login cleanup (Dec 30, 2026)"
- **[docs/training-catalogue.md](docs/training-catalogue.md)** — Machines and the exercise library: media in `bytea`, permissions, the standard library, muscle map and muscle filter, 9 contraindication zones and `IsModifiable`.
  Sections: "Training domain: machines and the exercise library (July 29, 2026)" · "Exercise image is now optional (Aug 1, 2026)" · "Gyms start with the standard exercise library (Aug 1, 2026)" · "The member sees the movement, and what it works (Aug 8, 2026)" · "The muscle filter shows a close-up, not ten identical bodies (Aug 11, 2026)" · "Nine contraindication zones and modifiable exercises (Dec 30, 2026)"
- **[docs/training-routines.md](docs/training-routines.md)** — Trainer assignment, routines (`Routine`/`RoutineExercise`), the Rutinas screen, injury-zone protection.
  Sections: "Trainer assignment block in the Classes tab (July 29, 2026)" · "Routines: the trainer assigns exercises to a member (July 29, 2026)" · "A trainer sees only their own members (Oct 18, 2026)" · "Same-period routines share one card (Nov 16, 2026)" · "Injury-zone protection in routines and assessments (Dec 30, 2026)"
- **[docs/member-app.md](docs/member-app.md)** — Gym code + client accounts, the workout screen, the training log and adherence panel, the member's machines, UI/UX fixes, the "Mi Rendimiento" dashboard, the muscle map removed from the workout card, finished exercises locking their sets.
  Sections: "Member app access: gym code + client accounts (July 29, 2026)" · "The member screen becomes a workout screen (Aug 8, 2026)" · "The training log: what the member actually did (Aug 8, 2026)" · "The member can see the gym's machines (Aug 8, 2026)" · "Fixes from the UI/UX review of the training flow (Aug 8, 2026)" · "Member performance dashboard" · "The muscle map is gone from the workout card (Nov 1, 2026)" · "A finished exercise stops the rest timer and locks its sets (Nov 1, 2026)"
- **[docs/dev-environment.md](docs/dev-environment.md)** — Local Postgres and run setup, operator scripts, backups, why PostgreSQL.
  Sections: "Local development environment (set up July 16, 2026)" · "Operator scripts" · "Backups" · "Why PostgreSQL and not SQL Server (decided July 16, 2026)"
- **[docs/roadmap.md](docs/roadmap.md)** — Known gaps and the prioritised next steps.
  Sections: "Known gaps (as of July 18, 2026)" · "Next steps, in priority order"
- **[docs/git-status-notes.md](docs/git-status-notes.md)** — What is committed, uncommitted and deployed (including the never-committed migrations).
  Sections: "Git Status Notes"

New notes go into the matching `docs/` file (one or two lines per change; git history holds the
detail). Add a line here only when a new file is created.

## How To Continue In A New Chat


Paste this instruction:

```text
Continue from D:\Original Gym\GymProyectChanges-develop. Read CONTEXT.md first, then run git status --short. Do not restart from scratch.
```

To run the stack locally, PostgreSQL must be running (`D:\pgsql\bin\pg_ctl -D D:\pgdata -l D:\pgdata\server.log start`) — it is not a Windows service and does not survive a reboot. The `backend` entry in `.claude/launch.json` (`scripts/dev-backend.ps1`) starts it by itself since Nov 18, 2026. See "Local development environment".

Two things that will otherwise waste time:

- **Stop the backend before building or running tests.** A running `dotnet run` locks
  `bin/Debug/net8.0/GymSaaS.Api.exe` and the build fails with MSB3027 "file is locked by".
- **Test data in `GymSaaS_Dev`**: `Gimnasio Alfa` and `Gimnasio Beta` (July 16),
  `Johan Gym Summit` (the user's own, Santa Marta) and `Gimnasio Cobro QA`
  (`cobro.qa@gymassist.test` / `CobroQA2026!`, created July 19 to verify the registration charge —
  it holds two throwaway members, Laura Pagada and Mario Debe, and since July 29 also the machine
  `MAQ-014` "Prensa 45 grados" in Mantenimiento, the exercise "Press banca" with a 68-byte PNG, the
  39 imported catalogue exercises, two trainer users — `diego.entrenador@gymassist.test` /
  `EntrenadorQA2026!` and `paula.entrenadora@gymassist.test` / `EntrenadoraQA2026!` — a member
  account for Laura, `laura.socia@gymassist.test` / `SociaQA2026!` with gym code `7081`, and two
  routines, all left over from verifying the training domain and the routine builder) are all real
  rows there.
  - ⚠️ **`Gimnasio Cobro QA` is past its trial** and now answers **402 on every write** (reads still
    work). That is subscription enforcement doing its job, not a bug — but it makes that gym useless
    for QA that has to create anything. Register a fresh gym instead, or extend its
    `SaasSubscription.EndDate` in Postgres.
  - `Gimnasio Animacion QA` (created Aug 8, 2026 to verify the animation and the muscle map), gym
    code **6752**, owner `anim.qa@gymassist.test` / `AnimQA2026!`, member
    `sofia.anim@gymassist.test` / `SofiaQA2026!` with a routine for that day, and two exercises —
    one with image + animation, one image-only — which is the pair that proves the play button
    appears on one and not the other. ⚠️ As of Nov 1, 2026 it is **also past its trial** (402 on
    writes), and its routine is dated Aug 8 — to see it in the member screen, move the routine's
    `StartDate`/`EndDate`/`Days` to today in Postgres and put them back afterwards.
  - Invite codes are single-use. `SMOKETEST2026` is still free; `PRUEBA002`, `PRUEBA003`,
    `COBRO2026` and `ANIMQA2026` have all been consumed. Seed more with
    `INSERT INTO "InviteCodes" ("Id","Code","IsUsed","CreatedAt") VALUES (gen_random_uuid(),'CODIGO',false,now());`
- **`dotnet ef migrations add` still drops a stray snapshot** into `backend/src/API/GymSaaS/...`.
  It happened again on July 29. Move it over the real one in
  `backend/src/Infrastructure/Persistence/Migrations/` and delete the stray tree, or the build fails
  with `CS0579`. And **read the generated migration before trusting it**: for `AddTrainingDomain` EF
  chose `false`/`0` as the defaults for two new non-nullable columns, which would have silently
  retired every existing machine.

## Latest checkpoint (Dec 30, 2026)

- **Shipped today (uncommitted on `main` at `55f7fe0`, along with earlier work since July 27 — 16 untracked migrations total):**
  1. **Custom gym logo upload & display:** `GymLogo` separate table + `AddGymLogo` migration (`ContentHash` only in normal queries); `GymLogoRules` 512 KB JPG/PNG/WebP magic-byte check; `PUT/DELETE /api/gym/logo` (`GymAdmin`); `GET /api/gym-codes/{code}/logo` with ETag/immutable cache; `GymLogo.jsx` across auth/member/staff screens; `GymLogoTests.cs`.
  2. **Transactional email via Resend:** `IEmailSender` extended with `EmailMessage` (HTML + plain text + `Idempotency-Key`); `ResendEmailSender` + `EmailOptions` (`POST /emails`, retries only on network/`429`/`5xx`, automatic fallback to `ConsoleEmailSender` when `Email:ApiKey` / `RESEND_API_KEY` is unset so tests and CI stay offline); `GymEmailTemplates.cs` (branded table-based HTML + text for gym welcome/verification with 4-digit member code & `/app` link, password reset, member access activation without plaintext passwords, and staff welcome); wired into `AuthController`, `MembersController.GrantAccess`, and `StaffController.Create`. Verified live via `dotnet user-secrets` (`Email:ApiKey`) to `johanlaro23@gmail.com` (`onboarding@resend.dev`) and `EmailDeliveryTests.cs`.
  3. **Injury-zone protection & modifiable exercises (Option A):** `ContraindicationRules` (9 zones: `cuello`, `hombro`, `codo`, `muneca`, `espalda_baja`, `cadera`, `rodilla`, `tobillo`, `pie`); `Exercise.IsModifiable` + `MemberAssessment.InjuredZones` (`AddInjuryZonesAndModifiableExercises` migration with `defaultValueSql: "'{}'::text[]"` and backward-compatible `ExerciseCatalogSync` hash so unmodified presets upgrade automatically); multi-select dropdown + removable chips in `AssessmentForm.jsx` (*Salud*), visible registered injuries card in `ClientAssessmentCard.jsx`, adaptation badge in `ClientWorkout.jsx`, automatic hiding of strict conflicting exercises + amber *Ajustable* badge in `RoutineBuilder.jsx` (notes optional), and `400 BadRequest` enforcement in `POST /api/routines`. Verified with `InjuryProtectionTests.cs` (**130/130** targeted integration tests passing, `vite build` green).
- **Before deploying to production (Coolify):**
  - Take a DB backup before pushing to `main` (`Program.cs` runs `Database.Migrate()` on startup and `AddTrainingDomain` alters `Equipment`).
  - Set `Email__ApiKey` and `Email__From` (`Gym Assist <hola@mail.gymassist.online>`) in Coolify after verifying `mail.gymassist.online` DNS records in Resend, and verify `Frontend__BaseUrl` (`https://gymassist.online/app`) and `Jwt__SigningKey`.
- **Next queued:**
  1. Surface the gym's 4-digit `code` in `Configuracion` (`adapters.js` `toGymProfile` drops `dto.code`; show + copy in `GymSetup.jsx`).
  2. Wire `?verify=` and `?reset=` query handlers + *"Olvidé mi contraseña"* UI in `AuthScreen.jsx` (`authApi.js` helpers already exist).
  3. Verify `mail.gymassist.online` in Resend so emails deliver to arbitrary recipients (not just the Resend account owner).
