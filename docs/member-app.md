# Member app

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Member app access: gym code + client accounts (July 29, 2026)

First step of the plan in `especificacion-gimnasio.md` (its MVP #1: "Multi-tenant, registro con
codigo de gimnasio y autenticacion por roles"). Until now **there was no such thing as a client
account**: `Member` was a record with no password and no role, so every client-facing story in that
spec was blocked behind this.

**A client account is a `User` row with the new `Role.Client`, linked to its `Member` by
`User.MemberId`.** Not a password bolted onto `Member`: the whole account lifecycle already exists
and is tested on `User` (lockout, `UserToken` reset, `/api/auth/me`, the JWT with `tenant_id`), and
rebuilding that for a second identity type would duplicate the most security-sensitive code here.
The `Member` row stays the business record — `Subscription`, `Payment`, `Attendance` and
`ProgressRecord` keep their `MemberId` FKs untouched.

**`Gym.Code` — 4 digits, unique, stored as text.** Not `Slug` (name-derived, a URL identifier, not
something you read off a poster) and not `InviteCode` (single-use, registers a *gym*). Text, not an
integer, so `"0042"` stays `"0042"`. Nullable only for gyms that predate the column; the migration
backfills them by assigning a random permutation of the 10,000 possible codes, so they come out
unique by construction and without forming a guessable series. New gyms get one at registration.

🔴 **4 digits caps the platform at 10,000 gyms**, and as it fills, one mistyped digit lands on a real
*other* gym more and more often. That is why `GET /api/gym-codes/{code}` returns the gym's **name and
city** and the UI makes the member confirm it before anything happens — that confirmation is the only
thing between "I typed it wrong" and "I joined someone else's gym". When codes start colliding at
registration the length has to grow; `GymCodeRules.Length` is the one place to change.

**The trap this change had to close.** `TenantStaff` was `RequireAuthenticatedUser()`, which was
correct only while "authenticated" and "staff" meant the same thing. The moment a member could
authenticate, that policy would have let them read the full member list, the finances and the payroll
of their own gym — 11 controllers. It now requires an explicit role list. The roles are enumerated
rather than expressed as "not Client" so a future role does not get staff access by default.

**Accounts are created by reception, not self-service.** HU-01's self-registration needs a
confirmation email, and `ConsoleEmailSender` still only writes to the log; without that, a public
"activate my account" form would be both unusable and a way to ask the API whether any given email
belongs to a gym. So `POST /api/members/{id}/access` (staff-only) creates or **re-issues** the
account — the same call is how a member who forgot their password gets back in, since reset emails
are not delivered either. It refuses a member with no email (the email *is* the login) and returns
409 on a collision, because `Users.Email` is unique platform-wide.

**Login:** `LoginRequest` gained an optional `GymCode`. It is **required for `Role.Client`** — without
that the code step would be decorative, bypassable with one curl — and ignored for staff, who log in
exactly as before. A wrong code is rejected with the same generic message as a wrong password and
deliberately does *not* count toward the lockout: picking the wrong gym is not guessing a credential.

**Frontend:** `AuthScreen` gained a `Personal` / `Soy socio` tab pair. The member branch is
`GymCodeGate` (4-digit field → confirm the gym → login). The confirmed gym is remembered in
`localStorage` under `gymassist-client-gym`, separately from the session, so a returning member goes
straight to email+password; "Cambiar gimnasio" clears it. `signInLocalUser` returns early for
`role === "client"` — otherwise `loadWorkspace` would fire its 11 staff calls, all 403 for that
token, and the first thing a member saw would be the red error banner.

`ClientHome.jsx` is their screen, deliberately separate from the management shell: with no entry in
`roleConfig` a member would otherwise land on a dashboard with every tab hidden. It reads
`GET /api/me/summary` (`ClientController`, policy `Client`), which resolves the member **from the
token**, never from a route id.

Files: `Gym.Code`, `Role.Client`, `User.MemberId`, `Domain/Common/GymCodeRules.cs`,
`API/Controllers/GymCodesController.cs`, `API/Controllers/ClientController.cs`,
`MembersController.GrantAccess`, `StaffController` (excludes clients from the list, the toggle and
creation), `Program.cs` (both policies), migration `AddGymCodeAndClientAccounts`;
`frontend/src/components/GymCodeGate.jsx`, `ClientHome.jsx`, `AuthScreen.jsx`, `gymCodeApi.js`,
`clientApi.js`, `session.js`, `App.jsx`, `authApi.js`.

Covered by `ClientAccountTests` (19 tests; the suite was **81** at that point, and is **133** since the
training domain landed later the same day). **Verified to actually fail:**
reverting `TenantStaff` to `RequireAuthenticatedUser()` turns exactly 2 of them red — the read
boundary and the write boundary — and names the endpoints that became reachable.

Verified in the browser against the real backend: the tab, code `4895` resolving to "QA Acceso
Socio / Bogota", the confirmation step, login, and a client home showing plan Mensual, 29/07/2026 →
28/08/2026, 30 days left. The network log for that session is exactly three calls — `gym-codes`,
`auth/login`, `me/summary` — no staff endpoint touched. Session survives a refresh; logout returns
to the remembered gym; staff login still reaches the full dashboard.

**What this step does NOT deliver:** routines. (When written, none of `rutinas`, `ejercicios`,
`maquinas` or `planes_alimentacion` existed. `maquinas` and `ejercicios` shipped later the same day —
see "Training domain: machines and the exercise library" — so what is still missing is `rutinas` and
`planes_alimentacion`.) `ClientHome` says so in plain words rather than showing an unexplained empty
calendar.

**Known gaps left open on purpose:**
- **No forced password change.** Reception sets the member's first password and it never has to be
  rotated. This matches what `StaffController.Create` already does for staff; fixing it means a
  `MustChangePassword` flag and a change-password screen, for both.
- **`Users.Email` is still unique platform-wide**, not per gym as the spec says. So one person cannot
  hold accounts at two gyms. The gym code makes the *UX* correct today; the index change was
  deferred because it also touches staff login and password reset.
- The member list does not show who already has app access, so the access button is one idempotent
  "give access" for both cases rather than create-vs-reset.

## The member screen becomes a workout screen (Aug 8, 2026)

`ClientHome` was a read-only list: the member saw "3 series x 10" and had to keep count in their head
or in the notes app. It is now something you use with one hand between sets, and it grew an exercise
history with a filter by body part. Four rounds of changes in one session, in the order they were
asked for.

### What the screen does now

- **Every set is a button.** Tapping set 3 marks 1-3 — sets are done in order, so "I'm on my third" is
  one tap — and tapping a marked set rolls back to before it. `Terminar` marks the whole exercise.
- **A rest timer built from data that was already there.** `RoutineExercise.RestSeconds` was being
  printed as text and nothing more; finishing a set now starts that countdown in a bar fixed to the
  bottom of the viewport. It deliberately does **not** fire after the last set of an exercise — the
  exercise is over, and a countdown there only delays the next one.
- **One session summary across every current routine.** A member can have two routines today (a weekly
  plan and the trainer's "hoy toca pierna" coexist — see `ClientController.Routines`), and counting
  them separately would show two half-full rings instead of one honest one. The ring counts **series,
  not exercises**: with three exercises, finishing one set would otherwise move it from 0% to 0%.
- **A session clock** that starts on the first completed set — not on page load, because members read
  their routine in the changing room long before touching a machine — and freezes when the last
  exercise is done, so the number stops being a stopwatch and becomes the result.
- **Mobile first.** Sticky header, 40 px tap targets, and the other days of a multi-day routine folded
  behind a toggle so a monthly routine cannot push today's work off a phone screen.

Both timers recompute from a stored end/start time on every tick instead of decrementing a counter.
A phone locks between sets and the browser throttles timers in a backgrounded tab — a counter that
subtracts would be wrong by exactly the amount of time the member was not looking at it.

### ~~🔴 What the member ticks off never reaches the backend~~ — fixed Aug 8, 2026

This section used to say there was no entity for "set completed", so the trainer saw nothing, another
phone started from zero and clearing browser data cleared it. **That is no longer true** — see "The
training log" below. `localStorage` stayed on as a cache, which is why the four storage functions are
still there.

### Sound, and what was removed

- **A chime on finishing an exercise**: two short rising notes, ~0.25 s, **synthesised with the Web
  Audio API** instead of shipped as an mp3 — no binary in the repo, no extra request on gym wifi, and
  it works offline. It fires only on the crossing into complete, never per set (a 30-set routine would
  become an alarm clock) and never twice for the same exercise.
- **A mute toggle** in the session card, remembered across sessions. An unexpected beep in a full room
  at six in the evening is exactly how someone decides to leave the phone in their pocket.
- **`+15s` was removed** from the rest bar. The asymmetry with `Saltar` is deliberate: cutting a rest
  short is the member's call, stretching it turns a prescribed interval into a suggestion.
- **`Deshacer` was removed**; a completed exercise now shows a plain `Hecho`. Correcting is still
  possible by tapping a marked set, and that is the correction people actually need ("I'm on 2, not
  3") rather than wiping a whole exercise with one stray tap.

### Bug fixed on the way

The membership badge showed **`ExpiringSoon` in raw English**. `ClientHome` carried its own status map
keyed `Expiring`, but the backend enum is `MemberStatus.ExpiringSoon`, so it fell through to the raw
name. It now uses the shared `membershipStatus.js`: it reads "Por vencer" and gives the member the
same colour reception already sees. Exactly the failure that file's own header predicted — two
equivalent maps that separate the moment one of them is touched.

### Exercise history, filtered by body part

`GET /api/me/routines/history` returns the routines assigned to the member over a window backwards, so
they can answer the question they actually ask: *how long since I trained legs?*

🔴 **It is the history of what was ASSIGNED, not of what was DONE**, for the reason above — the server
cannot claim anything was completed. Endpoint and screen are shaped so that when the completion table
exists it is cross-referenced here without the screen changing shape.

- **Windowed, not complete.** `ClientController.Routines` already carried the comment that the history
  "is a list that only grows"; that is still true. 90 days by default, 365 maximum
  (`RoutineRules.HistoryDefaultDays` / `HistoryMaxDays`). An out-of-range `?days=` is **clamped, not
  rejected**: a 400 on a read-only screen would leave the member with no history at all.
- `IRoutineReadService.ListAsync` gained a `since` parameter (both call sites updated). It filters on
  **`EndDate`, not `StartDate`** — a monthly routine that began before the window but reaches into it
  still contains days the member trained, and filtering by the start would drop it whole. `EndDate` is
  also the column the `(TenantId, MemberId, EndDate)` index can use.
- Filter chips per muscle group **with counts, derived from the data**, so only groups the member
  actually trained are offered; then days newest first, five at a time.
- **Today is excluded.** It is already the card at the top of the screen, and repeating it invites the
  question of whether the two are different things.
- **No exercise thumbnails here, on purpose.** Each one is a separate authenticated download
  (`ExerciseMedia`); ninety days of history is hundreds of them, and the member would pay several
  megabytes of mobile data to decorate a list that reads fine with a name and a coloured dot.

### Verified

- **Backend, end to end against the running API and local Postgres**, with a throwaway gym, a real
  member account and three routines (today, -3 days, -200 days): `/api/me/routines` still returns only
  today's; the history returns 2 and correctly omits the 200-day-old one; `?days=365` returns 3;
  `?days=99999` clamps to 365 and `?days=0` to 1; **no token → 401, an owner's token → 403**, so the
  `Client` policy holds on the new route.
- **Frontend**, by mounting the real components on a throwaway page with `fetch` stubbed — there is no
  member password to hand, and rewriting a real account's password hash to obtain one was not an
  acceptable way to get it. Covered: set marking and clamping, corrupt and stale `localStorage`
  (a `sets` that is a string, a session dated 2020, non-JSON), 0 → 100 % and the completion state, the
  rest bar reaching "¡Vamos!" with its screen-reader announcement, persistence across reload, the
  chime firing only on completion and honouring mute across a reload, the history counts, filter,
  pager and empty state, and no horizontal overflow at 320/375/768/1280.
- Contrast: white on `emerald-500` measures **2.4:1**, below AA, so the marked-set and finished-rest
  surfaces use `emerald-600` (3.77:1).

### 🔴 Not done

- **No automated test covers `/api/me/routines/history`.** It was verified by hand, but the suite is
  179 tests that CI runs on every push and this route has none — below the bar of the code around it.
  `ClientAccountTests` already holds the client-session and routine helpers, so the gap is cheap to
  close.
- Test data left in the local dev database: invite code `HIST012346` (consumed) and the gym
  `Historial QA 012346` with one member.
- No haptics, no screen wake lock, and no sound when the *rest* ends — the last one is arguably the
  more useful beep, since during a rest the member is precisely not looking at the phone.

Files — frontend, new: `src/dates.js`, `src/workoutSession.js`, `src/sound.js`,
`src/exerciseHistory.js`, `src/components/ClientWorkout.jsx`,
`src/components/ClientExerciseHistory.jsx`; changed: `src/components/ClientHome.jsx` (rewritten),
`src/clientApi.js`. Backend: `API/Controllers/ClientController.cs`,
`API/Controllers/RoutinesController.cs` (call site),
`Application/Abstractions/IRoutineReadService.cs`, `Infrastructure/Training/RoutineReadService.cs`,
`Domain/Common/RoutineRules.cs`.

## The training log: what the member actually did (Aug 8, 2026)

Specification §4.6, and the answer to the only question a gym asks about this product: *"did they
follow the routine?"* Until now the honest answer was "you don't know" — the member could tick off
every set and none of it left their phone.

`WorkoutSet` (`Domain/Entities/WorkoutSet.cs`, migration `AddWorkoutSets`): member, routine exercise,
date, set number, optional weight and reps, and the instant it was completed.

- **One row per series, not a counter.** A counter would be smaller and would draw the progress ring
  just as well, but weight and reps belong to *each* set (the first at 80 kg, the third at 70 when the
  member is spent) and they do not fit in one row without inventing a list. The count comes out of a
  `COUNT`; the sets do not come out of a count.
- **Weight and reps shipped with the first migration on purpose**, even though no screen collects them
  yet. They are the same table and the same migration now; adding columns later to a table with
  production rows in it is materially more work. They are nullable, and null means "not recorded" —
  deliberately not `0`, which would claim the member lifted nothing.
- **`Date` is stored even though `RoutineExercise` has one**, because that one is nullable and null
  means "every day of the routine": a circuit repeated Monday/Wednesday/Friday is *one*
  `RoutineExercise`, and without this column Monday's sets and Friday's would be indistinguishable.
  The server sets it in UTC, never the request — it is the date the member is judged on, so letting
  the client choose would allow filling in a week that never happened.

**The request carries the total, not an increment** (`{ completedSets: 3 }`, not "add one"). This is
what makes it idempotent, and it is not a micro-optimisation: a double tap, a network retry, or the
app open in two places would otherwise stack up sets. It also matches the UI exactly — tapping set 3
marks 1-3, tapping a marked set rolls back — so reconciling is "insert what's missing, delete what's
above."

Endpoints on `ClientController` (policy `Client`, member resolved from the token, never a route id):
`GET /api/me/workout`, `PUT /api/me/workout/{routineExerciseId}`, `DELETE /api/me/workout` (the
"Reiniciar" button — one call, because resetting with N calls can fail halfway and leave half a
session).

🔴 **Ownership is checked explicitly and the tenant filter is not enough.** Two members of the *same*
gym share a tenant, so the query filter happily reads a colleague's `RoutineExercise`; only the
`Routine.MemberId == token member` condition stops an id copied from another member being logged as
your own. Removing that one condition turns exactly one test red
(`A_member_cannot_mark_sets_on_another_members_routine`) while the cross-gym test stays green — which
is the proof that the two mechanisms cover different holes.

**Not validated: that the exercise is scheduled for today.** Deliberate. The server's day is UTC, and
in Colombia (UTC-5) a member training after 19:00 is already on the server's next day. Refusing the
mark there would break training at the busiest hour of the evening, in exchange for nothing — logging
a set of an exercise that was assigned to you is at worst a day out of place.

`localStorage` was kept as a **cache**, not left behind: the screen paints the last known state on the
first render instead of waiting on the network (a member opens their phone between sets, and half a
second of spinner is felt far more here than anywhere else), and if the PUT fails on gym wifi the mark
survives and the next tap — which sends the total — corrects the server. The server always wins once
it answers.

### Verified

- **`dotnet test` — 219 passed, 0 failed** (195 before; 13 new in `WorkoutLogTests`, 11 in
  `AdherenceTests`). **Proven to actually fail**: dropping the ownership condition turns
  `A_member_cannot_mark_sets_on_another_members_routine` red, and only that one — the cross-gym test
  stays green, which is what shows the tenant filter and the explicit check cover different holes.
- **Migration read before applying** (the habit this project earned the hard way): pure addition, one
  new table, no `ALTER` on an existing one, both new numeric columns nullable — none of the
  scaffolded-default risk that `AddTrainingDomain` had. Applied to local Postgres.
- **End to end against the running backend, through the real frontend modules** (`clientApi.js`,
  `workoutSession.js` imported from the dev server, not reimplemented): marking 3 of 4 sets, then
  **wiping the `localStorage` cache entirely** and reading the session back from the server still
  returned 3 — which is the whole point and the one thing the old implementation could never do. Also
  confirmed: the same total sent three times stays 3, rolling back to 1 deletes the sets above,
  completing both exercises rings 7/7 = 100 %, and reset empties the day.
- Test data left in the local dev database: invite code `PRUEBA003` (consumed) and the gym
  `Gimnasio Series QA` with the member `socia.series602917@gymassist.test` / `SociaSeries2026!`, gym
  code `0560`. Free invite codes remaining: **`SMOKETEST2026`** (`PRUEBA002` was already gone).

### The trainer's side: the adherence panel (same day)

The write half above is invisible to the person paying for the product without this. `GET
/api/routines/adherence?trainerId=&days=` (`IAdherenceReadService` /
`Infrastructure/Training/AdherenceReadService.cs`, policy `TrainingAuthor` like the rest of routines)
crosses what was prescribed with what was marked, and `components/AdherencePanel.jsx` sits at the top
of the Rutinas tab — above the assignment form on purpose, because the first thing a trainer wants on
opening that screen is who is *not* keeping up, not who to assign to next.

- **Assigned is counted day by day, not per routine.** An exercise with no date counts for every day
  of its routine and one with a date only for that day; two current routines both add work (the
  weekly plan *and* "hoy toca pierna"), so counting one would inflate the percentage.
- 🔴 **`?trainerId=` here means the *member's* trainer (`Member.TrainerId`), while the same parameter
  on `GET /api/routines` means the one who signed the routine.** Deliberate and documented on both:
  there the question is "what did I prescribe?", here it is "how are my clients doing?", and a
  colleague covering an absence should not make a member vanish from their own trainer's list.
- **The percentage is clamped to 100, the raw counts are not.** Marking does not require the exercise
  to fall on today (see above), so completed can exceed assigned; hiding that in a 100% would be
  worse than showing both numbers.
- Sorted **worst first**, and the summary leads with "sin entrenar" — the screen exists to find people
  falling off, not to congratulate the ones who aren't.
- 🔴 The query **must never touch `ExerciseMedia`** — the same trap as the library listing, but worse
  here because this one sweeps every routine in the window. Pinned by
  `Reading_the_adherence_never_reads_the_media_bytes` using `SqlRecorder`; without it the test would
  be a false negative, since the response is byte-identical either way.

### 🔴 What this does NOT include

- **No screen collects weight or reps.** The columns and the endpoint accept them (verified), the UI
  does not offer them yet. That is what unlocks personal records and progression charts.
- `GET /api/me/routines/history` still returns what was **assigned**; it does not yet cross-reference
  what was completed, though both are now in the database and the endpoint was shaped for it.
- **No nutrition adherence.** The member can read the meal plan and cannot tick anything off, so the
  training half is now measurable and the eating half is not.
- The adherence panel lists only members **with a routine in the window**. Someone who trained with no
  routine assigned does not appear — there is nothing to be adherent to — which is defensible but
  means the panel is not a complete attendance view.

## The member can see the gym's machines (Aug 8, 2026)

The member screen already answered "which machine does *this exercise* need" — `ClientWorkout` has
printed name · internal code · zone since July 29 (HU-13) and the "Maquina no disponible" warning
with its alternative (HU-14). The opposite question had no answer anywhere in the app: **what does
this gym have, and what can I use today**, independent of what the trainer assigned.

`components/ClientMachines.jsx` (new) is that catalogue, folded into `ClientHome` between the meal
plan and the exercise history.

**No backend change at all.** `GET /api/machines` was already on the `TrainingRead` policy — the one
policy deliberately widened to include `Client`, because it serves the gym's own catalogue and no
data about people. It already excludes retired machines (`IsActive`) and already orders by zone then
name, which is exactly how the screen groups them. `clientApi.fetchGymMachines` delegates to the
existing `machinesApi.list()` rather than repeating the URL, so the route still lives in one file.

- **Folded by default.** `ClientHome`'s own header comment says the day's work goes first and the
  rest folds; this is reference material and the screen is already long on a phone. The collapsed
  header carries the one number worth a glance — "6 disponibles de 9".
- **Grouped by zone, with a filter** that only appears when there is more than one zone. Machines
  with no zone group under "Sin zona" rather than floating loose: they exist for real, because an
  asset created from Operaciones is born with neither zone nor internal code.
- **The internal code is rendered in mono and is the second line of every row.** It is what is taped
  to the machine, so it — not the name — is how a member actually finds it on the floor.
- **`NextMaintenance` shows only on a machine that cannot be used** ("vuelve el 12/08/2026"). On a
  working machine the date answers a question nobody asked; on a stopped one it is precisely what the
  member would otherwise walk to reception to ask.
- `ExerciseCount` is deliberately not shown — it is a staff metric (it exists so an admin can see
  what putting a machine into maintenance will break), and it means nothing to a member.

🔴 **"Disponible" here means the inventory status, not that the machine is free right now.** Nothing
in the system records occupancy, so this screen cannot say whether someone is on it. The badge says
"Disponible" and never "Libre" on purpose: promising the second while holding only the first sends
the member across the gym to an occupied machine. Real-time occupancy would need a new entity plus
per-machine check-in — and this codebase already knows how that ends, since ordinary gym check-outs
are forgotten often enough to need the 12-hour auto-close.

**This also unblocks HU-12's QR.** The label printed from Maquinas has no QR because "a code has to
lead somewhere" and the member-facing machine page did not exist. It does now, so the QR can be
generated in the browser from that URL — though the deep link into a single machine is still to be
built; today the catalogue is one collapsible list, not a per-machine route.

**Verified in the browser** against the real backend, on a QA gym seeded with 10 machines covering
every branch: 9 render and the retired one does not (the server's `IsActive` filter), the header
counts 6 available of 9, the zone filter narrows to a single group with the right `aria-pressed`,
units show as `×2`/`×3`/`×4`, the machine with no code reads "Sin codigo", the no-zone one lands
under "Sin zona", and "vuelve el 12/08/2026" appears on the maintenance machine that has a date and
not on the one that does not. Dark mode checked (emerald-300 / rose-300 on their 950 backgrounds).
`npm run build` passes.

One defect was found and fixed during that check: the collapse toggle had an `<h2>` **inside** the
`<button>`, which is invalid HTML (a button takes phrasing content) and, more to the point, took the
section out of the heading outline — the way a screen-reader user navigates to it. The `<h2>` now
wraps the button instead.

Files: `components/ClientMachines.jsx` (new), `components/ClientHome.jsx`, `clientApi.js`.

## Fixes from the UI/UX review of the training flow (Aug 8, 2026)

A UI/UX review agent (`.claude/agents/ui-ux-reviewer.md`, the first agent definition in this repo)
went over the routine flow. Four of its findings were fixed the same day; the rest are listed under
"Still open" below.

### An exercise can now be assigned to more than one day

🔴 **The biggest one, and it was a frontend-only restriction.** `addExercise` deduplicated by
`exerciseId`, and the picker rendered an already-added exercise `disabled` with "· agregado". So
sentadilla on Monday 5x8 *and* Friday 3x12 could not be built — nor could any torso/pierna split, nor
any program where a lift repeats with a different prescription. The only workaround was "Todos los
dias", which is a different prescription, so the routine either lied or lost the exercise.

The server never had this rule. `RoutinesController.Create` uses `.Distinct()` **only** for the
"do these exercises exist" check, then writes one `RoutineExercise` per item with its own `Date`,
`Sets`, `Reps` and `Position`; `ParseLine` has no uniqueness rule and the index on `RoutineExercises`
is `(RoutineId, Position)` and **not unique**. Verified in the controller and in the DbContext before
changing anything — the whole fix was safe precisely because the backend already supported it.

What it cost: the identity of a form line could no longer be the exercise. Every line now carries a
`lineId` from a module-level counter (`nextLineId`), and `updateLine` / `removeLine` / the React
`key` all use it. A counter and not a uuid because the id never leaves the open form — it is not
sent to the server and never stored. The picker no longer disables an added exercise; it now reports
`· ya agregado` / `· ya agregado ×N`, because adding one twice by accident still happens and is worth
saying.

**Consequence worth knowing:** this also unblocks the "Un mes" scope, which was effectively unusable
for per-day programming — 12 sessions x 5 exercises needed 60 *distinct* exercises, over the
`MaxExercises = 40` cap and over most gyms' libraries. That cap is a size guard, not a business rule,
and it only ever read as a ceiling because of the de-dupe.

### The session stopwatch no longer dies on a mis-tap

Tapping an already-marked set N sets the count to N−1, so one tap on set 1 dropped the exercise to
zero. When that emptied the day, the member also lost the elapsed time the screen makes a point of
celebrating ("Terminaste en 12:34").

The cause is that **`startedAt` is derived, not stored**: `ClientController.BuildSession` returns the
`Min(CompletedAt)` of the surviving `WorkoutSets`. So undoing the earliest set of the day moves the
session start *forward*, and undoing the last one erases it — the optimistic update preserved it
correctly and then the server round-trip overwrote it (`sessionFromServer`).

`useWorkoutSession`'s `update` now takes `{ keepStart }`, and when set keeps the earlier of the local
and server values. Within one day the real start cannot move later, so the minimum is the honest
answer. `Reiniciar` deliberately does **not** pass it — that is the one action that should clear the
clock. A stale value cannot survive to the next day either: `loadWorkoutSession` discards anything
whose `date` is not today.

The proper fix is a stored session-start column rather than a derived one; this is the small version
that does not need a migration.

### The rest bar no longer contradicts the card

The countdown kept running for a set the member had just unmarked. It is now dismissed when the count
goes backwards, scoped to the exercise the rest belongs to.

### Touch targets and one duplicate accessible name

Set buttons were `h-10 w-10` (40px) with `gap-1.5` (6px), below the 44px iOS/Android minimum — in the
app's hardest physical context, one-handed and sweaty, where a mis-tap fires the bug above. Now
`h-11 w-11` (44px) with `gap-2`. "Terminar" was the *smallest* control at 36px despite being the
highest-consequence one; now `py-3` (44px). Checked at the 375px preset: still one row, no horizontal
overflow.

Every "Terminar" button also announced itself as just "Terminar", so a screen-reader user could not
tell which exercise they were completing. It now carries `aria-label={`Terminar ${exerciseName}`}`,
matching what the set buttons above it already did.

### Verified

Member side, in the browser against the real backend: `startedAt` survives a mis-tap on set 1
(held at the same epoch while the header kept counting, where it previously went to `null`), the rest
bar appears at 01:30 and clears on undo, set buttons measure 44x44 with 8px gaps, both "Terminar"
buttons carry distinct accessible names, no horizontal overflow at 375px. `npm run build` passes.

🔴 **The `RoutineBuilder` change is NOT browser-verified** — the builder is gated on
`isBackendSession` and no staff credentials were available in that session (demo accounts are
in-memory mocks with no token). It is verified by reading both sides plus the build. `CONTEXT.md`
documents working QA staff logins for `Gimnasio Cobro QA`; assigning one routine with the same
exercise on two different days is the check that closes this out.

### Still open from the same review

- **No preview of what the member will get until after saving.** The day-grouped view exists only on
  saved routines (`RoutineCard`/`RoutineDay`), so a trainer verifies a 15-line routine by reading 15
  dropdowns — and with no edit endpoint, one wrong day costs a full rebuild. The existing
  `RoutineDay` grouping would render the in-progress lines as-is.
- **"Todos los dias" is the default day** on a scope that premarks 7 consecutive days, so adding 15
  exercises and touching nothing ships the member 15 exercises a day for a week. The most destructive
  option is reached by doing nothing.
- **Switching client mid-build silently re-aims the loaded form at the new member.** Typed work is
  kept (useful for "same routine for my next five clients") but the only cue is the heading. Evidence
  it is unintentional: `RoutineDaysCalendar.jsx` documents an effect for "al elegir otro socio" that
  can never fire, because selecting a member never changes `days`.
- **~123 interactions** for a realistic 3-day, 5-per-day routine, ~30 of them the per-line day
  dropdown. The day-shaped rebuild of the builder is what removes those.
- Delete-confirmation modal is not keyboard-dismissible; picker has no Enter-to-add; several
  placeholder-only inputs lack labels; `toggleDay` calls `setLines` inside the `setDays` updater
  (idempotent today, will double-fire under StrictMode).

Files: `components/RoutineBuilder.jsx`, `components/ClientWorkout.jsx`.

## Member performance dashboard

Added Oct 4, 2026. The member now has a second tab — **"Mi Rendimiento"** — between "Hoy" and
"Máquinas" in `ClientHome.jsx`. The tab shows a full performance view for the last 30 days (or
7–90, configurable via `?days=N`).

### What changed

**Routine grouping in `ClientWorkout.jsx`**

Before this change, when a member had two active routines whose windows overlapped the same day,
the screen rendered two separate cards with identical dates. Now `groupRoutinesByPeriod(routines,
today)` groups all routines that share `startDate + endDate` into a single card. Exercises inside
each group are numbered sequentially (`1`, `2`, …), their notes are merged, and "Otros días" is
de-duplicated.

**New DTOs — `Application/DTOs/Client/ClientMetricsDtos.cs`**

Four records:
- `ClientMetricsResponseDto` — the top-level envelope (KPIs + day list + weight history).
- `WeightHistoryPointDto(DateOnly Date, decimal WeightKg)` — one point on the weight-trend chart.
- `ClientDayWorkoutMetricsDto` — one calendar day: date, duration in minutes, assigned sets,
  completed sets, overall status (`Completo` / `Incompleto` / `No realizado`), and exercise list.
- `ClientDayExerciseMetricsDto` — one exercise in a day: name, muscle group, sets assigned, sets
  done, status, and max weight lifted.

**New backend endpoint — `GET /api/me/metrics?days=30`**

Added to `ClientController.cs` (policy `Client`; member resolved from JWT via
`CurrentMemberIdAsync`). The endpoint:
1. Reads the member's current `WeightKg` from `Members`.
2. Reads body-weight history from `ProgressRecords` (only rows with `WeightKg != null`).
3. Loads all active `Routines` (with their `Exercises` → `Exercise`) that overlap the window.
4. Loads all `WorkoutSets` the member completed in the window.
5. For every day that has either an assigned exercise **or** a completed set, builds a
   `ClientDayWorkoutMetricsDto`: compares assigned sets vs done sets per `RoutineExercise`,
   computes duration as `max(CompletedAt) − min(CompletedAt)` in minutes (minimum 1 min when at
   least one set exists).
6. Returns global KPIs: total days trained, average duration, adherence %, initial/current weight
   and delta.

**EF Core projection fix (important, applied Oct 4, 2026)**

The original LINQ projection called `.ToString()` on `Exercise.PrimaryMuscleGroup` (an enum)
inside the EF Core `Select`. Npgsql cannot translate that to SQL and throws at runtime. The fix:
- Project as `(MuscleGroup?)` inside the EF query (translatable).
- Call `?.ToString()` in memory when building the DTO (after `.ToListAsync()`).

**New frontend API — `clientApi.js`**

```js
fetchClientMetrics(days = 30)   // GET /api/me/metrics?days={days}
```

**New component — `ClientMetricsDashboard.jsx`**

Renders:
- **KPI row**: Días entrenados, Duración promedio (minutes only — e.g. `45 min`), Adherencia %,
  Peso inicial → actual with delta arrow.
- **Weight-trend SVG chart**: polyline over `weightHistory` points; hidden when no data.
- **Day selector**: one pill per active day, ordered newest-first; badges are color-coded
  (green = Completo, yellow = Incompleto, grey = No realizado / Sin entreno).
- **Day detail card**: for the selected day shows total duration, total sets ratio, and a list of
  exercises with name, muscle group, set count, and a status pill.
- **Activity bar chart**: 30 small bars, one per day in the window, height proportional to
  completed sets, colour-coded by status.

**Top tabs in `ClientHome.jsx`**

The member screen now has three top-level tabs:

| Tab | Component |
|-----|-----------|
| Hoy | `ClientWorkout` (unchanged) |
| Mi Rendimiento | `ClientMetricsDashboard` (new) |
| Máquinas | `ClientMachines` (unchanged) |

Tab state lives in `activeTab` (`useState('hoy')`). No router change needed.

### Current state (as of Oct 10, 2026)

- **Build**: `dotnet build … -t:Compile` → 0 errors, 0 warnings ✅; `npm run build` → clean ✅.
- **Runtime**: The backend process (PID 33472) was spawned by Visual Studio at 09:30 on Oct 4
  **before** the endpoint was written, so it does not have the `/api/me/metrics` route in its
  routing table. The member sees "Ocurrio un error. Intenta de nuevo." until VS is restarted
  (`Shift+F5` → `F5`). Once restarted the tab will load correctly.

### Files changed

| File | Change |
|------|--------|
| `frontend/src/components/ClientWorkout.jsx` | `groupRoutinesByPeriod` — merged same-day cards |
| `frontend/src/components/ClientHome.jsx` | Top tabs: Hoy / Mi Rendimiento / Máquinas |
| `frontend/src/components/ClientMetricsDashboard.jsx` | **New** — full performance dashboard |
| `frontend/src/clientApi.js` | `fetchClientMetrics(days?)` added |
| `backend/src/Application/DTOs/Client/ClientMetricsDtos.cs` | **New** — four DTO records |
| `backend/src/API/Controllers/ClientController.cs` | `GET /api/me/metrics` endpoint added; EF projection fix |

---

**Oct 31, 2026 — the member's "Máquinas" tab is gone.** `ClientHome` now has only "Hoy" and "Mi
Rendimiento", and no longer fetches `/api/machines`. What a member needs about a machine already
shows on each exercise of the routine (name, code, zone, "Maquina no disponible" + alternative).
`ClientMachines.jsx` and `clientApi.fetchGymMachines` are kept, unused, for the planned per-machine
QR page (only members of that gym, with an active membership, will be able to open it).

**Oct 31, 2026 — a finished workout no longer keeps counting.**

The bug: a member finished at "00:17", switched to "Mi Rendimiento" and came back, and the time
had grown.
- The clock only stopped updating; it never stored when the workout ended.
- `ClientHome` renders only the active tab, so `ClientWorkout` unmounted. On return it computed
  `now − startedAt` again, which counts the time spent on the other tab.
- Reloading or opening the app on another phone did the same.

The fix:
- **Backend.** `WorkoutSessionDto` gained `LastSetAt` (the latest `CompletedAt` of the day, null when
  there are no sets). `BuildSession` fills it next to `StartedAt`.
- **Frontend.**
  - The session in `workoutSession.js` keeps `lastSetAt`, both from the server and in the cache.
  - `ClientWorkout` sets it locally when a set is marked.
  - `useElapsedSeconds` shows `lastSetAt − startedAt` once the routine is complete.
  - A cache from before this change, with no `lastSetAt`, stays frozen as before until the server
    answers.

Tests:
- New `WorkoutLogTests.A_finished_session_keeps_the_time_of_its_last_set` checks that the value is
  the same when the session is read again later.
- `Marking_zero_clears_the_exercise` also checks that `lastSetAt` is null.
- 254/254 pass.

In the browser, mounting `ClientWorkout` against the dev server:
- finished at 00:02;
- unmounted for 3 s, as switching tab does;
- mounted again: still 00:02. Before the fix it would read about 00:08.

**The day used to be the UTC day.** That was fixed the same day; see "The day is the gym's day, not
UTC's" in `docs/backend.md`.

## The muscle map is gone from the workout card (Nov 1, 2026)

The front/back body figure (`MuscleMap`) no longer appears in the member's exercise panel, with or
without a photo — the catalogue photos already paint the worked muscles, so it was duplicated. An
exercise with neither photo nor animation therefore has no "Ver que musculos trabaja" link any more
(it would open an empty panel); the muscle group still shows as a chip. The staff exercise library
and the muscle filter keep `MuscleMap`. File: `components/ClientWorkout.jsx`.

## A finished exercise stops the rest timer and locks its sets (Nov 1, 2026)

- Completing an exercise (last set or `Terminar`) now clears that exercise's rest bar; before, the
  countdown from the previous set kept running under a card that already said "Hecho". The rest is
  matched by `item.id`, not by exercise name.
- Once "Hecho", the set buttons are `disabled`: the exercise cannot be un-marked that day. Only
  `Reiniciar` (the whole session) undoes it. There is deliberately no per-exercise undo button.
- Note: `Gimnasio Animacion QA` is also past its trial now, so its set pushes answer 402.

## Weight per set, effort and pain; the trainer's "Entrenamientos" view (Nov 1, 2026)

- **The member logs each set.** `ClientWorkout` shows one row per set (Kg, Reps, ○/✓) instead of the button strip. Each row is prefilled with, in order: what was already saved, the previous row's value (if set 2 went up to 45, set 3 proposes 45), the trainer's suggested weight, and the same set from the last session. Marking a row marks the earlier ones; only the last marked row can be unmarked; a done row's weight can be corrected on blur. A finished exercise stays locked, but "Senti dolor" can be set after (the effort 1–10 selector was removed on request; the API still accepts `rpe`). "La vez pasada (fecha): 50 kg × 8 · 55 kg × 8" appears above the rows.
- **API.** `PUT /api/me/workout/{routineExerciseId}/sets` takes the full state `{ sets: [{ setNumber, weightKg, reps }], rpe, pain }` and reconciles (idempotent, like the count endpoint, which stays for old clients). `WorkoutSessionDto` now carries each exercise's `sets`, `rpe`, `pain` and a `previous` list (last session per exercise id, 180-day lookback). `WorkoutSet` gained `Rpe` and `Pain` (per exercise, repeated on its sets).
- **Suggested weight.** `RoutineExercise.TargetWeightKg` (optional, 0–500), field "Peso sugerido (kg)" in the routine builder; shown to the member as "40 kg sugerido".
- **Trainer view.** `GET /api/routines/log?memberId=&days=` (TrainingAuthor; a trainer only gets their own members, others 404) returns sessions day by day (prescribed vs done per set, pain) and per-exercise progression (max weight per day, volume, best). The member profile has a third section, "Entrenamientos" (`MemberTrainingLog.jsx`), for owner/admin/trainer on real sessions.
- Bodyweight exercises: leave the weight empty. Units are kg only. Cardio still logs reps (no minutes/distance yet).
- Tests: `WorkoutWeightLogTests.cs` (11). Migration `AddWorkoutSetDetail` (additive).
- **Weight picker and kg/lb (Nov 1, 2026).** The weight of each set is no longer typed: it is a `<select>` (native wheel on phones) flanked by − and + that step to the neighbouring value, plus "—" for bodyweight. Steps: kg 0.5 up to 20, 2.5 up to 100, 5 up to 300; lb 1 up to 50, 2.5 up to 200, 5 up to 660. A "kg | lb" toggle in each exercise's Series header switches the whole workout; the choice is remembered per phone (`localStorage` `gymassist-weight-unit`). The server always stores kilos (`frontend/src/weightUnits.js` converts at the screen edge), so the trainer's view and "la vez pasada" stay consistent; "la vez pasada" and "kg sugerido" are shown in the chosen unit. Changing the weight of an already-marked set saves immediately.
- **Set steppers (Nov 1, 2026).** Weight and reps share one `Stepper` (ClientWorkout.jsx) in three rounded pieces: a round −, the value in a rounded pill (a `<select>`, so tapping it opens the full list) and a round +. (A gradient pill like the user's reference was tried for reps and dropped on request.) Reps go 1–50 one by one, "—" = not logged; changing either on an already-marked set saves at once. The set number lives in the mark button (number, then ✓) so both controls fit at 375 px; column titles are small ("Peso (kg)", "Repeticiones", "Serie", 10px).
- **Finished exercises collapse (Nov 1, 2026).** Once an exercise is done its card shows only the image (with the ✓ badge), the name and the chips under the name (sets × reps, suggested weight, muscle group, rest). Machine, notes, availability warning, the media panel, the play overlay and the whole set log (including "Senti dolor") are hidden, so the remaining exercises move up the screen. A "Ver series / Ocultar series" toggle under the chips expands the set log again, read-only (the exercise stays closed; only "Senti dolor" can still be changed). "Reiniciar" is still the only way to reopen the exercise itself.

## Member assessment, health-data consent and meal log (Nov 1, 2026)

- **Consent first.** `Member.HealthDataConsentAt` is set only by the member from the app (`PUT /api/me/consent`, revoked with `DELETE`). Without it the server stores and shows nothing of the assessment or the meal log (writes → 409, staff reads → empty with `consentAt: null`). Revoking hides everything from staff at once; rows are kept. The app shows "Ayuda a tu entrenador a conocerte" with the explanation and an explicit checkbox before anything is asked ("Ahora no" hides it for the day).
- **Assessment** (`MemberAssessment`, one row per evaluation, never overwritten): daily life (occupation, activity level, sleep, other activities), availability (days/week, schedule, minutes, experience), health (injuries, conditions, medications, medical clearance), goal and eating habits (meals/day, water, allergies, restrictions, supplements, a normal day). Options are validated against `AssessmentRules`. The member fills it as a 4-step questionnaire ("Cuentanos de ti", `AssessmentForm stepped`); afterwards a compact row offers "Actualizar" and "Retirar autorizacion". Staff: profile tab **"Evaluacion"** (`MemberAssessment.jsx`) shows the latest grouped answers, a ">90 dias" warning and earlier ones, and "Nueva evaluacion" (only with consent). **Rutinas** shows `AssessmentSummary` (injuries/conditions in red, goal, availability, experience) above the routine form, or a warning when there is none.
- **Meal log** (`MealLog`, unique per member/day/meal): under each meal of today's diet the member taps "Lo cumpli / A medias / No" and can add what they ate. The trainer's profile tab "Entrenamientos" is now **"Seguimiento"**: each day shows the meals next to the workout (days with only meals appear too) and a "Dieta cumplida" percentage (done = 1, partial = 0.5).
- **API.** Member: `GET/POST /api/me/assessment`, `PUT/DELETE /api/me/consent`, `GET /api/me/meals?days=`, `PUT /api/me/meals/{Breakfast|Lunch|Dinner}` (`status` null unmarks). Staff (`AssessmentsController`, TrainingAuthor — reception gets 403, a trainer only their own members): `GET/POST /api/members/{id}/assessments`, `GET /api/members/{id}/meals?days=`.
- Not done yet: the public privacy policy (`landing/public/privacidad.html`) does not describe health data yet — needs a legal review; the member's "Mi Rendimiento" does not show diet adherence.
- Tests: `AssessmentTests.cs` (8). Migration `AddMemberAssessmentsAndMealLogs` (additive).

## The member can switch day/night mode (Nov 16, 2026)

The member header (`ClientHome.jsx`) has the same sun/moon button as the staff dashboard, next to "Salir". It uses the theme App already keeps in `localStorage["gym-theme"]` (App passes `isDarkMode` and `onToggleTheme`), so the choice persists and is shared with the staff view on the same browser. The member screens already had `dark:` styles; Hoy and Mi Rendimiento were checked in both modes.

## Fixes from the design review of the member app (Nov 16, 2026)

From a `/design-review` audit (report in `~/.gstack/projects/JohanInEd-GymProyectChanges/designs/design-audit-20261116/`):
- Icons: the emoji and loose symbols (🔊/🔇 sound, ⚠ and ✓ in the Mi Rendimiento badges, ✓ on done sets / "Hecha" / "Senti dolor", ▶/❚❚ on the exercise animation) are line SVGs from `components/icons.jsx`, same stroke as the sun/moon button.
- Timed exercises: when the trainer writes Repeticiones as "45s" / "30-45 seg", the set panel says "Segundos" with a 5–300 s picker in steps of 5, and sets read "45 s" instead of "45 reps" (`isTimed` in `ClientWorkout.jsx`). Still stored in `reps`.
- Mi Rendimiento day strip: "5 series" and "—" instead of "5s" and "0".
- One h1 per tab: a screen-reader-only "Hoy", and "Mi Rendimiento" (was h2); "Tu mensualidad" is now h2 and the metrics sections h2/h3.
- The four KPI numbers in Mi Rendimiento are neutral instead of four colors; the green weight change stays.

Left as they were (user's choice): small touch targets, dark `color-scheme`, truncated exercise names and chart labels in Mi Rendimiento. Three Hoy layouts explored with `/design-shotgun` as HTML mockups (`.../designs/hoy-socio-20261116/`) were not applied.
