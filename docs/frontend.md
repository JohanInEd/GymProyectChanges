# Frontend

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Frontend

Location: `frontend/`

Run locally:

```bash
cd frontend
npm install
npm run dev
```

Default local URL: `http://localhost:5173`

Build:

```bash
npm run build
```

The frontend has been validated with `npm run build`.
The development server was also validated with an HTTP 200 response on June 11, 2026.

Deployment:

- 🔴 **`frontend/Dockerfile` and `frontend/nginx.conf` were DELETED on July 24, 2026.** The web tier is now one image built from the **repo root** that serves the landing page at `/` and this dashboard at `/app/` — see "Landing page, /app/ split and legal pages" below. **Coolify's "Front-end Server" Base Directory must change from `/frontend` to `/`** or the next deploy fails. They were deleted rather than left behind on purpose: with `base: "/app/"` now set in `frontend/vite.config.js`, the old Dockerfile would have built a *silently broken* image (assets emitted at `/app/assets/` but served from the root) — a failed build is a much better outcome than a white screen in production.
- `frontend/.dockerignore` excludes `node_modules`, `dist`, `.git`, env files.
- `VITE_API_BASE_URL` **is required at build time** (Vite bakes `import.meta.env.VITE_*` in at `npm run build`, not at runtime). Since July 16, 2026 the whole app depends on it, not just the invite-code check — without it a real gym cannot load any data. Locally it comes from `frontend/.env.local`; in Coolify it must be set and marked **Available at Buildtime**.
- There is still no router — the app switches views via in-memory tab state, not URL routes. That is why the emailed password-reset / verification links use query params (`/?reset=...`), which the frontend does not read yet. Since July 24, 2026 those links are built from `Frontend:BaseUrl = https://gymassist.online/app`, so they resolve to `/app/?reset=...`.
- Verified locally (no Docker available in this dev environment): `npm ci` and `npm run build` both succeed. Since July 24, 2026 `dist/index.html` points at **`/app/assets/...`** (not `/assets/...`), because `vite.config.js` sets `base: "/app/"`.
- In Coolify this is deployed as its own application ("Front-end Server", Dockerfile build pack, Ports Exposes `80`), separate from the backend app, per the "keep it separate" decision. **Base Directory is `/frontend` and must become `/`** — see the deleted-Dockerfile note above.
- Deployed and verified live at `https://gymassist.online` (the apex domain; moved here from the backend app on July 13, 2026). Since July 24, 2026 the apex serves the **landing page**; the dashboard moved to `https://gymassist.online/app/`.
- Requires a `VITE_API_BASE_URL` environment variable in Coolify marked **Available at Buildtime** (Vite bakes `import.meta.env.VITE_*` values in at `npm run build` time, not runtime), set to the backend app's URL. Without it, `inviteCodeApi.js` calls fail gracefully (relative-path fetch, shows a network-error message) rather than crashing.

Main files:

- `frontend/src/App.jsx`
- `frontend/src/auth.js`
- `frontend/src/apiClient.js` (added July 16, 2026 — shared fetch wrapper: base URL, `Authorization: Bearer`, plain-string error handling, 401 -> logout hook)
- `frontend/src/session.js` (added July 16, 2026 — persists `{token, user}` in `localStorage` under `gymflow-session`)
- `frontend/src/gymApi.js` (added July 16, 2026 — every business endpoint, grouped per feature. Gained `machinesApi` and `exercisesApi` on July 29, 2026; `apiClient.js` gained `postForm`/`putForm` for multipart and `blob` for the authenticated media fetch)
- `frontend/src/adapters.js` (added July 16, 2026 — maps API DTOs onto the shapes the components already consume, so components needed no changes)
- `frontend/src/authApi.js`
- `frontend/src/locations.js` (added July 18, 2026 — 16 countries with flags and ~270 cities, plus `getCitiesForCountry`. Deliberately scoped to Latin America + Spain + the US; extend here, no component changes needed)
- `frontend/src/passwordStrength.js` (added July 18, 2026 — the 5 rules, a 0-4 score and a common-password list)
- `frontend/src/dates.js` (added Aug 8, 2026 — `formatDate`, `formatDayLabel` and `todayIso`. They were copied into every screen that shows a `DateOnly`; one home because the bug they avoid is subtle and reappears on its own — `new Date("2026-08-19")` is midnight **UTC**, which west of Greenwich prints the day before)
- `frontend/src/workoutSession.js` (added Aug 8, 2026 — what the member has ticked off today. Backed by `WorkoutSets` on the server since Aug 8, 2026; `localStorage` stayed on as a cache so the screen never waits on gym wifi between sets. See "The training log")
- `frontend/src/sound.js` (added Aug 8, 2026 — the synthesised chime on finishing an exercise, and its mute preference)
- `frontend/src/exerciseHistory.js` (added Aug 8, 2026 — flattens assigned routines into training days and filters them by muscle group)
- `frontend/src/components/SearchableSelect.jsx` (added July 18, 2026 — filterable combobox: type to filter, keyboard navigation, accent-insensitive matching, disabled state)
- `frontend/src/inviteCodeApi.js`
- `frontend/src/main.jsx`
- `frontend/src/index.css`
- `frontend/tailwind.config.js`
- `frontend/.env.local` (gitignored; local dev only: `VITE_API_BASE_URL=http://localhost:5080`)
- `frontend/src/components/AccessManagement.jsx`
- `frontend/src/components/AnalyticsDashboard.jsx`
- `frontend/src/components/AuthScreen.jsx`
- `frontend/src/components/ClassSchedule.jsx`
- `frontend/src/components/ClientForm.jsx` (gained duplicate email validation and error feedback on Oct 11, 2026)
- `frontend/src/components/ClientHome.jsx` (the member's own screen — rewritten Aug 8, 2026)
- `frontend/src/components/ClientWorkout.jsx` (added Aug 8, 2026 — today's training: set buttons, rest timer, session ring)
- `frontend/src/components/ClientExerciseHistory.jsx` (added Aug 8, 2026 — the history with its filter by body part)
- `frontend/src/components/ClientMachines.jsx` (added Aug 8, 2026 — the gym's machine catalogue for
  the member: grouped by zone, filterable, folded by default. No new endpoint — `GET /api/machines`
  was already open to the `Client` role. See "The member can see the gym's machines")
- `frontend/src/components/MuscleMap.jsx` (added Aug 8, 2026 — the front/back body map, inline SVG
  painted from the exercise's muscle lists. No files, no storage and no licence; it falls back to the
  coarse muscle group, so every exercise has a map with no data migration. See "The member sees the
  movement, and what it works". Redrawn with curves on Aug 11, 2026, and it now also exports
  `focusViewBox`, the close-up crop used by the library filter — see "The muscle filter shows a
  close-up")
- `frontend/src/components/MuscleGroupFilter.jsx` (the drawn filter of the exercise library: one
  tile per muscle group, each a close-up of its own zone. Rebuilt Aug 11, 2026)
- `frontend/src/components/CheckInDashboard.jsx`
- `frontend/src/components/FinancialDashboard.jsx` (gained dedicated "Historial de gastos" tab, 10-item pagination on payments & expenses, 5-item cap on overview on Oct 11, 2026)
- `frontend/src/components/GymSetup.jsx`
- `frontend/src/components/InviteCodeGate.jsx`
- `frontend/src/components/MemberDetail.jsx`
- `frontend/src/components/MemberProgress.jsx`
- `frontend/src/components/MembersTable.jsx` (gained status filter fix, "Suspendidas" filter, and 10-item pagination with Previous/Next controls on Oct 11, 2026)
- `frontend/src/components/MembershipAlert.jsx`
- `frontend/src/components/MembershipCalendar.jsx`
- `frontend/src/components/OperationsDashboard.jsx`
- `frontend/src/components/Tabs.jsx`
- `frontend/src/components/ClientMetricsDashboard.jsx` (added Oct 4, 2026 — the member's "Mi Rendimiento"
  dashboard: KPI cards, weight-trend SVG chart, day-by-day selector with status badges, exercise
  breakdown with minutes elapsed and set completion pills, and a 30-day activity bar chart. See
  "Member performance dashboard".)
- `frontend/src/clientApi.js` (gained `fetchClientMetrics(days?)` on Oct 4, 2026 — calls
  `GET /api/me/metrics`)

Current UI features:

- Public gym registration from the authentication screen, gated by a one-time-use invite code (added July 13, 2026):
  - Clicking "Registrar gimnasio" shows `InviteCodeGate` first, not the registration form directly.
  - The gate calls the real backend (`POST /api/invite-codes/validate`, `frontend/src/inviteCodeApi.js`) — this is the first real (non-mock) backend call from the frontend. Requires `VITE_API_BASE_URL` set at Docker build time (see Deployment below); without it the check always fails gracefully with a network-error message.
  - If the page loads with a `?code=XYZ` query param, `AuthScreen` starts directly in the code-gate mode and auto-validates immediately, so a shared invite link passes through with no typing required. Otherwise the user enters a code manually.
  - Once validated, the code is held in memory (not yet marked used) and the existing gym/owner registration form appears.
  - The code is only actually consumed on final submit: `handleRegisterGym` in `App.jsx` calls `POST /api/auth/register-gym` (added July 15, 2026 — see Authentication below), which redeems the code, creates a real `Gym` + owner `User` row in Postgres, and returns a JWT in one atomic transaction; if redemption fails (already used, invalid) or the owner email is already taken, registration is aborted with an error and nothing is created. An abandoned code-gate attempt (validated but never submitted) does not burn the code. The standalone `POST /api/invite-codes/redeem` endpoint (see Invite codes below) still exists but is no longer called directly by the frontend.
  - Backend invite codes are a standalone, non-tenant-scoped entity (`InviteCode`: Code, IsUsed, CreatedAt, UsedAt) since they must be checkable before any tenant/gym exists.
- New gym onboarding includes:
  - Gym name.
  - **Country and city, both filterable dropdowns** (rewritten July 18, 2026 — see "Registration form" below).
  - Owner name, email, phone, and password with **live strength and match feedback**.
  - Initial SaaS plan selection.
  - Terms acceptance.
  - Automatic creation of the first user with the `Owner` role.
  - A clean tenant workspace that does not inherit demo gym data.
  - A 14-day trial with pending approval and pending email verification status.
  - Tenant registration and owner login persistence in `localStorage` under `gymflow-registered-gyms`.
  - Tenant-filtered user management so one gym cannot see another gym's users.
- **The app now runs in two modes (July 16, 2026 — this is the single most important thing to know about `App.jsx`):**
  - **Real gym (token-backed).** `const isBackendSession = Boolean(authToken)`. Every business feature reads and writes through the API and persists in PostgreSQL. Data survives refreshes and is shared across staff and devices. A newly registered gym starts empty (the clean workspace is now real: no rows yet, so nothing shows).
  - **Demo accounts (local-only).** The four "Cuentas demo" (password `Demo123!`) are in-memory mock data, no backend rows, lost on refresh — a deliberate shortcut. `handleLogin` checks the local mock `users` array first (any entry with a `password` field) and only falls through to the real backend for accounts without one. **(July 20, 2026: the one-click demo picker was removed from the login screen — see "Login screen: demo picker removed" below — but this login path is unchanged; a demo account still works by typing its email and `Demo123!`.)**
  - Every handler in `App.jsx` branches on `isBackendSession`: the backend path calls `gymApi`, then re-fetches via a `refreshX()` helper; the `else` path keeps the original local mock logic untouched.
- Before July 16, 2026 all business data lived only in React `useState` seeded from demo constants and was lost on every page refresh. That is no longer true for real gyms — this was the main blocker to piloting.
- Registered-gym login and registration use real backend authentication (see Authentication below): hashed passwords, a real `Gym`/`User` row in Postgres, and a JWT session. Approval status, email verification, trial and the subscription plan chosen at registration are **now real backend state** too (see SaaS billing below) — they are no longer `localStorage` mock bookkeeping.
- **Session survives refresh** (July 16, 2026): `session.js` stores `{token, user}` in `localStorage`; on load `App.jsx` restores it, re-validates the token against `GET /api/auth/me` before trusting it, and shows a brief "Restaurando sesion..." screen meanwhile. A 401 from the API while a session token is held clears the session and logs out cleanly (July 20, 2026: a 401 during login, with no token, is treated as bad credentials instead — see "Login screen: demo picker removed and failed-login message fixed"). Demo sessions are deliberately **not** persisted (no token).
- API failures surface in a dismissible red banner (`apiError` state + `reportApiError`), so writes rejected by the backend never fail silently.
- Local demo authentication screen with active/inactive user validation.
- The login password field has a show/hide toggle (added July 26, 2026), matching the one the gym
  registration form already had.
- Role-based navigation and action permissions:
  - Owner: full access, including user management.
  - Administrator: finance, analytics, clients, check-in, memberships, progress, classes, operations, and gym setup.
  - Reception: clients, check-in, memberships, and class reservations.
  - Trainer: read-only client access plus progress tracking, class scheduling, and reservations.
- User management includes:
  - Creating users with a role and temporary password.
  - Activating and deactivating accounts.
  - Permission summaries per role.
  - Protection against deactivating the current user.
- Demo accounts use password `Demo123!` (local-only, see above — not a real backend account). **The one-click demo picker was removed from the login screen on July 20, 2026; demo login now requires typing the email and this password.**
- Classes tab includes:
  - A "Programar clase" panel with a member picker on the left (name search, avatar, name, email, single selection) and the class form on the right (trainer, date, time, duration, capacity, room), separated by a vertical divider.
  - The Clase field is a select fed by the class catalog; choosing one auto-fills trainer, duration, capacity, and room (all still editable), while date and time stay manual.
  - When the catalog is empty the select shows "Sin clases registradas" and a hint pointing to "Registrar clase" below.
  - **"Registrar clase" + "Registro de clases"** (`ClassCatalogManager.jsx`) sit at the bottom of the tab, owner/admin only. Moved here from Configuracion on Oct 31, 2026 — the catalog is only used by "Programar clase", so it now lives next to it. Configuracion keeps gym data and plans.
  - The panel's single `Confirmar reserva` action creates the class and registers the selected member's reservation in one step (`onCreateClassWithReservation`); no class is created if the member validation fails.
  - Client reservations into existing classes from the side "Reservar cupo" panel.
  - Duplicate-reservation prevention.
  - Capacity enforcement.
  - Expired-membership and suspended-membership blocking.
  - Reservation cancellation and attendee lists.
- Progress section of the member profile (was the Progreso tab until Oct 31, 2026) includes:
  - Per-member dated body measurement history.
  - Weight and waist trend charts.
  - Current weight, waist, body-fat, and active-goal metrics.
  - Body weight, chest, waist, hip, and body-fat registration.
  - Goals with target values, dates, units, and completion status.
  - Trainer notes with author and timestamp.
  - New measurements update the member's current body metrics.
  - Owners, administrators, and trainers can edit progress data.
  - Reception does not have access to progress health data.
- Analytics tab includes:
  - Six-month and twelve-month analysis periods.
  - Estimated retention and churn from current membership status.
  - Monthly new-member versus expired-membership comparison.
  - Average payment ticket.
  - Revenue grouped by plan.
  - Revenue grouped by payment method.
  - Gym attendance grouped by hour with peak-hour detection.
  - Automatically generated business insights.
  - Analytics access is limited to owners and administrators.
  - Retention and churn remain estimates until the backend stores explicit cancellation events.
- Operations tab includes:
  - Monthly expense budgets by category.
  - Budget utilization indicators.
  - Finance expense registrations automatically update matching operational budgets.
  - Equipment inventory, maintenance dates, and operational status.
  - Staff shift scheduling and commissions.
- Dark mode / light mode toggle in the header.
  - Uses Tailwind class-based dark mode (`darkMode: "class"`).
  - Stores the selected theme in `localStorage` under `gym-theme`.
  - Applies the `dark` class to `document.documentElement`.
- Permission-aware tabs: `Finanzas`, `Registro`, `Check-in`, `Clases`, `Inventario`, `Maquinas`, `Ejercicios`, `Rutinas`, `Operaciones`, `Configuracion`, and `Usuarios`.
- **Oct 31, 2026: the `Miembros` (membership) and `Progreso` tabs are gone.** Both now live in one member profile under the table in Registro → "Usuarios registrados" (for trainers, "Mis miembros"); clicking a row selects the member and scrolls to it. Owner/admin switch between two sections, **Membresia** (`MemberDetail`: data, dates, calendar, app access) and **Progreso** (`MemberProgress`: measurements, goals, notes, history). Reception has no `progress` permission and sees only Membresia; trainers have no `membership` permission and see only Progreso, without the switch. Both permissions stay and now gate those sections (plus the app-access button and the notification bell, which opens Membresia). ClientForm's "Ir a progreso" opens the new member in the Progreso section.
- **Oct 31, 2026: trainer assignment moved from Clases to Registro.** The bulk "Asignacion de entrenadores" block is now `TrainerAssignment.jsx`, the third Registro section ("Asignar entrenadores", owner/admin only, GymAdmin policy). The member profile (Membresia) shows the trainer and lets owner/admin change or clear it with a select that saves on change (reception only sees the name). "Usuarios registrados" has an Entrenador column with a filter (Todos / Sin entrenador / each trainer that has members); hidden in the trainer's own list. Assigning a trainer is deliberately **not** part of "Nuevo registro": at sign-up it is not yet known (depends on the plan and on trainer capacity). All of it reuses `POST /api/members/trainer`; no backend change.
- **Oct 31, 2026: the `Analitica` tab is now the "Analisis" section of Finanzas** (fourth sub-tab after Resumen general, Historial de pagos, Historial de gastos). `AnalyticsDashboard` is rendered unchanged from `FinancialDashboard`, which now also receives `attendanceLogs`. Same audience (owner/admin) and the same payment list, so nothing is lost; the `analytics` permission was removed from `auth.js`. Analisis still has its own 6/12-month selector, separate from the Resumen chart range. Still open: member metrics (retention, joins vs expirations) belong in a future at-risk panel and the peak hour in Check-in. **Fixed the same day:** "Altas vs. vencimientos" counted joins by the current subscription's `StartDate`, which a lapsed renewal moves to the payment day (FinanceController), so every returning member showed up as a new join in the month they came back (2 of 19 members in Johan Gym Summit). `MemberDto` now carries `JoinedAt` (`Members.CreatedAt`, no migration) and the chart counts joins by it, in local time; `startDate` is only the fallback for demo accounts. Pinned by `Renewing_a_lapsed_membership_moves_the_start_date_but_not_the_join_date` in `PaymentRenewalDateTests`.
- Maquinas and Ejercicios tabs (added July 29, 2026 — see "Training domain"): the machine inventory
  with codigo interno / zona / unidades / estado and a printable label, and the exercise library with
  optional image and animation (image made optional Aug 1, 2026), machine association and the HU-14 "Maquina no disponible"
  badge. `auth.js` gained the `machines` and `exercises` permissions plus `canManageMachines` /
  `canAuthorExercises`, which mirror the backend policies — **that list is navigation, not security**;
  the server decides.
- Inventory tab includes:
  - Product catalog with SKU, name, category, sale price, current stock, and minimum stock.
  - Product search and category filtering.
  - Summary metrics for registered products, available units, inventory value, and low-stock products.
  - Low-stock alerts based on each product's configured minimum.
  - Owners and administrators can add, edit, and remove products.
  - Reception can view products and only adjust stock quantities.
  - Trainers do not have access to inventory.
- Finance tab includes:
  - Current-month income, expenses, net profit, and outstanding receivables.
  - Six-month combined chart with income, expenses, and registered-user count.
  - Grouped income/expense bars use a monetary scale.
  - Registered users use a separate line scale.
  - Outstanding receivables list with due dates and overdue days.
  - Quick action to register a payment.
  - Quick action to register a categorized expense.
  - Expense categories: Infrastructure, Machinery, and Services.
  - Expenses include description, amount, date, payment method, and optional provider.
  - Category summary cards show the accumulated amount for each expense category.
  - CSV finance report download, as the rightmost card in the "Acciones rapidas" row (Registrar pago, Registrar gasto, Descargar reporte).
  - The downloaded report is now only a single "Base de datos" ledger sheet (the "Resumen financiero" and "Cuentas por cobrar" sections were removed) with columns Fecha (DD/MM/YYYY), Mes, Año, Hora, Categoria, Concepto, Descripcion, Plan, Fecha limite, Monto, Medio de pago, Proveedor, combining every registered payment ("Pago", concepto = member name, Plan/Fecha limite from the matching member's current plan and endDate, Descripcion/Proveedor blank) and expense ("Gasto", concepto = expense category, Plan/Fecha limite blank, Descripcion/Proveedor = the expense's saved values if any), sorted newest first.
  - Registering a payment updates income, payment count, recent payments, the chart, and matching receivables.
  - The "Pagos recientes" table only lists payments with status other than Pending; pending/unpaid amounts are tracked exclusively in "Cartera por cobrar".
  - The "Fecha" column in both "Pagos recientes" and "Gastos recientes" tables shows a simple DD/MM/YYYY date (no time, no month name); `formatDateTime` was replaced by `formatDateSimple`.
  - The "Cartera pendiente" summary card uses the amber/warning tone (instead of red/negative) when there is a pending balance.
  - The "Utilidad neta" summary card uses a new sky-blue "info" tone (instead of emerald/green) when profit is non-negative; still falls back to the rose/negative tone when profit is negative.
  - The four summary MetricCards (Ingresos, Gastos, Utilidad neta, Cartera pendiente) now also show a colored top accent bar on hover, matching each card's tone (same color as its value text), in addition to the existing lift/shadow hover effect.
  - **At rest the four cards are neutral** (July 29, 2026): all of them carry the same gray drop shadow (`shadow-slate-500/25`, `slate-950/60` in dark), and the tone colour only appears on hover, where the shadow also grows to `shadow-xl` — same idea as the accent bar above, so the row reads calm until the user points at one card. The tone colour wins over the resting gray by specificity (`:hover` outweighs a plain class) and over `hover:shadow-xl`'s uncoloured shadow by source order (Tailwind emits `boxShadow` before `boxShadowColor`); neither depends on the order of the classes in the JSX. The icon badge keeps its tone colour at rest — only the shadow is neutralised.
  - The icon of each MetricCard does a **slight looping nudge while the card is hovered** (`animate-icon-nudge`, 2px up and 4 degrees, 1.4s): it replaced the old one-shot `icon-pop` (scale 1.2 plus rotation, 500ms), which was pronounced but over so fast it read as no animation at all. The keyframe opens and closes at rest so removing the class on mouse-out never snaps. `index.css` disables it under `prefers-reduced-motion`, and that rule has to repeat Tailwind's own `.group:hover .group-hover\:animate-icon-nudge` selector — a media query adds no specificity, and the bare `.animate-icon-nudge` never matches, because the class on the element is the `group-hover:` variant.
  - The "Ingresos, gastos y usuarios" chart bars now use a vertical gradient (emerald/rose) instead of a flat fill.
  - The Infraestructura/Maquinaria/Servicios expense-category cards were redesigned: colored border per category (amber/fuchsia/sky via `expenseCategoryStyles`), with a single category icon (building/gear/bolt) always shown first in a colored circle before the title (no duplicate corner icon), the "Gastos registrados en esta categoria" description below the title, and the amount split into two columns (Mes / Año) at the bottom, separated by a vertical divider. On hover the card lifts (`hover:-translate-y-0.5 hover:shadow-lg`) and that same leading icon circle enlarges (`group-hover:scale-125`).
  - `categoryExpenseTotals` (replacing the old all-time `expensesByCategory`) computes, per category, the sum of expenses whose date falls in the current real month ("Mes") and the sum for the current real year ("Año"), based on each expense's `expenseDate` (UTC-safe) or `createdAt` fallback.
  - The "Acciones rapidas" buttons (Registrar pago, Registrar gasto, Descargar reporte) now use a diagonal-free left-to-right gradient background per tone (`ActionButton`'s `toneStyles`: green = emerald-to-teal, red = rose-to-pink, gray = slate-700-to-slate-500) instead of a flat color; size, text, and icon unchanged.
  - Registering an expense updates expenses, net profit, category totals, recent expenses, and the chart.
  - The current chart user count follows the live number of clients in the frontend state.
- Client creation form with:
  - Personal info section, ordered Nombre, Genero, Edad, Peso, Altura, Telefono, Correo (Correo is optional).
  - Biometria section: Pecho, Brazo, Cintura, Cadera, Pierna.
  - Membresia section: the plans the gym registered in Configuracion, plus the cobro block added July 19, 2026 — a **read-only** "Valor a pagar" derived from the chosen plan's price (July 20, 2026: no longer editable), an optional **"Aplicar descuento" percentage** that recalculates it, a medio de pago (Efectivo/Transferencia/Tarjeta) and a Pagado/Pendiente toggle that decides whether the amount becomes income or a receivable. See "The client registration now charges" and "Client registration charge: fixed to the plan price, with an optional discount".
  - Submit button reads "Finalizar registro" and sits under the Membresia section.
  - All field and section titles render in uppercase.
- Client creation plan choices come from the gym's own registered plans (`GET /api/plans`), not a fixed list. **A brand-new gym therefore cannot create a client until it registers a plan first**: the Membresia section shows "No hay planes registrados. Crea uno en Configuracion para poder asignarlo aqui." Verified in the browser on July 18, 2026. (An earlier note in this file claimed a fixed Diario/Semanal/Mensual/Anual/VIP list — that is out of date.)
- Gym setup tab includes:
  - Gym name
  - City
  - Owner name ("Nombre propietario") and owner email ("Correo propietario") — renamed July 26, 2026
  - Admin phone
  - The owner's role, shown as a badge next to their name in the summary card. It was an editable
    dropdown until July 26, 2026, when it was removed for never having been persistable — see
    "Configuracion: owner labels, and the Rol field is gone"
  - Plan registration form, reused for both creating and editing plans
  - Registered plans table with edit and delete actions (minimalist icon buttons) and a custom confirmation modal for delete
  - A class registration form ("Registrar clase" / "Editar clase") below the plans table with class name, trainer, duration, capacity, and room
  - A "Registro de clases" table (Clase, Entrenador, Duracion, Capacidad, Espacio, Acciones) mirroring the plans table design, with edit/delete icon buttons and its own delete confirmation modal
  - Registering a class with an existing name updates it instead of duplicating (id-first matching like plans)
  - Feature suggestions for future product work
- Registered plans include:
  - Plan name
  - Price in COP
  - Duration in days
  - Included classes
  - Description
- Adding a plan with an existing name updates the previous plan instead of duplicating it.
- Members table is clickable.
- Check-in tab includes:
  - Both tables (check-in and "Registro reciente") are paginated, 10 rows per page, with the same footer as "Usuarios registrados" (Oct 31, 2026); searching or filtering returns to page 1. Before, the check-in table showed only the first 10 members.
  - A table-based check-in styled like the client database table, with columns Miembro (avatar, name, email), Membresia, Estado, Vence, and Acciones.
  - The only filter is the name search inside the Miembro column header (plan and status filters were removed).
  - Estado badge shows Activa, Por vencer, Vencida, or Suspendida; suspensions toggled in Finanzas are reflected here immediately.
  - Vence shows the plan end date; already-finished plans add a "Plan finalizado" marker in red.
  - Per-row `Validar entrada` records the date and time of the moment it is pressed.
  - `Validar entrada` is disabled for expired or suspended plans and while the client has an active entry.
  - Per-row `Validar salida` closes the active visit and enables a future entry.
  - Only one active entry is allowed per client; the Estado cell shows "Dentro desde" with the entry time.
  - A visit nobody closed is retired automatically after 12 hours and the history shows "Cierre automatico" in the Salida column instead of an invented time (July 19, 2026 — see "Forgotten check-outs close themselves").
  - An inline banner above the table confirms the last entry/exit result with the member name and timestamp.
  - A `Revisar pago` button appears only on expired or suspended rows, and only for roles with finance permission; it navigates to Finanzas, auto-opens the Registrar pago panel, and pre-fills the search with that member's name.
  - Blocked entries record reason "Plan vencido" or "Plan suspendido".
  - Current people inside the gym are counted on the dashboard.
  - Daily counters for allowed entries, blocked attempts, and expiring plans.
  - Recent check-in history with entry/exit timestamps, result, and reason.
- Membership table column has filter:
  - Todas
  - Activas
  - Por vencer
  - Vencidas
- Alert appears when at least one membership has `5` days or fewer remaining.
- Alert has:
  - `Revisar` button: opens Registro → "Usuarios registrados" filtered by `Por vencer`, with that member's profile below.
  - `Quitar` button: dismisses alert from the screen.
- Membership detail includes a mini calendar:
  - Start and end dates shown as **read-only** text (July 20, 2026 — were editable inputs before; the direct edit from the profile was removed, date changes now go through renewal).
  - Previous / next month controls.
  - Full subscription range highlighted in sequence.
  - Used subscription days marked teal.
  - Pending subscription days marked sky blue.
  - Start date marked green.
  - End date marked red.
  - Today marked with dark ring.
  - Shows remaining days, total subscription length, and progress.
  - Changing the dates (now via the renewal flow, not this read-only profile calendar) recalculates days remaining, membership status, badge color, filters, and alerts.
- Human silhouette component was removed.

## Sign-out and tab switching kept stale state (fixed Nov 22, 2026)

Found while running the app end to end; both verified in the browser with the QA accounts.

- **Signing out left the previous person's data on screen.** `handleLogout` cleared the token but not `workspaceId`, and `signInLocalUser` only reloads when the gym changes. So the next staff member of the *same* gym in the same browser (no page reload) inherited the loaded data: trainer `diego.entrenador` saw Mario Debe in "Mis miembros" although `/api/members` returns only Laura for him, plus the owner's red 402 banner. Sign-out now sets `workspaceId` to null and clears `apiError` and `syncIssues`, so the next sign-in goes through `loadWorkspace` with its own token and role (verified: 15 fresh calls, only Laura, no banner).
- **Every tab change remounted the whole content area.** The content wrapper had `key={activeTab}` (for the fade-in), which destroyed the Rutinas tab that is deliberately kept mounted and hidden: the unsaved routine draft, the member search and the adherence window were lost on every tab change, and the adherence panel re-fetched each time. The key is gone; the fade is now `element.animate()` on the same node when `activeTab` changes (skipped under `prefers-reduced-motion`; first mount still uses `.app-content`'s CSS animation). Verified: a draft with notes and one exercise line survives Rutinas → Inventario → Rutinas, and switching tabs makes no API calls.
