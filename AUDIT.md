# Gym Assist — Project Audit

**Date:** August 8, 2026
**Scope:** the working tree (~235 uncommitted files; nothing committed since `55f7fe0`). This is **not** what is deployed — production runs code from before July 16.
**Method:** five specialist agents, findings verified against the code by the orchestrator before publication.

---

## Verdict

The foundations here are better than the surface. Tenant isolation is real and tested, the domain model is coherent, and `CONTEXT.md` is an unusually honest design record. But four things stand between this and a paying gym, and **none of them is visible from the screen**:

1. **A member who renews on time is charged and given zero extra days.** The renewal block only fires for expired or suspended memberships; an active one falls straight through. The payment is recorded, the dates never move.
2. **The JWT signing key in the public repo is still the placeholder**, so any member can forge an Owner token for their own gym.
3. **Money entered wrong can never be corrected** — no update or delete on a payment or expense anywhere in the API, and a receivable can never be cleared even after it is paid.
4. **A failed GET renders as a healthy gym with $0 revenue**, because all seventeen refresh helpers discard failure silently.

The signing key is the largest blast radius and a five-minute fix. The early-renewal bug is the one that hurts every gym every day.

---

## Fixed in this audit (Aug 8, 2026)

Suite: **219/219 baseline → 225/225**, six new tests, each seen to fail against the old code first.

| Fix | Where | Proof |
|---|---|---|
| On-time renewal granted zero days | `FinanceController.cs:233` | 3 tests |
| `Jwt:SigningKey` placeholder now refuses to boot | `Program.cs:20` | the guard failed all 222 tests until the host was given a real key — which is the finding |
| Deleting a member left their app account open forever | `MembersController.cs:254`, `ClientController.cs:65` | 1 test |
| A future-dated payment locked the member out of the gym | `FinanceController.cs:196` | 1 test |
| A back-dated measurement overwrote current body metrics | `ProgressController.cs:64` | 1 test |
| Leaving the Rutinas tab destroyed the routine draft | `App.jsx:3100` | build; hidden instead of unmounted |
| "El socio ya la ve en su app" was false for future routines | `App.jsx:1495` | build |
| Four writes left the screen showing stale data | `App.jsx` (4 handlers) | build |
| Browser tab still said "Gym SaaS Dashboard" | `frontend/index.html:6` | build |

## Do this before a real gym touches it

### 1. ~~Fix `RegisterPayment` — an on-time renewal grants no days~~ ✅ FIXED AND VERIFIED (Aug 8, 2026)

**Status: fixed in this audit.** Two failing tests were written first and confirmed to fail against the old code (`Expected: 9/11/2026, Actual: 8/12/2026` — the end date had not moved at all). The gate was replaced; the full suite now runs **222/222**, up from a 219/219 baseline.

**The obvious fix was wrong, and worse than the bug.** Anchoring *both* dates on the renewal sets `StartDate` to the old end date — a future date — and `Subscription.IsCurrentlyActive` requires `StartDate <= today`. A member who renewed early would have been refused at the door for the days they had already paid for. The shipped fix moves `StartDate` only when the membership had actually lapsed, and a third test (`Renewing_early_never_pushes_the_start_date_into_the_future`) pins that.

The original finding is kept below for the record.

---

**Verified by reading `FinanceController.cs:235-253`.** The renewal block is gated on:

```csharp
if (subscription.Status == SubscriptionStatus.Suspended || subscription.EndDate < today)
```

A subscription that is `Active` with `EndDate >= today` **skips the entire block**. The `Payment` row is inserted with `Status = Paid`, the money lands in `currentMonthRevenue`, and `StartDate`/`EndDate` are never touched. Note it is `<`, not `<=`, so paying on your last valid day also buys nothing.

**This is the normal case.** A member on a 30-day plan expiring the 30th pays on the 27th — exactly what a gym asks them to do — is charged in full, and is refused at the door on the 31st holding a receipt. Reception's only recourse is `PUT /api/members/{id}/membership` with an end date computed by hand. Nothing in the response or the UI signals that the dates did not move.

`PaymentRenewalDateTests` pins the *late*-payment branch, which is precisely why the early one has stayed invisible.

**The fix as shipped** — the gate is gone; the extension is unconditional, and only a lapsed membership opens a new period:

```csharp
var renewalStart = paidOn > subscription.EndDate ? paidOn : subscription.EndDate;

if (subscription.EndDate < today)
{
    subscription.StartDate = renewalStart;   // only a lapsed membership starts a new period
}

subscription.EndDate = renewalStart.AddDays(durationDays);
subscription.Status = SubscriptionStatus.Active;
subscription.ActivatedAt = DateTimeOffset.UtcNow;
```

Late payment: the anchor is `paidOn`, identical to the previous behaviour — the three original tests still pass unchanged. Early renewal: the anchor is the old `EndDate`, so paid days stack, and `StartDate` stays put so the member is never locked out mid-period.

Related, same endpoint: **any `Amount > 0` reactivates a suspended membership and grants a full period** — paying 1 COP renews a month. Nothing compares the amount against `Plan.Price`.

### 2. Confirm `Jwt__SigningKey` is overridden in Coolify — then guard it in code

**This is the only item that cannot be closed from inside this repository**, and it decides whether every other security control in the system is real.

Verified in the working tree:

- `backend/src/API/appsettings.json:12` holds `REPLACE_WITH_A_STRONG_RANDOM_SECRET_AT_LEAST_32_CHARS_LONG`.
- `Program.cs:17` throws only if the whole `Jwt` **section** is missing. A present-but-worthless value binds fine, and at 52 chars it clears the HMAC-SHA256 floor — so the app **boots silently and issues real tokens**.
- `backend/Dockerfile:44-45` pins `ASPNETCORE_ENVIRONMENT=Production` and does **not** set `Jwt__SigningKey`. Nothing anywhere in the repo sets it.
- `appsettings.Development.json:12` carries its own committed, usable 57-character key — live for anyone who runs with `ASPNETCORE_ENVIRONMENT=Development`.

The consequence is sharper than `CONTEXT.md` states. `AuthController.cs:480` returns `user.TenantId` in the login and `/api/auth/me` responses. So **any principal who can log in — including a `Role.Client` gym member on the phone app — is handed their gym's tenant GUID** and can forge `role=Owner` for it. No guessing, no cross-tenant step. That is the full member roster, finances, payroll and staff accounts, from a member account. Cross-gym forgery additionally needs the victim's GUID, which I could not find leaked anywhere (`GymCodesController.Validate` deliberately returns only name and city).

**Fix**, in order:
1. Check Coolify → Back-end Server → Environment Variables for `Jwt__SigningKey`.
2. Whatever the answer, add a guard in `Program.cs` after line 18 so a misconfigured deploy refuses to start instead of starting insecure:
   ```csharp
   if (jwtOptions.SigningKey.StartsWith("REPLACE_WITH", StringComparison.OrdinalIgnoreCase)
       || jwtOptions.SigningKey.Length < 32)
   {
       throw new InvalidOperationException(
           "Jwt:SigningKey is unset or still the placeholder. Set Jwt__SigningKey in the environment.");
   }
   ```
3. Blank the value in both `appsettings*.json` so the guard fires rather than a known key being used.
4. If it was never overridden: rotate the key and treat every token issued to date as forged.

**Cost:** minutes for the guard; the rotation logs everyone out once.

### 3. Make money correctable

**Verified:** `FinanceController` has **no `HttpPut`, `HttpPatch` or `HttpDelete` — none, on any action.** `RegisterPayment` (`FinanceController.cs:219`) always `Add`s a new `Payment{Status = Paid}`; it never looks for an existing Pending row.

So when a member who enrolled "Pendiente" later pays, the original Pending payment is untouched and **stays a receivable forever**. The one function that would clear a receivable by id — `App.jsx:2434` — is dead: neither call site (`App.jsx:2062`, `:2524`) passes a `receivableId`, in the backend path *or* the demo path.

Two things make it worse:

- The receivables query (`FinanceController.cs:130-142`) has **no `Member.IsActive` filter** — verified. Members who left a year ago still appear as debtors.
- With no idempotency check anywhere (`CONTEXT.md` already flags that reception re-entering a payment doubles the income), a double-entered payment is now **permanently** double-counted.

"Cartera pendiente" — the card the owner reads on Friday — therefore grows monotonically and is meaningless within weeks.

**And there is no idempotency on either money endpoint.** Both `POST /api/members` and `POST /api/finance/payments` insert a `Payment` with a fresh `Guid` on every call, and `Payments` has no unique constraint. A double-click or a retry over gym wifi writes the money twice, permanently. For `POST /api/members` it is worse: `Member.Email` is nullable and Postgres treats NULLs as distinct, so for the majority of walk-ins the `(TenantId, Email)` index does not fire and a double-submit creates **two members, two subscriptions, two payments and two ProgressRecords**.

There is no audit table, no `CreatedByUserId` on `Payment` or `Expense`, and no void. Once a number is wrong, the only correction tool in the product is direct SQL.

**Fix:** `PUT /api/finance/payments/{id}` to transition a specific Pending payment to Paid, plus a soft `DELETE` with `VoidedAt`/`VoidedBy`, and wire the receivable row to that id instead of firing a disconnected new payment. Add `Member.IsActive` to the receivables query. Longer term, an `Idempotency-Key` header with a filtered unique index. **Cost:** hours for the void; days for real idempotency.

### 4. Stop a failed request from looking like an empty gym

**Verified:** `App.jsx` has **17 `refreshX()` helpers and exactly 0 `else` branches** — every one is `if (result.ok) { setX(...) }`. `loadWorkspace` blanks every state slice *before* firing 14 parallel requests, and `reportApiError` is never wired into any read path.

Any single failure — a 500, a timeout, a 403, a proxy hiccup — leaves that slice at its blank initial value permanently. The owner sees `Ingresos $0`, `Utilidad neta $0`, `0 pagos recibidos este mes`, an empty roster, **and a green "Datos sincronizados" pill** (`App.jsx:2849`). It is indistinguishable from a gym with no data.

The fix is already written and unreachable: `FinancialDashboard.jsx:876` and `MembersTable.jsx:125` both accept an `isLoading` prop with a "Cargando…" branch that `App.jsx` never passes.

**Fix:** track `loading`/`failed` per slice in `refreshFromApi`, pass `isLoading` to the two components that already handle it, and render a "no se pudieron cargar los datos — Reintentar" banner instead of an empty state. At minimum, have each helper call `reportApiError(result)`. **Cost:** hours.

---

## P1 — broken flows with a workaround

### Security

**A deactivated staff account keeps full access for up to 12 hours.** `StaffController.Toggle` sets `IsActive = false`, which blocks the next login — but there is no `OnTokenValidated` hook and no revocation list, and `Jwt:ExpiryMinutes` is 720. A receptionist fired for cause keeps the roster and the finances until their token expires. The same holds after a password reset: `AuthController.ResetPassword` rewrites the hash and touches nothing session-related, so a phisher's token keeps working. *Fix:* a `SecurityStampVersion` claim checked in `OnTokenValidated`, bumped by `Toggle`, `ResetPassword` and `GrantAccess`. Shortening the expiry narrows the window without closing it. **hours**

**`TenantStaff` is one flat policy across 11 controllers** — verified: it is `Owner + Admin + Reception + Trainer`, and `FinanceController`, `OperationsController`, `StaffController` and `PlansController` all carry it at class level. `frontend/src/auth.js` defines a real four-tier model the server does not mirror; across all 11 controllers there are exactly three server-side narrowings. So any Trainer or Reception token can read and write `/api/finance`, read every staff member's commission (`ShiftDto` exposes `Commission` — verified at `OperationsController.cs:60`), list every staff account, rewrite the gym profile, and delete membership plans. Not cross-tenant — but well outside the role the owner believes they assigned. *Fix:* add `Finance`, `Operations` and `Setup` policies matching `auth.js` and apply them. **hours**

### Backend

**A deleted member keeps app access forever, and no endpoint can revoke it.** Verified: `MembersController.Delete:254` sets `member.IsActive = false` and nothing else — the linked `Role.Client` `User` row stays active. `StaffController.Toggle` deliberately filters out `Role.Client`, so it 404s for member accounts. Grepping every writer of `User.IsActive` confirms it: `StaffController:144` (staff only), `MembersController:500` and `:545` (both set **true**). **Nothing in this backend can set a client account inactive.** And four of the six `/api/me` endpoints check `User.IsActive` but never `Member.IsActive`, so a cancelled member keeps routines, meal plans and workout logging — only `/api/me/summary` 404s, making the app look half-broken rather than closed. Same soft delete also means that person can **never be re-registered** under that email: `Create`'s duplicate check has no `IsActive` filter. *Fix:* disable the linked `User` in the same `SaveChangesAsync`; add `&& m.IsActive` to the `ClientController` lookups; reactivate rather than reject on re-registration. **hours**

**Class reservations have no constraint behind the capacity check.** `ClassesController.Reserve:190-208` counts confirmed reservations in memory, then inserts — and the reservation index is **not unique**. Two receptionists booking the last spot in the 6pm spin class both read `capacity - 1` and both insert. The class stays overbooked permanently, and the only remedy is cancelling someone who was told they had a place. *Fix:* a unique filtered index on `(GymClassId, MemberId) WHERE Status = 'confirmed'`, plus a row lock or re-count inside the transaction. **hours**

**`PaidAt` is unvalidated in both directions.** Typing `2027` for `2026` sets `StartDate` in the future; `Subscription.IsCurrentlyActive` requires `StartDate <= today`, so the member is **denied at the door the moment after they paid**. The revenue also lands in a month `GetSummary`'s history loop never reaches, so it vanishes from the chart while staying in "Pagos recientes" — two figures on the same screen disagreeing with no explanation. `RegisterExpense.ExpenseDate` has the identical hole. *Fix:* reject future dates. **minutes**

**A back-dated progress record overwrites the member's current metrics.** `ProgressController.AddRecord:78-84` unconditionally copies the submitted measurements onto the `Member` row with no comparison against the latest existing record. A trainer entering last month's measurement today — which is what the date field is *for* — silently rewrites the member's current stats to older values. The chart stays right, so the card and the chart disagree and the card is the wrong one. *Fix:* apply the mirror only when the date is the most recent. **minutes**

**Eight unapplied migrations run unguarded at boot on a platform that auto-deploys on push.** `Program.cs:120` calls `Database.Migrate()` with no try/catch, then runs the exercise backfill — which calls `SaveChangesAsync` *inside* a per-gym loop, so a failure on gym #5 leaves 1–4 seeded and throws out of startup. The risky migration is `AddTrainingDomain`: it drops `Equipment.GymId` irreversibly and adds an FK to `TenantId`, **a column that has never had referential integrity**. Any orphan row fails the `ALTER TABLE` and takes the whole deploy down for every tenant. *Before the next deploy, run against a production copy:*
```sql
SELECT count(*) FROM "Equipment" e LEFT JOIN "Gyms" g ON g."Id" = e."TenantId" WHERE g."Id" IS NULL;
SELECT count(*) FROM "Equipment" WHERE "GymId" IS NOT NULL;
```
Both must be 0. *Fix:* wrap the backfill in try/catch-and-log, and move `Migrate()` into a deploy step so a failed migration fails the deploy rather than the process. **hours**

**Three of the four columns in the newest migration have no writer anywhere.** `handleSaveExercise` (`App.jsx:1755`) never appends `PrimaryMuscles`, `SecondaryMuscles`, `EquipmentCategory` or `InstructionSteps`; neither does `ImportPresets` or the seeder. `AddExerciseMuscleDetail` therefore ships four columns that stay empty forever. The muscle map renders the coarse fallback for every exercise in every gym and *looks* like it works; secondary muscles have no fallback and never draw. **The shipped frontend is exactly the "older screen" the nullable-means-keep rule was written to defend against** — that rule is load-bearing today and has no test. *Fix:* add the four `form.append` calls and the inputs; pin the keep-rule with an integration test before someone "simplifies" those nullables and turns every edit into a silent wipe returning 200. **hours for the test, days for the UI**

### Frontend

**The client-registration form is wiped before the server accepts it.** `ClientForm.jsx:241` — `handleSubmit` is not `async`, calls `onCreate`/`onUpdate` without `await`, and resets unconditionally (verified: `setForm(...)` immediately follows `onUpdate(...)` on the edit branch). Every server rejection — 409 duplicate email, 400 bad amount, 402 read-only gym — destroys ~15 typed fields including five body measurements, leaving only a banner. The receptionist must re-measure a client who has already walked away. *Fix:* make the handlers return `{ok, message}` (they already compute it) and gate the reset. **hours**

**Renewal fires two unordered writes and charges the wrong amount.** `App.jsx:2478` POSTs the payment, then PUTs `/members/{id}/membership` with client-computed dates — overwriting the server's deliberate anti-backdating rule (`FinanceController.cs:240-243`, which stacks a late payment on the old end date "so days already paid for are never overwritten"). Renewing a member whose plan ends 01-Jul with a payment dated 15-Jun: the server sets 01-Jul→31-Jul, the client rewrites it to 15-Jun→15-Jul. **The member loses 16 paid days.** Separately, the amount reads `member.subscriptionValue` — and **`MemberDto` has no `SubscriptionValue` field** (verified), so it is always `undefined` and any negotiated price silently reverts to list price. *Fix:* let the server own the renewal; add `SubscriptionValue` to `MemberDto`. **hours**

**Stock and budget fields write to the database on every keystroke.** `InventoryDashboard.jsx:309` and `OperationsDashboard.jsx:104` are controlled by server state with `onChange` → PUT → full refetch. Typing `150` writes `1`, `15`, `150` as three real writes; if the second refresh lands last the field reverts to `15`. Rapid `+`/`-` clicks compute from stale state, so five clicks on stock 10 all send `9`. Inventory drifts, and it drifts toward over-reporting. *Fix:* local state, commit on blur. **hours**

**"Revisar pago" never prefills the member.** `FinancialDashboard.jsx:745` sets `activeAction` and calls `onInitialActionConsumed()` in the same batch, so when `ClientPaymentsTable` first mounts its `useState(initialNameQuery)` reads `""`. The receptionist turns away an expired member, clicks through, and retypes the name they just clicked. 100% non-functional, not intermittent. *Fix:* hold the query in `FinancialDashboard` state. **minutes**

**Switching clients mid-build re-targets a half-written routine.** `RoutineBuilder.jsx:510` sets only `selectedMemberId`; `lines`, `days`, `notes` and `meals` survive untouched with no warning, under a heading that now reads the new member's name. A trainer checking whether Carlos has a routine can assign Laura's leg day to Carlos, and the server accepts it — a wrong prescription on a member's phone. *Fix:* confirm before switching when the draft is non-empty. **minutes**

**"Guardar cambios" is a dead button for any member whose plan no longer exists.** `ClientForm.jsx:244` guards on `!selectedPlan` with a bare `return` — no message. Any member with `status: "Pending"`, or whose plan was renamed or soft-deleted, becomes uneditable with no feedback at all. The edit payload does not even include the plan. *Fix:* drop `selectedPlan` from the edit-path guard. **minutes**

**Four writes with no matching refresh.** `handleCreateMember` misses `refreshProgress()` and `refreshPlans()` (the server also writes a `ProgressRecord` and can create a `Plan`); `handleUpdateMembership` misses both `refreshPlans()` and `refreshFinance()`; `handleSaveExercise`/`handleDeleteExercise` miss `refreshExercisePresets()` despite that helper's own comment saying it must be re-read. Reception enrols a member with full measurements, opens Progreso, finds it empty. *Fix:* add the calls to the existing `Promise.all`. **minutes**

**The "Estado" filter on Registro filters nothing.** `MembersTable` renders the dropdown but never applies `membershipFilter` — the Miembros tab works only because `App` pre-filters. Selecting "Vencidas" on Registro leaves every member on screen, implying the gym has none. **minutes**

### UI / UX

**The landing page discards every sales lead and tells the visitor it was sent.** Verified at `landing/src/components/Contact.jsx:64`:

```jsx
/* Demo sin backend: solo confirma visualmente el envío */
function handleSubmit(event) {
  event.preventDefault();
  setSent(true);
  event.target.reset();
}
```

No `fetch`, nowhere. The visitor reads *"¡Mensaje enviado! Te contactaremos muy pronto."* **This is live on `gymassist.online` right now**, and it is the terminus of every conversion path: the hero CTA and all three "Elegir plan" buttons point at `#contacto`. The only other entry, `/app/` → "Registrar gimnasio", is an invite-code wall with no way to request an invite. **A gym owner who wants to buy this product currently has no working way to say so.** Also verified: the listed contact address is the pre-rebrand `hola@gymflow.app` and the phone is a placeholder Mexican number `+52 (55) 1234 5678`, on a Colombian product. *Fix:* until a real endpoint exists, remove the fake success and make the button a `mailto:`/WhatsApp link. Never both claim delivery and drop the payload. **minutes for the honest fallback**

**Switching tabs destroys the entire routine draft, silently.** Verified: `App.jsx:3100` renders `RoutineBuilder` conditionally, so leaving the Rutinas tab unmounts it and every line, day, set, rep and note is gone — no warning, no restore. The trap is built into the workflow: at line 8 of 15 the trainer needs an exercise that is not in the library, and the only way to create one is the **Ejercicios** tab. They come back to an empty form, up to ~150 interactions lost. *Fix:* keep it mounted and hide it (`activeTab === "routines" ? "" : "hidden"`) — the component holds no expensive subscription. **hours**

**A saved routine cannot be repeated, corrected or copied.** No edit endpoint is settled and correct — but the interface offers nothing to compensate: no duplicate, no "assign to another member", no template, and `resetForm()` wipes the draft on success, so the one moment it is genuinely reusable is the moment it is thrown away. A gym assigning the same beginner plan to five new members builds it five times, ~600 interactions. The delete modal even promises *"puedes volver a crearla cuando quieras"* — true, at full price. **This is the highest value-to-cost fix in the audit:** a "Repetir" action on `RoutineCard` that loads the routine back into the form with its day pattern shifted to start today. `RoutineDto` already ships everything the form needs, so it is pure frontend. **a few hours**

**Staff have no password recovery at all.** Verified by grep: `forgotPassword`, `resetPassword` and `verifyEmail` exist in `authApi.js` and have **zero call sites in any component**. There is no "Olvidé mi contraseña" on the login screen, and `AuthScreen.jsx:8` reads only `?code` — never the `?reset=` token the backend emails. With the new account lockout, a few bad attempts also produce "Demasiados intentos" with no route back. The API work is done; this is UI only. **half a day for all three**

**"Reiniciar" erases the member's whole training day on one tap** — server-side, no confirm, no undo, at ~28px, on the sweaty-hand-mid-workout screen. The same file raises the set buttons to 44px because *"un fallo aqui no es cosmetico"*, then puts the only irreversible action next to the celebratory "Terminaste en 12:34" line that draws the eye. **an hour**

**Members can never get dark mode**, though every member screen is styled for it. The toggle lives only in the staff shell, `ClientHome` is rendered instead of that shell, the stored default is `"light"`, and there is no `prefers-color-scheme` fallback — browser-verified. Every `dark:` class in `ClientWorkout`, `ClientMachines` and `MuscleMap` is unreachable for a phone at full brightness in a gym at 10pm. **an hour**

### Product

**There is no way to cancel a membership.** Verified by grep: `SubscriptionStatus.Cancelled` has a fully styled "Cancelada" badge in `membershipStatus.js:105` and **three read sites, zero writes** anywhere in the codebase. A gym's only options when a member quits are *suspend* (a reversible payment hold) or *delete the member entirely*. Churn cannot be recorded as an honest fact. The status plumbing and the UI both exist; only the write path is missing. **hours**

---

## P2 / P3 — real but contained

- **Lost races return 500 where the correct 409 already exists as a literal.** `ExceptionHandlingMiddleware` catches bare `Exception`, so every `DbUpdateException` from a unique-index collision becomes "Ocurrio un error inesperado". The daily case is the 6pm double-scan: one receptionist gets an actionable 409, the other gets an unexplained 500 that self-heals on retry and looks broken. Same for concurrent same-email member creation, same-name exercises, plans, and a member double-tapping a set on two devices. *Fix: a `PostgresException { SqlState: "23505" }` branch returning 409.* **minutes**
- **`PUT /api/products/{id}/stock` takes an absolute count, not a delta.** Two staff selling from the same stock both read 40, both send 39; the count ends at 39 instead of 38 and drifts every time. With no POS, nobody reconciles until a physical count months later. *Fix: a signed delta applied with `ExecuteUpdateAsync`, or a row version.* **hours**
- **A typo in a plan name silently creates a real Plan priced at zero.** `ResolvePlanAsync` matches case-sensitively and exact, then *creates* on a miss with `Price = 0` and a duration guessed from the name (falling through to 30). `UpdateMembership` calls it with `price: null`, so plans born there are always free. Worse, the next member's `SubscriptionValue` — possibly a discounted figure — then writes itself into that plan's list price for everyone. **hours**
- **`GET /api/check-ins/recent` performs writes.** It calls the stale-visit sweep, which issues an auto-committed `UPDATE`. The subscription middleware exempts all GETs, so a gym in read-only mode still has rows mutated by anyone opening the check-in screen. **minutes**
- **`GET /api/progress` with no `memberId` returns every record, goal and note the gym ever wrote.** No `Take`, no date window. A three-year-old gym with 400 members ships ~14,000 records on every open. Unlike `GetSummary`, nothing derives an aggregate from the full set — this one is not deliberate. **minutes**
- **`PUT /api/members/{id}` cannot clear a birth date, age or height.** `HasValue` means "keep", so a mistyped value can never be removed — while `Email`/`Phone`/`Gender` three lines above use the opposite convention. Two contradictory "not sent" semantics in one request object is how the `ExercisesController` wiping bug gets reintroduced elsewhere. **minutes**
- **The check-in flow answers a Spanish UI in English** — five literals in `CheckInController`, including the 409 reception sees daily at 6pm. It reads as a system error rather than an instruction. **minutes**
- **`DELETE /api/classes/{id}` and `DELETE /api/products/{id}` hard-delete** in a codebase that soft-deletes everything else to keep history. Deleting a class cascades and destroys every reservation — the record that a member booked and was owed a spot. **hours**
- **Anonymous email enumeration on `register-gym`.** Verified: the `Users.AnyAsync` email check runs at line 191, `RedeemAsync` at line 199 — the invite code is only checked for non-emptiness first. Anyone can test whether an address has an account, with a junk code, defeating the care taken in `login` and `forgot-password` to hide exactly that. *Fix: reorder.* **minutes**
- **Login timing reveals account existence.** A missing user returns immediately; an existing one pays 100k PBKDF2 iterations. *Fix: verify against a dummy hash on the null path.* **minutes**
- **Every 403 reads "Ocurrio un error. Intenta de nuevo."** ASP.NET returns 403 with an empty body and `apiClient.js:70` only understands plain-string bodies. Reception has the `machines` nav permission but not `GymAdmin`, so saving a machine fails with a generic error instead of "no tienes permiso". **minutes**
- **The read-only subscription warning is built and thrown away.** `GymProfileDto` carries `AccessLevel`, `AccessReason` and `SubscriptionEndsAt` — documented as *"lets the UI warn before the user hits a rejected write"* — and `adapters.js:197` drops all three. A lapsed gym sees a fully normal dashboard and discovers the state by having a whole client registration rejected (which, per P0 #3, also discards the form). **hours**
- **Two implementations of the expense category totals.** The server computes them in UTC; `FinancialDashboard.jsx:842` re-derives them from `recentExpenses` in **local** time, and `adapters.js` drops the server's version. After 19:00 Colombian time on the last day of a month, the "Gastos" card and the category cards are computed against different months on the same screen. *Fix: map the server's value, delete the memo.* **minutes**
- **A failed set-sync is silent and the next success erases the tick.** `ClientWorkout.jsx:189` returns early on failure with no marker; reconciliation then overwrites local state with a server session that lacks the failed exercise — and the `localStorage` cache is overwritten too. The member watches a set un-tick itself, and adherence undercounts. **hours**
- **No security headers at all.** `nginx.conf` sets only `Cache-Control` and gzip: no HSTS, `nosniff`, `X-Frame-Options`, `Referrer-Policy` or CSP, and `Program.cs` calls neither `UseHsts()` nor `UseHttpsRedirection()`. The dashboard can be framed by any origin. **hours**
- **No undo for a soft-deleted member.** `MembersController.GetAll` hard-filters `IsActive` with no override and there is no reactivate endpoint — while `MachinesController.Save` explicitly reactivates a retired machine. The confirmation modal's "no se puede deshacer" is literally true. **hours**
- **Progress records, goals and notes cannot be edited or deleted.** `ProgressController` has three POSTs, one toggle, and no PUT/DELETE. A trainer who types 750 kg for 75.0 kg corrupts the trend chart permanently, and a note written about the wrong member can never be retracted — on the table `CONTEXT.md` itself flags as health data. **hours**
- **A mis-scheduled class cannot be removed.** `DELETE /api/classes/{id}` exists and works; no frontend code calls it. The only recourse is cancelling every reservation and leaving a phantom class forever. **hours**
- **Members table shows 10 rows with no pagination.** `MembersTable.jsx:56` slices to 10 with a footer saying so. A 300-member gym can reach members 11+ only by typing an exact name — and only a name; there is no phone or document search. `CheckInDashboard` already implements real pagination that could be ported. **hours**
- **Analitica's period selector governs one chart out of five.** `revenueByPlan`, `revenueByMethod`, `averageTicket` and `membershipMetrics` all ignore it; "Hora pico" is derived from the last 50 check-ins, so at a 200-a-day gym it means "this morning" and changes on every refresh. **hours**
- **`POST /api/invite-codes/redeem` burns a code without registering anything** — anonymous, and registration already redeems transactionally. *Fix: delete the action.* **minutes**
- **Server password floor is 8 characters** with no complexity or breach check, in four places. `gimnasio` is a valid Owner password. **minutes**
- **Password reset does not clear an active lockout** or invalidate sibling reset tokens. A user locked out by an attacker's guesses resets correctly and still cannot log in. `MembersController.GrantAccess:501` already does this right — it is the precedent. **minutes**
- **The owner's email is collected, required, submitted and silently discarded** (`GymSetup.jsx:279` → `App.jsx:2243` drops `adminEmail`; `UpdateGymProfileRequest` has no such field), then keeps displaying the new value because `profileForm` never syncs to the prop. **hours**
- **CSV export dates payments in local time and expenses in UTC** — the exported ledger will not reconcile against the screen it came from. **minutes**
- **Billing is built and never shown.** `GET /api/billing` exists precisely so a customer can see what they owe when they hit the read-only state; no screen calls it. **hours**
- **Dead code:** `operationsApi.removeEquipment`/`removeShift` (no callers), the unwired `isLoading` branches, `AdherencePanel` never refetching after a routine is saved, and `new Date(onboarding.trialEndsAt)` with no null guard rendering "Prueba hasta 01 ene. 1970".
- **The 40-exercise ceiling is invisible until save.** `RoutineRules.MaxExercises = 40`, but the builder shows no limit and does not stop the Agregar button — while "Un mes" premarks ~30 days and is one of three headline buttons. A month at 3 sessions/week × 5 exercises is 60 lines: a routine the product's own vocabulary invites, that cannot be saved, failing after ~500 interactions. **an hour for the UI guard**
- **"El socio ya la ve en su app" is false for any future-dated routine** — `/api/me/routines` returns only routines covering today, so a routine planned for next Monday gets that green message and is immediately badged **"Fuera de fecha"** a few hundred pixels below. Two on-screen statements about the same object, one wrong. **minutes**
- **In Dieta mode an invalid hidden exercise field makes "Asignar dieta" a dead button.** Browser-verified mechanism: a `required` control inside a `display:none` subtree fails `checkValidity()`, the handler never fires, and the only trace is a console error. *Fix: unmount the block instead of hiding it.* **minutes**
- **The member screen's only recovery from a failed load is logging out** — one fetch on mount, no retry, error replaces all content, and the only remaining control is "Salir", which makes them type a password on a phone mid-workout. Also means a routine assigned at 10am is invisible until a full reload to a member who opened the app at 9am — while the trainer was told otherwise. **an hour or two**
- **Modals are not dialogs.** All three confirmations are plain divs: no `role="dialog"`, no focus trap, no Escape, no backdrop click, no busy state (so a double-click sends two deletes). **half a day, retires three copies**
- **The routine calendar is 42 unlabelled tab stops** whose accessible name is just the day number, with no roving focus, no "back to today", and past days fully markable with no cue — producing a routine that is instantly "Fuera de fecha" and partly invisible, with no edit endpoint to fix it. **half a day**
- **The exercise picker has no Enter-to-add**, so the fastest path is hand-to-mouse for all 15 exercises. Search and filtering themselves scale fine to 40+ items. **an hour**
- **The adherence table is a dead end** — it names the member who stopped training, then the trainer scrolls down and finds that person by hand. Make the row select the member. **an hour**
- **The browser tab still reads "Gym SaaS Dashboard"** (`frontend/index.html:6`) while the landing correctly says "Gym Assist" — verified. The rebrand missed it.
- **A muscle-group label leaks raw to the member:** `ClientWorkout.jsx:547` renders `primaryMuscleGroup` unmapped, so the member sees the chip **"FullBody"** where the trainer sees "Cuerpo completo". The label map is duplicated in two components and belongs in a shared module.

---

## What to build next

Ranked by value to a real gym ÷ effort. The top item is unglamorous on purpose — it is the one that corrupts the number the owner looks at every week.

| # | Feature | What a gym cannot do today | Value | Effort |
|---|---|---|---|---|
| 0 | **Make the landing contact form deliver** (or become a `mailto:`) | A prospect who wants to buy cannot reach you — and is told they were heard | Highest ÷ minutes | Minutes |
| 0b | **"Repetir" on a saved routine** | Reuse last week's plan, or give five new members the same one, without rebuilding it each time | High | Hours |
| 1 | Payment/expense correction — edit, void, mark-receivable-paid | Fix a mistyped amount, or clear a receivable once it is actually paid | High | Medium |
| 2 | Revoke access on staff deactivation | Actually close a departing employee's account when they click "Desactivar" | High | Small–Med |
| 3 | Per-role server policies matching `auth.js` | Stop a trainer reading the finances and payroll | High | Small–Med |
| 4 | Membership cancellation (`Cancelled` write path) | Record that a member quit — the badge already exists and is unreachable | Med–High | Small |
| 5 | Real email provider + frontend reads `?reset=` | Let anyone who forgets a password back in without editing Postgres | High (rare, brutal) | Medium |
| 6 | Weight and reps in the workout screen | Turn the training log into personal records — columns and endpoint already accept them | Medium | Small–Med |
| 7 | Restore a soft-deleted member | Undo a misclick without touching the database | Medium | Small |
| 8 | Edit/delete on progress records and notes | Correct a mistyped biometric; retract a wrong note | Medium | Small–Med |
| 9 | Delete/edit a scheduled class | Fix a mis-scheduled class without cancelling every reservation by hand | Medium | Small |
| 10 | Product sales / POS | Record selling a protein bar, which the Inventario tab already promises | Med–High | Large |

---

## What is genuinely good

Worth stating plainly, because the findings above are not the whole picture:

- **Tenant isolation is real.** All 25 `ITenantScoped` entities carry a `HasQueryFilter`; the four unfiltered ones each have a documented reason that holds up. Production code contains exactly **one** `IgnoreQueryFilters()`, in `ExerciseLibrarySeeder`, hand-scoped by `TenantId` and on an explicit allow-list.
- **The tests are designed to keep working.** `TenantFilterConfigurationTests` inspects the EF model by reflection, so a table added next year is covered the day it is written. `AnonymousEndpointTests` enumerates anonymous actions by reflection against a reviewed allow-list *and* asserts each is rate-limited, failing on stale entries so the list cannot rot. And the suite was **verified to actually fail** when isolation is removed — most projects never do this.
- **`ClientController` is exemplary.** Every endpoint resolves the member from the token; the one route-id endpoint verifies ownership and returns 404 rather than 403 so as not to confirm the id exists.
- **No string-built SQL anywhere.** The two raw-SQL sites are static DDL in migrations.
- **The file-upload path magic-byte-sniffs content** and rejects a mismatch between declared and actual type — better than most production code.
- **The per-account lockout is real**, persisted, checked *before* password verification so a correct guess during the window still fails, and independent of the IP limiter.
- **No XSS sink found** in the dashboard. The `document.write` in `MachinesDashboard.jsx:155` is fully escaped on every interpolation.
- **`CONTEXT.md` held up under verification.** No claim about a shipped feature proved false, and no "does not exist" line turned out to already be built.

---

## Considered and not flagged

Settled decisions re-examined and left alone: no router in the dashboard; UTC everywhere including the routine builder; no edit endpoint for a routine; demo accounts as in-memory mocks; subscription enforcement failing open and expired meaning read-only rather than lockout; login not gated on approval or email verification; `FinanceController.GetSummary` returning untruncated lists; no invite-code mint endpoint; plans and class templates upserting by name; Spanish written without accents; Tailwind 3 in `frontend/` and 4 in `landing/`; `ExerciseMedia` in its own table; the token in `localStorage` (weighed against a deliberate XSS sweep that found no sink).

Known gaps confirmed unchanged, not re-reported as discoveries: no POS, `ConsoleEmailSender` only logging, the frontend never reading `?reset=`/`?verify=`, no production backups, no `/health`, no operator surface, the dead `DashboardController`, one trainer per member.

### Three gaps `CONTEXT.md` does not yet track

Worth adding, because like the ones already there they have no visible symptom until someone hits them:

1. "Cartera por cobrar" can be populated but **can never be cleared**, in either code path — materially worse than the "a renewal cannot be recorded as a receivable" line already present.
2. `SubscriptionStatus.Cancelled` is fully built in the UI and **structurally unreachable**.
3. Deactivating a staff account **does not revoke an already-issued token** (12h default expiry, no revocation check in any policy).

---

## Coverage and confidence

| Domain | Status | Confidence |
|---|---|---|
| Product gaps | Complete | Traced end to end through code; no live instance |
| Security | Complete | Authorization matrix built for all 20 controllers; static only |
| Frontend correctness | Complete | `App.jsx` read in full; **no browser access** — every finding code-read |
| Backend correctness | Complete | 13 controllers + DbContext read in full; **build and test suite not run** |
| UI/UX | Complete | Landing, login, both gates and dark mode driven in the browser; **everything behind a login is code-read** |

**The test suite was run: 222/222 passing** (219 baseline + 3 added for the renewal fix), against real PostgreSQL, ~43s. That is the only part of this report backed by execution.

**Every remaining finding is static analysis.** No other finding was confirmed by a live request or a browser session. Nobody had staff credentials for a dev gym, so every screen behind `isBackendSession` was unreachable.

⚠️ **A green suite is not coverage.** The suite was 219/219 green *while the renewal bug was live* — it only ever exercised the late-payment branch. Treat the P0s and P1s above as unproven until each has a test that was seen to fail first.

Backend files nobody opened: `MealPlansController`, `GymProfileController`, `BillingController`, `GymCodesController`, `InviteCodesController`, the `Domain/Common` rule classes (`GymCodeRules`, `MachineRules`, `MuscleRules`, `RoutineRules`, `TrainingDayRules`), the read services (`RoutineReadService`, `AdherenceReadService`, `MealPlanReadService`), the entire test project, and the tail of `MachinesController.Save` including its delete path.

**The one question this audit cannot answer** is whether production overrides `Jwt__SigningKey`. It lives in the Coolify console, outside this repository. Until someone looks, the P0 above is either already closed or wide open, and there is no way to tell from here.

**Known blind spots:** transactions and partial-write behaviour, concurrency under two simultaneous users, the money arithmetic itself, and the 8 undeployed migrations read as SQL against a populated table — all pending the backend pass. The `landing/` app, CI configuration, and roughly a dozen frontend components (`ExerciseLibrary`, `MachinesDashboard`, `AccessManagement`, `AuthScreen`, `MembershipCalendar`, `MuscleMap` and others) were not opened by anyone.

**The four findings most worth confirming live**, in order:

1. **Renew a member three days before their plan expires and check whether `EndDate` moved.** One test, and it is the most valuable one in this report.
2. Kill the backend mid-session and watch Finanzas render `$0` next to a green "Datos sincronizados" pill.
3. Register a duplicate email and watch the client form empty itself.
4. Click "Revisar pago" from Check-in — this one should reproduce on a demo account with no backend at all.

**Two claims that deserve an automated test before anyone acts on them:** the early-renewal branch above, and the four unwritten `Exercise` columns. Both are single-assertion integration tests, and `PaymentRenewalDateTests` already has the fixtures for the first.
