# Members, check-in and inventory

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Data-loss fix: duplicate SKU (July 18, 2026)

`InventoryController.Save` used to fall back to a lookup **by SKU** when no id was supplied:

```csharp
product ??= await _dbContext.Products.SingleOrDefaultAsync(p => p.Sku == sku, ct);
```

So registering a product whose code already existed did not create anything — it found the existing
row and overwrote its name, price, stock and minimum in place, returning **200**. A mistyped SKU at
reception silently destroyed a different product's data, with no error and no confirmation.

Now: creating with a SKU that is already taken returns **409 Conflict** and the existing product is
left untouched. Editing an existing product by id still works, including moving it to a free SKU;
moving it onto a taken one was already a 409 and still is. The comparison is now
**case-insensitive**, matching what the inventory screen already assumed (`App.jsx` compares SKUs
lowercased before calling the API), so `ABC-1` and `abc-1` are the same product to both sides.

The frontend already blocked this client-side, so nothing there had to change — the backend now
enforces what the UI assumed rather than trusting it. Covered by `InventorySkuTests` (5 tests),
including that two different gyms may still use the same SKU, since uniqueness is per tenant.

Note the same upsert-by-natural-key pattern still exists for **plans** (deduped by name) and **class
templates** (deduped by name). Those were deliberate and are far less destructive than the product
case, but they carry the same shape of risk if a name is reused.

## Forgotten check-outs close themselves (July 19, 2026)

A visit whose exit nobody recorded used to stay open forever, and that was **not cosmetic**: the
filtered unique index on `Attendances` (`"AccessGranted" = true AND "CheckedOutAt" IS NULL`) makes
`CheckIn` return 409, so **the member could not enter again**. The only cure, "Validar salida", is
offered only while the visit is still inside the 50 records the screen loads
(`getOpenAttendance` searches `attendanceLogs`, filled by `checkInApi.recent(50)`). In a busy gym
that is a day or two; after that the UI showed "Validar entrada" enabled, the click failed with the
raw English 409 (*"The selected member already has an active check-in"*), and there was **no way to
fix it from the interface at all**. "Personas dentro" also stayed inflated forever.

This was already happening: when this was implemented, `GymSaaS_Dev` held three open visits, two of
them abandoned since July 16 and 17.

The rule, in `Infrastructure/CheckIns/`:

- **A visit open for more than 12 hours is closed automatically.** Configurable via
  `CheckIn:AutoCloseAfterHours`; `CheckIn:AutoCloseStaleVisits=false` is the kill switch.
- **Why elapsed hours and not "end of day", which is the conceptually right rule:** the system does
  not store the gym's time zone anywhere. Everything is UTC, so a literal end-of-day cut would fire
  at 7pm Colombian time, with the gym full — worse than the bug. Twelve hours behaves like "the next
  day" and is time-zone independent. Doing it properly needs `TimeZone` on `Gym` first.
- **Why not just derive it at read time**, the way subscription expiry is derived: the index is
  enforced by PostgreSQL, so while the row still has `CheckedOutAt IS NULL` the next entry stays
  blocked no matter what the API computes. The row has to change. It is therefore written **lazily,
  when it matters** — inside `CheckIn` before the conflict check, and inside `GetRecent` so the
  counter is right as soon as the screen loads. Still no scheduler, same as everywhere else here.
- **The exit time is not invented.** `Attendance.AutoClosed` (new column, `AddAttendanceAutoClosed`
  migration, defaults false so existing rows are untouched) marks these, and `CheckedOutAt` holds
  *entry + 12h* — the cutoff — not the moment the sweep happened. A sweep running three days later
  must not claim the person left three days later. The UI shows **"Cierre automatico"** in the Salida
  column instead of a time, precisely so nobody reads a cutoff as an observation. If average stay
  time is ever computed, these rows must be excluded.

Files: `Domain/Entities/Attendance.cs`, `Application/Abstractions/IAttendanceMaintenanceService.cs`,
`Infrastructure/CheckIns/{CheckInOptions,AttendanceMaintenanceService}.cs`, `CheckInController`,
`AttendanceLogDto`, the `CheckIn` section in `appsettings.json`; frontend `adapters.js` and
`CheckInDashboard.jsx`.

Covered by `AttendanceAutoCloseTests` (6 tests). **Verified to actually fail:** setting
`AutoCloseStaleVisits=false` turns exactly 3 red (the blocked re-entry, the marking, and the
inflated counter) while the three that guard *live* visits stay green — which also proves the kill
switch works.

Verified in the browser on the QA gym: entry recorded, "Personas dentro 1"; the visit backdated 20h
in Postgres to simulate the forgotten exit; on reloading the screen the counter went to 0, the log
row read "Cierre automatico", and the member could **check in again normally** — the 409 that used
to be a dead end.

## Membership dates are read-only in the client profile (July 20, 2026)

The mini-calendar in the client profile (`MembershipCalendar.jsx`, rendered by `MemberDetail`) had
**editable** `Inicio`/`Fin` date inputs that wrote straight to `PUT /api/members/{id}/membership` on
change. Editing a membership's dates from that profile view was not intended, so the two inputs are now
**read-only display text** (formatted with the component's `formatDate`), with no date picker.

The rest of the calendar (month navigation, the highlighted range, the legend) is unchanged.
**Legitimate date changes still happen** through the renewal flow (`handleUpdateMembership` in
`App.jsx`, still called by `handleRenewMembership`) — only the direct edit from the profile was
removed. The now-unused `onUpdateMembership` prop was dropped from `MembershipCalendar` and
`MemberDetail`, and from the `MemberDetail` render in `App.jsx`; the `handleUpdateMembership` handler
itself stays because renewal uses it.

Files: `components/MembershipCalendar.jsx`, `components/MemberDetail.jsx`, `App.jsx`.

## Inventory products are paginated, 10 per page (Oct 19, 2026)

The Productos table in the Inventario tab shows 10 rows per page, with a "Mostrando X a Y de N
productos · Pagina A de B" footer and Anterior/Siguiente buttons (same pattern as the Finanzas
tables). Pagination is client-side over the already-filtered list; changing the search or the
category jumps back to page 1. Files: `components/InventoryDashboard.jsx`.

## Front-desk policy, stock deltas, class capacity lock (Nov 1, 2026)

- Check-in and Inventario use the new `FrontDesk` policy (owner, admin, reception); the trainer gets 403, as `auth.js` already implied.
- `PUT /api/products/{id}/stock` takes `delta` (applied in SQL on the current value; the +/- buttons) or `stock` (absolute; the number field, now saved on blur/Enter instead of every keystroke). The Operaciones budget limit is saved on blur/Enter too.
- `Reserve` locks the class row (`SELECT … FOR UPDATE`) before counting seats, and a unique filtered index `(GymClassId, MemberId) WHERE Status = 'confirmed'` backs the duplicate check. The migration first cancels any existing duplicate confirmed reservations (keeps the oldest).
- The client registration form waits for the server: it only clears on success, keeps one `memberId` across retries and disables the button while saving. "Guardar cambios" no longer needs the member's plan to exist.
