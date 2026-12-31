# Finance and billing

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Subscription enforcement (added July 18, 2026)

Until now `TrialEndsAt` and `SaasSubscription.Status` were written at registration and shown in the
UI, but **nothing ever checked them** — an expired gym kept working free forever. Now enforced:

- **Expired = read-only.** Every write (POST/PUT/DELETE) returns **402 Payment Required** with a
  plain-string message; every read still works. Chosen over a hard lockout on purpose: a customer
  must always be able to see, check and export their own records, including the invoice they are
  being asked to pay. Holding a gym's data hostage is both a poor way to collect and a poor answer
  to a data-access request.
- **Grace period: 1 day** past the end date, so a payment in transit over a weekend does not lock
  anyone out. Configurable via `Billing:GraceDays`.
- **Always exempt**, even when expired: `/api/auth/*` (they must be able to log in), `/api/billing`
  (they must be able to see what they owe) and `/api/invite-codes/*`. Locking these would leave a
  customer with no route back in.
- **Cancelled** subscriptions are read-only immediately, regardless of end date.
- **Fails open**: a gym with no `SaasSubscription` row at all keeps full access. Locking out a paying
  customer because of missing data on our side is worse than a few unbilled days.
- State is derived on each request from the subscription row — no scheduled job flips statuses at
  midnight, because this application has no scheduler.

Files: `Application/Abstractions/ISubscriptionAccessService.cs` (the `TenantAccess` result),
`Infrastructure/Billing/SubscriptionAccessService.cs` (the rule),
`Infrastructure/Billing/BillingOptions.cs`, `API/Middleware/SubscriptionEnforcementMiddleware.cs`
(registered after `UseAuthorization` in `Program.cs`).

`GET /api/gym` now also returns `accessLevel` (`"full"` / `"readOnly"`), `accessReason` and
`subscriptionEndsAt`, so the UI can warn before the user hits a rejected write. The frontend needs no
change to *surface* a block: `apiClient.js` already turns a non-OK plain-string body into the red
error banner, so the 402 message reaches the user as-is.

**Kill switch:** set `Billing:EnforceSubscription=false` to return to the previous behaviour without
a deploy, if enforcement ever misfires on a real customer.

Covered by `SubscriptionEnforcementTests` (7 tests): writes blocked when expired, all reads still
allowed, login and billing reachable when expired, the grace period works, cancelled is immediate,
and one gym's expiry never affects another's.

## The client registration now charges (July 19, 2026)

Registering a client assigned them a value that **was not income anywhere**. `MembersController.Create`
created the `Member` and the `Subscription` but never a `Payment`, and `SubscriptionValue` was only
used by `ResolvePlanAsync` to set the plan's price when the plan was new or priced at 0. Meanwhile
the chart reads `monthlyRevenue`, which sums only `Payment` rows with `Status == Paid`. So the money
never appeared and reception had to capture the same client and the same amount a second time in
Finanzas. Renewing already charged (`handleRenewMembership` calls `registerPayment` first) — only the
initial registration didn't, which is what made it feel like double work.

Now the registration takes the charge, in the same `SaveChangesAsync` as the member and the
membership, so either all three exist or none do:

- **Pagado** creates a `Paid` payment: it lands in the month's income, the chart bar and "Pagos
  recientes" immediately.
- **Pendiente** creates a `Pending` payment: it goes to "Cartera por cobrar" and deliberately does
  **not** touch income. This was chosen over always assuming payment because a client who enrols
  today and pays on Friday is normal, and there is no endpoint to delete a payment invented by
  mistake.
- **The amount is editable**, pre-filled from the plan. `SubscriptionValue` stays the plan's list
  price and the new `PaymentAmount` is what was actually charged, so a discount for one client never
  rewrites what the plan costs everyone else.
- A charge with no plan, a non-positive amount, or an unknown status is rejected with **400 before
  anything is written** — a refused charge must not leave a member stranded without it.
- Omitting `PaymentStatus` charges nothing, so the previous request shape still behaves as it did.

**This is the first time "Cartera por cobrar" can hold anything.** It was dead UI (always $0, always
empty) because `FinanceController.RegisterPayment` hard-codes `Status = Paid` and nothing else
created payments. That is still true, so the gap is narrower, not closed: a *renewal* that has not
been paid still cannot be recorded. Registering a receivable at enrolment is now possible; doing it
later is not.

Because receivables could never exist, their row in `FinancialDashboard` had never actually been
rendered, and it hard-coded "Vencio {fecha}" / "N dias vencido". A registration debt is due in the
*future*, so it read "Vencio 19 de ago de 2026 · 0 dias vencido". It now says "Vence"/"Faltan N dias"
in amber while pending and switches to "Vencio"/"N dias vencido" in red once overdue.

Files: `CreateMemberRequest` (3 new optional fields), `MembersController.Create`,
`components/ClientForm.jsx` (the cobro block), `App.jsx` `handleCreateMember` — which now also calls
`refreshFinance()`, without which the backend charge would not reach the chart until a reload — and
`components/FinancialDashboard.jsx` for the receivable row.

Covered by `MemberRegistrationPaymentTests` (9 cases). **Verified to actually fail:** disabling the
payment block turns exactly 4 of them red (revenue, receivables, the discount, and cross-tenant
isolation of the new income) while the validation tests stay green.

Verified in the browser against the real backend and local Postgres on a freshly registered gym: a
paid registration put $120.000 into Ingresos, the July bar and "Pagos recientes" without opening
Finanzas; a pending one with a $90.000 discounted amount went to "Cartera por cobrar" and left
Ingresos untouched at $120.000.

**Worth knowing:** if reception also registers the payment in Finanzas out of habit, the income
doubles — there is no idempotency check. The form states what it will do and the payment shows up
immediately in "Pagos recientes", which is the only thing standing between the user and a double
count today.

## Client registration charge: fixed to the plan price, with an optional discount (July 20, 2026)

The cobro block added July 19 (see "The client registration now charges") let the receptionist **type
any amount** into "Valor a pagar". That free-text field was replaced by a **read-only** value plus an
explicit discount control:

- "Valor a pagar" is now **read-only**, derived from the selected plan's price — no longer a free
  number input.
- A **"Aplicar descuento" checkbox** reveals a percentage field (0-100). The value recalculates live as
  `round(planPrice * (1 - percent/100))`, with the original list price shown struck-through and the
  helper text spelling out the discount ("Incluye 10% de descuento sobre $ 60.000.").
- The percentage is clamped to 0-100; 100% enrols the client free (no payment row), 0% / no discount
  charges the full price.

**Why read-only + a discount toggle instead of a free field:** the free field could hold *any* number
unrelated to the plan, which made a typo silent and a discount indistinguishable from a fat-finger. A
percentage off the plan price is what a discount actually is, and it keeps the plan price as the anchor.

This maps onto the **existing backend model with no backend change**: `paymentAmount` is the discounted
amount actually charged (what reaches Finanzas / the receivable), while `subscriptionValue` stays the
plan's list price — so a discount for one client never rewrites what the plan costs everyone else (the
same separation "The client registration now charges" already relied on). The amount is now a
**derived value**, not React state, so it cannot desync from the plan and discount; the old `form.amount`
field was removed.

Files: `components/ClientForm.jsx`. Verified in the browser (Johan Gym Summit, Mensual $60.000 + 10% ->
$54.000 with $60.000 struck through, helper text correct); the registration was **not** submitted, to
avoid seeding a throwaway member into a real gym.

**Note:** this covers only the **initial registration**. A *renewal* still charges the plan price via
`handleRenewMembership` with no discount UI — extending the discount there is a separate change.

## A payment renews from the day it was received (July 26, 2026)

`FinanceController.RegisterPayment` renews an expired membership as a side effect of taking the
money. It stored whatever `PaidAt` it was given but always renewed from **`today`**, so registering
a payment received two weeks earlier handed out two extra weeks of membership — free days nobody
charged for, produced by the ordinary act of catching up on paperwork.

The new period is now anchored on the payment date:

```csharp
var paidOn = DateOnly.FromDateTime(paidAt.UtcDateTime);
var renewalStart = paidOn > subscription.EndDate ? paidOn : subscription.EndDate;
```

- **Never earlier than the old end date.** A payment made *before* the membership lapsed (received on
  time, registered late) stacks on top of the period already paid for. Anchoring on the payment date
  alone would have swallowed those days.
- **The default path is unchanged.** With no `PaidAt` the endpoint still uses `DateTimeOffset.UtcNow`,
  so a payment entered the day it is received renews from today exactly as before.
- **The condition that triggers a renewal did not change** — still "suspended, or the end date is in
  the past". Only the day the new period starts from changed.
- A wildly backdated payment can now leave the new end date *still* in the past. That is correct —
  they paid for a period that has already elapsed — and `MembershipStatusService` derives "Vencida"
  from the end date, so such a member is shown as expired regardless of the stored
  `SubscriptionStatus`.

**Worth knowing about the UI:** today's renewal flow (`handleRenewMembership` in `App.jsx`) calls
`registerPayment` and then immediately `updateMembership` with dates the frontend computed, which
overwrites whatever the endpoint decided. This fix therefore bites when that second call does **not**
happen — another client, or the update failing after the payment already succeeded. Which is exactly
the case where a silent extension would go unnoticed.

Covered by `PaymentRenewalDateTests` (3 cases). **Verified to actually fail:** restoring the `today`
anchor turns 2 of them red — the late-registered payment runs 14 days long, the paid-before-expiry
case swallows 10 already-paid days — while the same-day test stays green, which is what proves the
ordinary path was not touched. All 62 integration tests pass against the local Postgres.

Files: `backend/src/API/Controllers/FinanceController.cs`,
`backend/tests/GymSaaS.IntegrationTests/PaymentRenewalDateTests.cs`.

## Finance dashboard tabs & pagination, Registration UX, and Duplicate email prevention (Oct 11, 2026)

Added Oct 11, 2026. Improvements to the financial dashboard views, member registration workflow, status filtering, and multi-tenant email uniqueness enforcement.

### 1. Financial Dashboard — Pagination & Dedicated Expenses Tab (`FinancialDashboard.jsx`)

- **Overview Tab ("Resumen general")**:
  - Constrained both **"Pagos recientes"** and **"Gastos recientes"** tables to show only the **5 most recent records** (`.slice(0, 5)`).
  - Added header and footer navigation links (*"Ver todos (N) →"* / *"Ver historial completo (N) →"*) directing the user to the dedicated full-history tabs.
- **Payments Tab ("Historial de pagos")**:
  - Increased items per page to **10 records per page** (`PAYMENTS_PER_PAGE = 10`), retaining live filters by member name, date, and amount, plus pagination controls (Previous / Next / Page counter).
- **New Expenses Tab ("Historial de gastos")**:
  - Added a dedicated 3rd navigation sub-tab with count badge (`recentExpenses.length`).
  - Search and filter bar: text search (concept, category, provider), date input (`type="date"`), amount filter (`type="number"`), and "Limpiar filtros" reset button.
  - Full-width responsive table: columns for Concept / Category (styled by category accent), Amount, Payment Method, Provider, and Date.
  - Pagination: **10 records per page** (`EXPENSES_PER_PAGE = 10`), pagination bar with *"Mostrando X a Y de Z gastos · Página A de B"*, Previous/Next buttons, and empty-state messaging.
  - Direct action button **"+ Registrar gasto"** to open `ExpenseForm` inline without navigating away.

### 2. Member Registration Feedback & Notification (`App.jsx`, `ClientForm.jsx`)

- Replaced the previous persistent text message below the form (*"[Nombre] quedo registrado en la base de datos de abajo..."*) with a sleek, non-intrusive top-level alert toast:
  - Displays *"Usuario registrado"* at the top of the viewport.
  - Automatically fades out and disappears after 3.5 seconds (`memberCreatedNotice` + `noticeVisible` timer).

### 3. Status Filter Fix in Members Table (`MembersTable.jsx`, `App.jsx`)

- **Root cause**: In `MembersTable.jsx`, the memoized filter `visibleMembers` was filtering by `nameQuery` and `planFilter`, but omitted `membershipFilter`. In addition, `App.jsx` passed `members={members}` to the table in the Registration tab without applying the status filter.
- **Fix**:
  - Updated `visibleMembers` in `MembersTable.jsx` to include `membershipFilter === "all" || member.status === membershipFilter`.
  - Added the **"Suspendidas"** (`Suspended`) status option to the table's "Estado" dropdown selector.
  - Handled empty filtered results cleanly inside the table body (`"No se encontraron miembros con los filtros aplicados."`) so that the table header and filter dropdowns remain accessible when zero rows match a selected filter.

### 4. Duplicate Email Prevention in the Same Gym (`ClientForm.jsx`, `App.jsx`, `MembersController.cs`)

- **Business Rule**: The system strictly forbids registering or updating two members with the identical email address within the same gym (`TenantId`), compared case-insensitively.
- **Frontend Validation in `ClientForm.jsx`**:
  - `ClientForm` receives the current gym's `members` list.
  - Before submit, validates `trimmedEmail` against existing members (excluding the member being edited).
  - If a collision occurs, sets `emailError` and renders an error banner under the email input: *"Ya existe un miembro registrado con este correo en este gimnasio."*, halting submission.
  - Clears `emailError` immediately upon typing in the email field or clicking "Cancelar".
- **Client Handler Safeguards in `App.jsx`**:
  - `handleCreateMember` and `handleUpdateMember` normalize email (`trim().toLowerCase()`) and verify uniqueness across `members` before executing API calls or updating local state, surfacing error through `apiError`.
- **Backend API Enforcement in `MembersController.cs`**:
  - In `Create` (POST `/api/members`): Checks `await _dbContext.Members.AnyAsync(member => member.Email != null && member.Email.ToLower() == email, cancellationToken)` and returns `Conflict("Ya existe un miembro con este correo en este gimnasio.")`.
  - In `Update` (PUT `/api/members/{id}`): Checks `await _dbContext.Members.AnyAsync(m => m.Email != null && m.Email.ToLower() == email && m.Id != id, cancellationToken)` and returns `Conflict("Ya existe un miembro con este correo en este gimnasio.")`.
  - Global tenant filter ensures the uniqueness check is correctly scoped to the current gym.

### 5. Sub-tabs and Full Pagination in "Registro" Menu (`App.jsx`, `MembersTable.jsx`)

- **Sub-tabs in "Registro" (`activeTab === "clients"` in `App.jsx`)**:
  - Reorganized the view into two sub-tabs:
    - **«Nuevo registro»** (dynamically titled *«Editar miembro»* during editing): Shows the clean registration/editing form `ClientForm`.
    - **«Usuarios registrados»**: Shows the full `MembersTable` with counter badge (`{members.length}`) and a shortcut button to *«+ Nuevo registro»*.
  - When a user clicks "Editar" on a member in the table, `handleEditMember` sets `editingMemberId` and automatically switches `registrationTab` to `"form"`, scrolling smoothly to top.
- **Pagination in `MembersTable.jsx`**:
  - Added internal state `currentPage` and items per page (`MAX_VISIBLE_MEMBERS = 10`).
  - Automatically resets to page 1 whenever `nameQuery`, `planFilter`, or `membershipFilter` changes.
  - Added bottom pagination controls matching the platform design:
    - Status text: *"Mostrando X a Y de Z miembros registrados · Página A de B"*.
    - Buttons **«← Anterior»** and **«Siguiente →»**.

### Files changed

| File | Change |
|------|--------|
| `frontend/src/components/FinancialDashboard.jsx` | 5-item cap on overview, 10 items per page on payments, new "Historial de gastos" tab with filters and pagination |
| `frontend/src/components/ClientForm.jsx` | Duplicate email validation, `emailError` display, members prop |
| `frontend/src/components/MembersTable.jsx` | Status filter bug fix, "Suspendidas" option, full pagination with controls |
| `frontend/src/App.jsx` | Sub-tabs in "Registro" (Nuevo registro / Usuarios registrados), edit-switch tab hook, email collision checks |
| `backend/src/API/Controllers/MembersController.cs` | Case-insensitive duplicate email check in Create and Update |

## Renewal owned by the server, correctable money, idempotent writes (Nov 1, 2026)

- **Renewal is one POST.** `POST /api/finance/payments` accepts `planName` (switches to an existing active plan, 400 otherwise) and the server computes the dates. The dashboard no longer follows with a `PUT /members/{id}/membership`, which overwrote the server's dates: renewing early lost the remaining days. The Registrar pago preview mirrors the server rule (anchor = later of payment day and current end date); the column is now "Fecha del pago", capped at today.
- **Money can be corrected.** `POST /api/finance/payments/{id}/collect` turns a pending receivable into a paid payment (no extra period). `DELETE /api/finance/payments/{id}` and `DELETE /api/finance/expenses/{id}` void (soft: `VoidedAt`/`VoidedBy`). Voiding a renewal restores the membership's previous dates/status (`Payment.PreviousStartDate/PreviousEndDate/PreviousSubscriptionStatus/RenewedEndDate`) unless a later payment moved them, which the response reports as `membershipReverted: false`. Receivables exclude voided rows and members who were deleted. Buttons: Cobrar/Anular in Cartera, Anular in the payments and expenses history tables (backend sessions only).
- **No double charges.** `paymentId` on payments, `expenseId` on expenses and `memberId` on `POST /api/members` are client-generated and reused on retries; a repeat returns the existing row. Buttons are disabled while saving. Future expense dates are rejected.
- **Finanzas, Operaciones, Billing and the dead Dashboard controller are `GymAdmin`** (owner/admin), matching `auth.js`. Plan writes and `PUT /api/gym` are `GymAdmin`; plan reads stay `TenantStaff`.
- **Plans are never created by typo.** `ResolvePlanAsync` matches case-insensitively and only creates a plan when a list price > 0 comes with the registration; a membership change to an unknown plan is a 400.
- **Load failures are visible.** Every `refreshX()` reports through `trackSync`; a failed slice shows a red "No se pudieron cargar algunos datos … Reintentar" banner and the header pill reads "Datos incompletos" instead of "Datos sincronizados". Refreshes the role cannot read (finance, operations, inventory, check-in) are skipped instead of producing a 403.
- Tests: `MoneyAndAccessFixTests.cs` (19). Migration `CorrectableMoneyAndSessionRevocation`.
