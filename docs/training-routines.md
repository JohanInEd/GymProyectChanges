# Training routines

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Trainer assignment block in the Classes tab (July 29, 2026)

> ⚠️ **Superseded the same day by "Routines" below.** The two 🔴 caveats in this section — that
> nothing persists and that the six trainers are labels rather than real users — are both **fixed**.
> The rest of the description (the table, the by-id selection, the filter) is still accurate.

A new "Asignacion de entrenadores" card sits in `ClassSchedule.jsx` **between the four metric cards
and the class cards**, so Spinning/Funcional/Yoga and the "Reservar cupo" aside were pushed down. It
answers "which members belong to which trainer", which nothing in the app expressed before.

- **Left: a client table** styled like the members table (same rounded-2xl shell, emerald left
  accent, uppercase header, the name filter living *inside* the `Miembro` header cell) but reduced to
  the roster: avatar, name, email, plus a checkbox column and an `Entrenador` badge column.
- **Selection is stored by member id, not by visible row.** That is the whole point of the feature as
  asked: filter "laura", tick her, filter "silva", tick him, clear the filter and both are still
  ticked. A header checkbox selects/deselects only the currently *filtered* rows and leaves the rest
  of the selection alone; it shows the indeterminate state via a callback ref, since React has no
  `indeterminate` prop.
- **Right: six fixed `Entrenador 1..6` buttons** (`trainerSlots`, generated), each with a violet
  count pill, an `Asignar` button beside the grid, and below it a `Filtrar por entrenador` select
  whose options carry the count (`Entrenador 2 (2)`) over the list of assigned members, each with a
  `Quitar`. Assigning clears the member selection and moves the filter onto the trainer just used, so
  the result is visible without another click.

**Three things to know before building on it:**

- 🔴 **Nothing persists.** There is no entity, no column and no endpoint for a member↔trainer
  relation, so this is React state and **dies on refresh or logout**. It deliberately does *not* use
  `localStorage`: this app's real-gym data is backend-backed and shared across staff and devices, and
  a roster that silently differs per browser is worse than one that is obviously temporary. Making it
  real means a column on `Member` (or a join table if a member may have several trainers), a
  migration, and a field on the member endpoints.
- **The state lives in `App.jsx`, not in `ClassSchedule`.** `App.jsx` renders each tab with
  `{activeTab === "classes" ? <ClassSchedule .../> : null}`, so the component **unmounts on every tab
  change**. Held locally, every assignment would vanish on a trip to Finanzas. It is reset in both
  branches of the workspace switch, next to `setClassCatalog`, so one gym never inherits another's.
- **The six trainers are labels, not users.** They are not `User` rows with role `Trainer`, and they
  have nothing to do with the free-text `coach` field on a class. Wiring them to the real staff means
  feeding `trainerSlots` from `api/staff`, which is a different (and better) feature.

Gated behind `canManageClasses` (owner/admin/trainer), the same permission that already governs
"Programar clase" in this screen — reception does not see the block.

Files: `frontend/src/components/ClassSchedule.jsx` (the block, its state and handlers),
`frontend/src/App.jsx` (`trainerAssignments` state, `handleAssignMembersToTrainer`,
`handleUnassignMemberTrainer`, the two workspace resets, three new props). No backend change, no
migration.

Verified in the browser on a demo account: the filter-select-filter-select cycle keeps both
selections; assigning two members shows the badge in the table and `Entrenador 2 (2)` in the filter;
`Quitar` drops it back to (1); the assignment survives a tab switch to Finanzas and back; no console
errors; no horizontal overflow at 375px (the table scrolls inside its own container); `npm run build`
passes.

**Note on verifying dark mode in this environment:** the preview pane does not composite frames
(screenshots time out), so CSS transitions never advance and `getComputedStyle` returns the *pre-toggle*
colour — every button read as white-on-dark, including pre-existing ones nobody had touched. It is not
a bug. Setting `element.style.transition = "none"` before reading returns the real value
(`.app-content button` has a 160ms `background-color` transition, `index.css`). Worth remembering
before "fixing" a dark-mode problem that does not exist.

## Routines: the trainer assigns exercises to a member (July 29, 2026)

Third step of `especificacion-gimnasio.md` the same day (its modules 6 and 8.2, §4.4) and the one the
previous two were groundwork for: until now nothing in the app could say "do these exercises this
week". Four things landed together, because each is useless without the ones before it.

### 1. The member↔trainer relation is real now

`Member.TrainerId` (nullable FK to `Users`) replaces the React state the Classes-tab block used. The
six `Entrenador 1..6` labels are gone: `ClassSchedule` receives the gym's actual `Role.Trainer`
users, and when a gym has registered none the block says so and points at Configuracion → Usuarios
instead of offering buttons that correspond to nobody.

- **`POST /api/members/trainer` takes a batch** (`{trainerId, memberIds}`), because the screen marks N
  members and presses Asignar once. One request per member would be N calls that can half-fail,
  leaving part of a selection assigned. If any member in the batch is unreachable, **nothing** is
  written. `trainerId: null` is the "Quitar" operation, so one endpoint covers both.
- **Only Owner/Admin can assign** (policy `GymAdmin`, stricter than the controller's `TenantStaff`;
  both must pass). The trainer sees the roster read-only — no checkboxes, no buttons, and a line
  saying why. Letting a trainer hand themselves clients is a permission nobody asked for.
- The trainer must be a `User` of **this** gym with role `Trainer`. `Users` has no tenant query
  filter, so that condition is written out by hand; without it an id copied from another gym would be
  stored happily.
- `MemberDto` gained `TrainerId`/`TrainerName`, resolved in one query per request (`TrainerNamesAsync`),
  the same way `PlanName` already travels beside `PlanId`.

### 2. `Routine` + `RoutineExercise`, with the period computed by the server

`Routine` holds the member, the trainer, a `RoutineScope` (`Dia`/`Semana`/`Mes`, stored as text like
the exercise enums) and **two dates**. `RoutineExercise` holds the prescription: sets, reps, rest,
an optional ISO weekday (1 = Monday) and a position.

- 🔴 **The end date never comes from the request.** It is what decides whether the member sees the
  routine today, so a browser with the wrong clock could otherwise leave a "for today" routine live
  for a year. `RoutineRules.Period` derives it from the scope.
- **A month is a calendar month**, and the edge case is real: `AddMonths` *clamps*, so 31 Jan + 1
  month is 28 Feb, and subtracting a day would give the 27th — leaving the member with no routine on
  the last day of the month. `RoutineRules.EndOfMonthPeriod` returns the clamped date when clamping
  happened. **A test found this, not a review.**
- **`Reps` is text, not an integer.** "8-10", "al fallo" and "30 seg" are real prescriptions; forcing
  a 10 where the trainer meant something else turns the column into noise.
- **Overlapping routines are legitimate and are not closed automatically.** "Hoy toca pierna" on top
  of a weekly plan is how trainers work; the member's screen shows every routine covering today,
  each with its name, rather than silently picking one.
- **There is no edit endpoint.** A routine is what the member already saw on their phone; changing it
  in place would leave "what they trained" unrecorded. Correcting = logical delete + assign again.
- Reads go through `IRoutineReadService` (`Infrastructure/Training/RoutineReadService.cs`) because two
  controllers need the identical result from different policies. 🔴 That service must **never**
  `Include` the exercise media — same trap as the library listing, and covered by the same
  `SqlRecorder` technique.

### 3. The Rutinas screen, and what the member sees

A new tab for owner/admin/trainer (`RoutineBuilder.jsx`): pick a client, pick **Hoy / Una semana / Un
mes**, add exercises from the library with sets/reps/rest and (for week/month) a weekday, save. The
date range the server will store is previewed live. A trainer opens with **"Solo mis clientes"**
already ticked, filtered by the relation above; the checkbox can be cleared, because a small gym
covers absences and the server does not restrict reads either.

`ClientHome` finally answers the thing it used to apologise for: `GET /api/me/routines` returns only
the routines covering today, resolved from the token — never a route id — grouped by day, with the
machine's name, code and zone (HU-13) and the red "Maquina no disponible" plus its alternative
(HU-14, §9.2). The "not available yet" placeholder now covers only the meal plan.

🔴 **A UTC-vs-local bug the browser pass caught, and the fix is a compromise.** The builder used to
default the start date to the *browser's* today while the server decides "today" in UTC. In Colombia
(UTC-5) that means a routine assigned "for today" after 7pm was born with yesterday's period and
**the member never saw it** — reproduced live, the card read "Fuera de fecha". `today()` in
`RoutineBuilder.jsx` now returns UTC today, so both sides agree by construction. The price: in that
evening window the Inicio field shows tomorrow's local date. Fixing it properly needs a timezone per
gym, which this project does not have — every other feature (mensualidad, pagos, check-in) resolves
"today" in UTC too. The trainer can always change the date.

### 4. "Biblioteca": 39 exercises that already exist

`Domain/Common/ExercisePresets.cs` is a curated catalogue — press de banca, sentadilla, peso muerto,
dominadas, planchas, caminadora… — with instructions, common mistakes, muscle groups, movement
pattern, level and contraindications already written. `GET /api/exercises/presets` marks each one
with whether the gym already has it; `POST /api/exercises/presets/import` copies the chosen ones in.

- **A constant in code, not rows.** The same catalogue for every gym, administered by nobody, with no
  owner: as rows it would need the super-admin concept this project lacks (see `Exercise.TenantId`).
  Importing **copies** the ficha, which from then on is the gym's own and edits like any other.
- **What already exists is skipped, never overwritten** — the same decision as the 409 on a duplicate
  exercise name, for the same reason: silent overwrite is the pattern that already destroyed data
  once here (the duplicate-SKU fix). Importing twice is harmless.
- **A machine is only linked when the gym already registered one with that name**, matched
  case-insensitively. It is never created: the inventory says what is on the floor and a generic
  catalogue cannot know. The screen states which of the two will happen *before* importing.
- **Imported exercises have no image — and, since Aug 1, 2026, creating one by hand no longer
  requires one either** (see "Exercise image is now optional" below). There is no honest photo to ship
  in a generic catalogue — a generic image is another gym's machine, which is precisely what HU-10
  exists to prevent. Imageless exercises are marked **"Sin foto"** on the card, counted in a metric
  card (which replaced "Sin maquina"), and are fully usable in a routine meanwhile. The library's
  machine-less caption changed from "Peso corporal, sin maquina" to "Sin maquina asociada", because an
  imported "Prensa de piernas" is not a bodyweight exercise.

### Verified

- **`dotnet test` — 176 passed, 0 failed** (133 before; 43 new across `RoutineTests` and
  `ExercisePresetTests`). **Proven to actually fail**, each break restored afterwards:

  | Break | Tests that turned red |
  |---|---|
  | `AssignTrainer` moved from `GymAdmin` to `TenantStaff` | 2 — the trainer and the reception boundary |
  | `RoutineReadService.BaseQuery` includes the media again | 1 — `Reading_a_routine_never_reads_the_media_bytes` |
  | Preset import overwrites instead of skipping | 2 — the double import and the same-name-by-hand case |

- **Migration `AddRoutines` applied** to the local Postgres: `Members.TrainerId` (nullable, no
  scaffolded default to correct this time), two new tables, four indexes. Read before applying.
- **`npm run build`** passes (519 kB / 132 kB gzip).
- **Verified in the browser against the real backend** on `Gimnasio Cobro QA`: two trainer users
  created in Usuarios appeared as the only options in "Asignacion de entrenadores" (the six fake
  labels gone); assigning Laura to Diego survived a **full page reload and a PostgreSQL restart**,
  which is the entire point of the change; the whole 39-exercise catalogue imported in one click
  ("Sin foto 39", library at 40, catalogue then reporting nothing missing); a weekly routine with
  Lunes/Jueves/Sabado and `reps = "al fallo"` saved and rendered grouped by day, attributed to Diego
  because Laura is his client — the fallback rule, live; logging in as the member showed both current
  routines and **only** four calls in the network log (`gym-codes`, `auth/login`, `me/summary`,
  `me/routines`), no staff endpoint touched; the trainer's own session showed the roster read-only and
  "Solo mis clientes" pre-ticked with only his client listed. No console errors; no horizontal
  overflow at 375px on either new screen.

### Gaps left open on purpose

- **No routine editing** — delete and re-assign, see above.
- **No routine templates** (`plantillas_rutina`), no assisted generator (§7), no fortnight view.
  `MovementPattern`/`IsCompound`/`MinimumLevel` are already captured for the generator.
- **No training log or adherence** (§4.6): the member sees the routine, nothing records that they did
  it.
- **Reading a routine is not restricted to the trainer who owns the client.** Deliberate: a small gym
  covers absences, and it exposes nothing the token could not already reach. "Mis clientes" is a
  screen filter (`?trainerId=`).
- **A member can hold several current routines** and the app shows all of them. Correct, but nothing
  warns the trainer that they are piling up.
- ~~**Nutrition** (`planes_alimentacion`) still does not exist.~~ — **built Aug 5, 2026**: `MealPlan`,
  migration `AddMealPlans`, `MealPlansController`, `MealPlanReadService`, `MealPlanTests`, the trainer
  form inside `RoutineBuilder.jsx` and `ClientMealPlan` in `ClientHome.jsx`. Three free-text meals
  (desayuno/almuerzo/cena) plus notes, on the same day calendar as a routine.
- ~~**No frontend caller for `POST /api/members/{id}/access`**~~ — **cerrado el mismo dia**: la ficha
  del cliente (`MemberDetail.jsx`, pestana Clientes) tiene ahora un bloque **"Acceso a la app"** con
  un campo de contrasena y el boton *Dar acceso*, y al guardar muestra el correo y el codigo del
  gimnasio que hay que dictarle. Si el socio no tiene correo en su ficha el bloque lo dice y manda a
  editarla, porque el correo es el usuario. Es el mismo boton para "nunca tuvo cuenta" y para "la
  olvido": la contrasena **no se puede consultar** (solo se guarda el hash), asi que la unica salida
  es volver a emitirla. Visible para los roles con permiso `membership` (propietario, administrador y
  recepcion), que son los que ven esa pestana.
- **QA leftovers.** `Gimnasio Cobro QA` now also holds the 39 imported exercises, two trainer users
  (`diego.entrenador@` / `paula.entrenadora@gymassist.test`, `EntrenadorQA2026!` /
  `EntrenadoraQA2026!`), a member account for Laura Pagada
  (`laura.socia@gymassist.test` / `SociaQA2026!`, gym code `7081`) and two routines.

Files — backend: `Domain/Entities/{Routine,RoutineExercise,Member}.cs`, `Domain/Enums/RoutineScope.cs`,
`Domain/Common/{RoutineRules,ExercisePresets}.cs`, `Application/Abstractions/IRoutineReadService.cs`,
`Application/DTOs/Training/{RoutineDtos,ExercisePresetDtos}.cs`,
`Application/DTOs/Members/{MemberDto,AssignTrainerRequest}.cs`,
`Infrastructure/Training/RoutineReadService.cs`, `Infrastructure/DependencyInjection.cs`,
`Infrastructure/Persistence/GymSaaSDbContext.cs`,
`API/Controllers/{RoutinesController,MembersController,ExercisesController,ClientController}.cs`,
migration `AddRoutines`. Frontend: `components/{RoutineBuilder,ClassSchedule,ExerciseLibrary,ExerciseMedia,ClientHome}.jsx`,
`gymApi.js`, `clientApi.js`, `adapters.js`, `auth.js`, `App.jsx`.
Tests: `RoutineTests.cs`, `ExercisePresetTests.cs`.

## A trainer sees only their own members (Oct 18, 2026)

`GET /api/members` returns a trainer only the members assigned to them, and for trainers the Registro tab becomes "Mis miembros" (list only, no "Nuevo registro"). `ClassesController` refuses (400) a trainer booking a seat for someone else's member; attendee lists stay visible to every trainer. Covered by `TrainerScopeTests`.

Same day: creating, deleting and editing the class catalog is now owner/admin only (`GymAdmin` on those `ClassesController` actions; it was any staff role), so trainers no longer "schedule classes" as the Frontend notes say. Clases gained an "Eliminar clase" button with a confirmation that says how many bookings it cancels; a trainer can only cancel bookings of their own members; attendee names come from the booking (`memberName`). Covered by `ClassPermissionTests` and `TrainerScopeTests`.

Rutinas: after "Asignar rutina/dieta" or "Limpiar" the marked days and the calendar month stay put; only exercises, meals and notes are cleared (`resetForm` no longer re-marks today).

Trainer list (`MembersTable trainerView`): active and expiring members first, then suspended, then expired; an expired row says "Venció hace N días" and "No puede entrar ni recibir rutinas hasta renovar"; the footer counts "miembros asignados". Owners, admins and reception see the table unchanged.

## Same-period routines share one card (Nov 16, 2026)

Rutinas → "Rutinas de X": routines with the same `startDate`, `endDate` and `days` are drawn as one card (`visibleRoutineGroups` in `RoutineBuilder.jsx`), so three single-exercise "Rutina del dia" assignments show one "Rutina del dia · Hoy · Vigente hoy" header with the exercises one below another, not three repeated headers. The header sums the exercises and lists the distinct trainers. When a card holds more than one routine, "Quitar" moves from the header to each routine's block, because the server still deletes one routine at a time. Open/closed state is kept per card. The tab counts ("3 de 9") still count routines, not cards. The member app (`ClientWorkout.jsx`) is unchanged. Verified in the browser with mocked `/api/members` and `/api/routines` responses.

## Injury-zone protection in routines and assessments (Dec 30, 2026)

- `MemberAssessment.InjuredZones` (`text[]`, `defaultValueSql: "'{}'::text[]"`) stores the member's structured injured zones using `ContraindicationRules` (kept alongside optional free-text `Injuries`). Validation lives in `AssessmentMapping.Apply`.
- `AssessmentForm.jsx` (*Salud* section) adds a grouped multi-select dropdown (*Tren superior y columna* / *Tren inferior*) with removable zone chips; `ClientAssessmentCard.jsx` displays the member's registered injuries (or *"Sin lesiones registradas actualmente"*) directly on their home screen; `MemberAssessment.jsx` renders them as badges and exports `useMemberAssessments` so `RoutineBuilder.jsx` shares the fetch.
- `RoutineBuilder.jsx` automatically hides strict conflicting exercises (`!isModifiable`), shows an active-safety-filter banner with the hidden count, keeps modifiable exercises visible with an amber *Ajustable* badge (notes remain optional), and guards against stale lines after switching members. `ClientWorkout.jsx` displays an *"Adaptado para cuidar tu {zona}"* pill on matching modifiable lines.
- `POST /api/routines` enforces the same rule server-side against the member's latest consented `MemberAssessment.InjuredZones`, rejecting strict conflicts with `400 BadRequest` and allowing modifiable exercises without requiring notes. `RoutineExerciseDto` now includes trailing `Contraindications` and `IsModifiable`. Covered by `InjuryProtectionTests` (130/130 targeted tests passing, `vite build` green).
