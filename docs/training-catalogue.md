# Training catalogue

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Training domain: machines and the exercise library (July 29, 2026)

Second step of `especificacion-gimnasio.md` (its MVP items 4 and 5, modules 4–5). This is the
groundwork the routine builder sits on: before it, nothing in the app knew what a machine or an
exercise was.

### Decision 1: `Equipment` was extended, not duplicated into a `Machine`

**One table for one physical asset.** `Equipment` gained `InternalCode`, `Zone`, `Units` and
`IsActive`, and it *is* the spec's `maquinas`.

The deciding argument is **HU-14**: when a machine goes into maintenance the client's routine must
show "Maquina no disponible". With two tables, that label would be driven by whichever table someone
remembered to update — while the person who actually knows the treadmill broke is reception, working
in Operaciones. Two rows for one treadmill is a correctness bug, not just duplication. The dev
database made the point on its own: the single `Equipment` row anyone had ever entered was named
**"POLEA"** — a machine.

What that cost, all of it deliberate:

- **`api/machines` is a separate controller over the same rows.** `api/operations` could not be
  reused: the spec's 2.2 matrix lets *every* role read machines, including the member (HU-13 needs
  the name, code and zone), and that endpoint returns the budgets and the shift commissions in the
  same response. Opening it so a member could find the leg press would have handed over the payroll.
- 🔴 **The Operaciones equipment delete became logical.** It was a physical `Remove()`. It had to
  change: `ExerciseMachines` has a `Restrict` FK, so deleting an equipment row that an exercise
  points at returns **500**. Proven — see the falsification table below. The Operaciones screen does
  not notice: the row still disappears from its list, because that list now filters on `IsActive`.
- **`InternalCode` is nullable, unique per tenant, on an index filtered to non-null rows.** Postgres
  treats NULLs as distinct, so the pre-existing equipment rows (which have no code) do not collide —
  the same trick `Gym.Code` already uses. It is normalised to trimmed upper-case so `maq-014` cannot
  become a second card for `MAQ-014`.
- **The status vocabulary did not change.** The three Spanish strings the Operaciones form already
  sent (`Operativo` / `Mantenimiento` / `Fuera de servicio`) map 1:1 onto the spec's
  `disponible` / `mantenimiento` / `baja`, so there was no data to migrate. They are now *validated*
  against that set in both controllers, which they were not before: any text used to land in the
  column, and that text now decides whether a member sees an exercise as available.
- **Operaciones keeps its own form.** Two screens over one table: Operaciones is the maintenance
  view, Maquinas is the full record. An asset created in Operaciones shows up in Maquinas with no
  code, and the screen counts them ("Sin codigo interno") and says what to do about it.

🔴 **Two migration defaults had to be corrected by hand.** EF scaffolded `IsActive` with
`defaultValue: false` and `Units` with `0` — that is the "may result in the loss of data" warning it
prints. Applied as generated, every existing machine would have been silently retired and vanished
from Operaciones. They are `true` and `1` in the committed migration. Verified after applying it:
POLEA is still `IsActive = t`, `Units = 1`.

The migration also **drops a shadow `GymId` column** on `Equipment`. `Equipment.Gym` had no
`HasForeignKey`, so EF had created a second column beside `TenantId` and nothing ever wrote to it
(checked: 0 non-null rows out of 1). The navigation now points at `TenantId`.

**HU-12's QR is deliberately not built.** "Ficha" prints the label that gets taped to the machine —
name, code in large mono type, zone, units, status — in a separate window rather than a `@media
print` sheet, so new blocks on the screen can never leak onto the paper. The QR itself is missing
because **a QR has to lead somewhere**, and the member-facing machine page does not exist yet (it
depends on the routine viewer). A code that scans to nothing is worse than no code. When that screen
exists the QR gets generated in the browser from its URL — not stored as a PNG, which would go stale
the moment a code changed.

### Decision 2: exercise media lives in Postgres as `bytea`

`ExerciseMedia` is its own table, behind `IExerciseMediaStore`
(`Infrastructure/Training/PostgresExerciseMediaStore.cs`).

Weighed against a mounted Coolify volume and S3-compatible object storage. The reason is specific to
where this project is, not a general preference: HU-10 forbids ever showing a broken icon (the image
was **mandatory** when this was decided; optional since Aug 1, 2026, but a file that *is* uploaded
must still survive), so losing the file breaks the feature outright — and **the only backup that
exists here and has actually been restored is `pg_dump`**. A volume falls outside it silently; S3
needs its own backup story. Meanwhile production backups on Coolify are still **not configured** (see
Known gaps). Adding a second durability problem before the first one is solved is how data gets lost.
Scale is on our side too: a gym's own library is dozens of exercises under hard 2 MB / 3 MB caps.

**S3 is where this ends up.** The abstraction exists precisely so that is a new class plus a one-time
copy job, not a schema change — nothing outside that one file knows the bytes are in the database.
Move when the total approaches tens of GB. What `bytea` costs meanwhile: the database grows with the
media, every read goes through the API instead of a CDN, and `pg_dump` gets slower.

Four things built in from the start:

- 🔴 **The listing must never `Include(e => e.Media)`.** That is the entire point of the separate
  table — EF materialises every scalar column of an included entity, so a 60-exercise list would go
  from kilobytes to hundreds of megabytes of blobs read out of Postgres. `BaseQuery` in
  `ExercisesController` carries a comment saying so; the media hash is fetched separately in
  `LoadMediaAsync`. The single-exercise write path *does* include it (≤5 MB, and the replace needs the
  old row loaded to delete it in the same `SaveChanges`).
- **Magic-byte validation, not just the declared content type.** The type is chosen by whoever
  uploads, so on its own it says nothing: an `.exe` renamed to `.png` arrives as `image/png`.
  `ExerciseMediaRules.Sniff` reads the real signature of all six formats — including the two whose
  marker is offset (`RIFF....WEBP`, `....ftyp`).
- **The media URL carries the content hash**, so it changes when the file changes and not otherwise.
  The response is served with a matching `ETag` and `Cache-Control: immutable`.
- **The media endpoint is authenticated, and that has one consequence.** An `<img src>` sends no
  `Authorization` header, so `ExerciseMedia.jsx` fetches the file through `apiClient` and renders an
  object URL (revoked on unmount). Leaving the endpoint anonymous would have been simpler but makes a
  gym's library enumerable by GUID, and would need defending in `AnonymousEndpointTests`. Verified in
  the browser: `GET .../media/image?v=a8740f1c…` → **200, 68 bytes, `image/png`**, rendered from a
  `blob:` URL.

🔴 **The 15-second animation limit is NOT enforced by the server.** Reading it means parsing the
container (MP4 atoms, WebM EBML, per-frame GIF delays) — a video parser or ffprobe in the container.
`ExerciseLibrary.jsx` measures it with a `<video>` element and refuses the file, but **that is a
convenience, not a control**: anyone calling the API directly uploads a three-minute animation as
long as it is under 3 MB. Size and format *are* real server controls. This is stated in
`ExerciseMediaRules`' own header comment, the same way `passwordStrength.js` states its limits.

### The permission matrix, applied per action

The spec's 2.2 matrix is finer than "staff or not", so `Program.cs` gained three policies alongside
`TenantStaff` and `Client`. All three enumerate roles explicitly, so a future role inherits nothing:

| Policy | Roles | Used for |
|---|---|---|
| `GymAdmin` | Owner, Admin | machine create/edit/status/retire, exercise delete |
| `TrainingAuthor` | Owner, Admin, Trainer | exercise create/edit/media upload |
| `TrainingRead` | all five, **including Client** | reading machines and exercises, and the media |

`TrainingRead` is deliberately wider than `TenantStaff` and is the only policy that is. It covers
reads of the gym's own catalogue, which contains no data about people. The trainer gets **C L E
without the X** on exercises — deleting is the one action that stays with `GymAdmin`.

**Member read access has endpoints but no screen.** The matrix gives the client `L` on both, the
endpoints enforce it and the tests cover it, but there is no member-facing browse UI: seeing a machine
from a routine needs routines. Built to the matrix now rather than staff-only-then-widened, because
widening a policy later is the kind of change that gets made carelessly.

### Deliberately out of scope

The routine builder, the day/week/fortnight/month views, the assisted-routine rules engine (§7) and
everything about nutrition. `Exercise.MovementPattern` and `IsCompound` are captured **now** even
though nothing reads them yet: they are inputs the generator needs (§7.3, §7.5), and asking for them
later would mean revisiting every exercise already created by hand.

**No global exercise library.** The spec allows `gimnasio_id = NULL` for a library the super admin
maintains. `Exercise.TenantId` is required and filtered, because this project has no super-admin
concept at all — `User.Role` is always per-gym, so no principal could legitimately write to a shared
library. Making the column nullable later is a one-line change plus a filter tweak; opening it now
would leave rows nobody can administer.

### Verified

- **`dotnet test` — 133 passed, 0 failed.** The 81 pre-existing tests stayed green; the 52 new ones
  are `MachineInventoryTests` (20 cases) and `ExerciseLibraryTests` (32).
- **Proven to actually fail.** Four breaks, each restored afterwards:

  | Break | Tests that turned red |
  |---|---|
  | `BaseQuery` includes `Media` again | 1 — `The_library_listing_never_reads_the_media_bytes` |
  | Machine writes moved from `GymAdmin` to `TrainingRead` | 3 — the trainer, reception and member boundaries |
  | Mandatory image, size caps and magic-byte checks disabled | 4 — no-image, image >2 MB, animation >3 MB, wrong-format |
  | Physical `Remove()` restored on both delete paths | 4 — both logical-delete tests, the reactivate, and the in-use retire |

  🔴 **The first break also exposed a test that proved nothing.** The media-bytes test originally
  measured the *response body* size — and the break did not turn it red, because `ExerciseDto` never
  serialises the files: the bytes are read into server memory and thrown away, so the JSON weighs the
  same either way. It now asserts on the SQL, via a new `SqlRecorder` (an EF `DbCommandInterceptor`
  registered by `GymApiFactory`, recording only while a test asks it to). That file documents the
  false-negative so nobody reverts it to the cheaper version.

  The in-use retire break is worth quoting: with a physical delete the request returns
  **`InternalServerError`**, which is the FK-Restrict failure the logical delete exists to avoid.

- **Migration applied to the local Postgres** (`Database.Migrate()` on startup): 3 new tables, the
  filtered unique index on `(TenantId, InternalCode)`, `IsActive` default `TRUE`, `Units` default `1`.
- **`npm run build`** passes (485 kB / 124 kB gzip).
- **Verified in the browser against the real backend** on `Gimnasio Cobro QA`: registered "Prensa 45
  grados / MAQ-014 / Piernas / 2 unidades" and it appeared in **both** Maquinas and the Operaciones
  equipment block; setting it to Mantenimiento **from Operaciones** moved the Maquinas card to
  "No disponibles 1" — the one-table decision, live. Submitting an exercise with no file was refused
  client-side with the mandatory-image message; uploading a real 68-byte PNG created the exercise, and
  its card rendered the image fetched through the authenticated endpoint (`naturalWidth` 1×1 from a
  `blob:` URL), showed the machine's name, code and zone (HU-13), the red **"Maquina no disponible"**
  badge because that machine was in maintenance (HU-14), and "Sin alternativa definida: consultar con
  el entrenador" (§9.2). Re-submitting as `press BANCA` returned the server's own
  *"Ya existe un ejercicio llamado…"* and left the original card untouched — no overwrite. No console
  errors; no horizontal overflow at 375px on either screen. Postgres confirms 68 real bytes in
  `ExerciseMedia` with the hash that is in the URL.

**Two frontend bugs the browser pass caught, both fixed:** a machine registered in Maquinas did not
appear in Operaciones until a reload (`handleSaveMachine` refreshed the wrong slices — every write on
either screen now refreshes machines, exercises *and* operations, because they are one table); and a
machine with no maintenance date rendered a dangling "· mantenimiento" in Operaciones, which was
unreachable before because that form marks the date required.

### Gaps left open on purpose

- **The 15-second animation limit is browser-side only** — see above. The real fix is a container
  parser or ffprobe in the image.
- **No QR** (HU-12) until there is a member-facing machine page to scan to.
- **No member screen** for either catalogue, though the endpoints and tests already grant the access.
- **No global exercise library**, pending a super-admin concept.
- **Demo accounts have no training data.** Both screens are empty for them and say so. The image is
  mandatory and there are no honest fake files to seed; a library of broken images would teach the
  wrong thing about a feature whose whole point is the media.
- **No pagination.** `GET /api/exercises` returns the whole library. Fine at dozens per gym, same
  known limitation as `FinanceController.GetSummary`.
- **`Contraindications` and `SecondaryMuscleGroups` are Postgres `text[]`, not `jsonb`** as the spec
  says. They are closed-vocabulary tag lists, not documents; an array is Npgsql's native mapping and
  needs no converter. The exercise enums are stored **as text** rather than the `int` every other enum
  in this project uses — deliberately, and only in these tables: the arrays hold the same vocabulary
  as the scalar columns beside them, and `"Pierna"` in one column with `2` in the next meaning the
  same thing reads worse than the inconsistency with the older tables.
- **QA leftovers.** That browser pass left one machine (MAQ-014, in Mantenimiento) and one exercise
  ("Press banca") in `Gimnasio Cobro QA`, which already holds throwaway data.

Files — backend: `Domain/Entities/{Equipment,Exercise,ExerciseMedia,ExerciseMachine}.cs`,
`Domain/Enums/{MuscleGroup,ExerciseType,MovementPattern,TrainingLevel,ExerciseMediaKind}.cs`,
`Domain/Common/{MachineRules,ExerciseMediaRules}.cs`,
`Application/Abstractions/IExerciseMediaStore.cs`, `Application/DTOs/Training/*`,
`Infrastructure/Training/PostgresExerciseMediaStore.cs`, `Infrastructure/DependencyInjection.cs`,
`Infrastructure/Persistence/GymSaaSDbContext.cs`, `API/Controllers/{MachinesController,ExercisesController}.cs`,
`API/Controllers/OperationsController.cs`, `API/Program.cs`, migration `AddTrainingDomain`.
Frontend: `components/{MachinesDashboard,ExerciseLibrary,ExerciseMedia}.jsx`,
`components/OperationsDashboard.jsx`, `apiClient.js`, `gymApi.js`, `auth.js`, `App.jsx`.
Tests: `MachineInventoryTests.cs`, `ExerciseLibraryTests.cs`, `TrainingFixtures.cs`, `SqlRecorder.cs`,
plus helpers in `GymSession.cs` and the interceptor in `GymApiFactory.cs`.

## Exercise image is now optional (Aug 1, 2026)

The exercise **image stopped being mandatory at creation.** `POST /api/exercises` used to reject a
ficha with no image (400, "La imagen del ejercicio es obligatoria"); now it creates it. Everything
downstream already handled imageless exercises — the preset import produced them, `ExerciseMedia`
renders a "Sin imagen" frame (never a broken icon), the card shows the amber **"Sin foto"** badge, and
the routine builder always picked exercises by `active`, not by image — so this change only removed
the two guards that forbade it: the check at the top of `ExercisesController.Create` and the client
check in `ExerciseLibrary.jsx`. Nothing new had to render; the imageless code paths already existed.

- **Why:** a gym filling its library (so trainers have exercises to assign in routines) had to stop
  and photograph every movement before it could save even the name. The photo can now come later, via
  the existing `POST {id}/media` endpoint or by editing the ficha. This is exactly the friction the
  request "add more exercises without image/gif, I'll add it manually" was about.
- **This relaxes HU-10 on purpose.** HU-10's real requirement — the member never sees a broken icon —
  is still met by the placeholder, exactly as it already was for the 39 imported presets. The
  animation was already optional; nothing there changed. Editing still keeps the previous image when
  no new file is sent.
- **It is now a real server behaviour change, not just a form tweak:** the server is the one that
  allows it, so callers hitting the API directly get the same relaxed rule.
- Copy updated in the form: the label is now "Imagen (opcional)", plus the form description and the
  empty-library hint. Tests: `ExerciseLibraryTests.An_exercise_can_be_created_without_an_image` (was
  `..._cannot_be_created_...`) now asserts 200 + null `imageUrl` + the row exists; the manual-creation
  assertion inside `ExercisePresetTests.An_imported_exercise_has_no_image_yet` was dropped, since that
  path now has its own test. Still 176 tests, the two training suites green (46/46).
- **Verified in the browser** against the real backend on `Gimnasio Cobro QA` (trainer session): a new
  "Zancada sin foto QA" saved with no image → `POST /api/exercises` **200** (previously 400); the
  library went 40 → 41 and "Sin foto" 39 → 40; and it appeared in the Rutinas builder picker ready to
  assign to a member (Laura Pagada). No console errors.

Files: `API/Controllers/ExercisesController.cs`, `components/ExerciseLibrary.jsx`, `App.jsx` (two
comments), tests `ExerciseLibraryTests.cs` + `ExercisePresetTests.cs`.

## Gyms start with the standard exercise library (Aug 1, 2026)

Every gym used to start with an **empty** exercise library, so a trainer opening the routine builder
had nothing to assign — `RoutineBuilder`'s "Biblioteca" showed "Ningun ejercicio coincide" and the
first move was always to go import the catalogue by hand. The 39-exercise Spanish catalogue
(`ExercisePresets`) existed but each gym had to import it. Now it is seeded automatically.

- **`IExerciseLibrarySeeder`** (`Infrastructure/Training/ExerciseLibrarySeeder.cs`) copies the catalogue
  into a gym, **skipping any exercise it already has by name** — the same "omit what exists" rule as the
  manual "Importar catalogo". A brand-new gym gets all 39; a gym with one custom exercise gets the 39
  added and keeps its own (ends at 40); a gym that already imported the catalogue gets nothing.
  Idempotent, safe to run repeatedly.
- **Two triggers, both behind `Seed:ExerciseLibrary` (default true, the kill switch):**
  - **Registration** — `AuthController.RegisterGym` seeds the new gym *after the commit and outside the
    transaction*, in a try/catch: a seeding failure must never fail a registration that already
    succeeded. If it does fail, the startup backfill catches it next boot.
  - **Startup** — `Program.cs`, right after `Migrate()`, runs `BackfillAllGymsAsync` over **every** gym,
    not just empty ones. A gym with one stray exercise needs the catalogue too, and the skip-by-name
    rule makes passing over an already-full gym a no-op. This is what stocked the gyms that existed
    before the feature — the first "only seed empty gyms" cut left `Johan Gym Summit` (1 stray
    exercise) unstocked, which is exactly the bug the screenshot showed.
- 🔴 **The seeder reads with `IgnoreQueryFilters` and scopes by `TenantId` by hand**, because it runs
  where there is no tenant context — registration is still anonymous, and startup has no `HttpContext`,
  so evaluating the tenant query filter would throw (see the note under "Automated tests"). It is the
  first and only production `IgnoreQueryFilters`; it is registered in `KnownFilterBypasses` with that
  reason, and `TenantFilterConfigurationTests` fails if a new one appears unlisted (it did, and caught
  this one during development).
- **Tests off, seeder on:** `GymApiFactory` sets `Seed:ExerciseLibrary=false`, so the automatic
  triggers stay off and every existing test keeps its empty-library assumption.
  `ExerciseLibrarySeedingTests` (3) exercises the seeder directly: it fills an empty gym with the whole
  catalogue (no images), adds only the missing ones to a gym that already has its own exercise (the
  `Johan Gym Summit` case), and is a no-op on a gym that already has the catalogue.

Verified: **179 tests** (176 + 3). Live against local Postgres — restarting the backend backfilled the
existing gyms: `Johan Gym Summit` 1 → 40 (keeping its custom exercise, now holding the five "Espalda"
exercises whose absence prompted this), `Gimnasio Alfa`/`Beta` 0 → 39, `Gimnasio Cobro QA` unchanged at
41 (already had the catalogue), the two same-named `QA Acceso Socio` gyms 39 each. A brand-new gym
registered through the API came up with 39 exercises immediately.

**Not done on purpose:** no per-gym "seeded" flag/migration — the skip-by-name rule makes the backfill
idempotent without one. The one edge it does not cover: renaming a seeded exercise frees its catalogue
name, so the next startup re-adds the original (the same behaviour "Importar catalogo" already has). *Fixed Oct 31, 2026: see "Catalogue copies stay linked to their entry".* The
"Catalogo sugerido" import button stays, now mostly redundant but harmless (and still the way to add the
catalogue back if a gym set `Seed:ExerciseLibrary=false`).

Files — backend: `Application/Abstractions/IExerciseLibrarySeeder.cs`,
`Infrastructure/Training/ExerciseLibrarySeeder.cs`, `Infrastructure/DependencyInjection.cs`,
`API/Controllers/AuthController.cs`, `API/Program.cs`, `appsettings.json`,
`Domain/Common/ExercisePresets.cs` (comment). Tests: `ExerciseLibrarySeedingTests.cs`, `GymApiFactory.cs`,
`TenantFilterConfigurationTests.cs`.

## The member sees the movement, and what it works (Aug 8, 2026)

Two things the exercise card promised and could not deliver: the animation never reached the phone,
and nothing said which part of the body an exercise trains.

### The animation was never sent

`ExerciseDto` has carried `AnimationUrl` since July 29, but `RoutineExerciseDto` — the record the
member's phone actually receives — only had `ImageUrl`, and `ClientWorkout.jsx` rendered
`item.imageUrl` in **both** places it shows media. A trainer could upload a perfect ten-second demo
and the member would only ever see the still photo. Not missing content: the content had nowhere to
go.

- `RoutineExerciseDto` gained `AnimationUrl`, built by a `MediaUrl` helper that mirrors
  `ExercisesController.MediaUrl` exactly — same `?v={hash}` shape. Two spellings of one file would
  defeat the year-long cache and download it twice.
- `RoutineReadService` reads **both** kinds in one query and splits them into two dictionaries. Safe
  because of the unique index on `(ExerciseId, Kind)`; the projection still excludes `Bytes`, which
  is what `Reading_a_routine_never_reads_the_media_bytes` exists to guard.
- 🔴 **On demand, never autoplay.** `ExerciseMedia` downloads the whole file with the token — the
  endpoint is authenticated and a plain `<video src>` cannot send the header — so autoplaying every
  card would pull up to 3 MB x N exercises the instant the member opens their workout, on gym wifi or
  mobile data. The thumbnail becomes a play button and the clip is fetched on tap. Confirmed in the
  network log: only the two `/media/image` requests fire on load; `/media/animation` fires only after
  the tap.
- `ExerciseMedia` itself needed no change — it already chooses `<video>` for MP4/WebM and `<img>` for
  GIF from the content type the server reports.
- The player opens at full card width, not inside the 64 px thumbnail, because at 64 px a squat and a
  deadlift look identical and the whole point is that the movement is visible.

**Use WebM, never GIF.** A ten-second GIF is 5-10 MB and will not fit the 3 MB rule; the same clip as
VP9 WebM is about 300 KB.

```bash
ffmpeg -i raw.mov -t 15 -vf "crop=ih:ih,scale=640:640,fps=20" -c:v libvpx-vp9 -crf 36 -b:v 0 -an demo.webm
```

### The muscle map, drawn from data and not from files

`Muscle` (17 regions), `EquipmentCategory` (10 values) and `Domain/Common/MuscleRules.cs`, plus four
columns on `Exercise` (`PrimaryMuscles`, `SecondaryMuscles`, `InstructionSteps` as `text[]`,
`EquipmentCategory`) in migration `AddExerciseMuscleDetail`.

- **Why an enum and not a second `MuscleGroup`.** The nine coarse groups are wired into the library
  filter, the routine builder's `muscleGroupLabels` and the member's history filter — changing them
  breaks three screens. And they cannot be drawn: "Pierna" is not a shape. So `Muscle` sits *beside*
  `MuscleGroup`, and `MuscleRules.GroupOf` maps each one to exactly one group. That mapping is a
  **total `switch` with no default arm on purpose**: adding a muscle later breaks the build here
  rather than landing silently in the wrong group.
- 🔴 **No backfill, and that is the whole design.** `MuscleRules.DefaultsFor` derives the muscles
  from the coarse group when a ficha declares none (`Pierna` -> cuadriceps, isquiotibial, gemelo), so
  the **434 exercise rows that already existed** got a correct map the moment the migration ran, with
  nobody editing anything. Painting the whole leg when the data says "Pierna" is not false — it is
  exactly what is known, just less precise than detailing it. Declaring exact muscles is an optional
  refinement. The fallback applies to primaries only: a ficha with no secondaries declared has no
  secondaries, and guessing them would be inventing them.
- The resolution happens **in the server** (`ExerciseDto` and `RoutineExerciseDto` both ship the
  resolved lists), so no client re-implements the fallback rule and the two cannot drift apart.
- `components/MuscleMap.jsx` is inline SVG: front and back silhouette, each muscle a `<path>` keyed
  by the enum name, primary in solid emerald and secondary at 45% of the same tone — an intensity
  scale reads without a legend where two different colours would need one. No bytes in Postgres, no
  authenticated endpoint, no backup to keep, no licence, and it themes for dark mode, which a PNG
  would not. It renders nothing at all when there are no muscles: a grey figure with nothing marked
  reads as a loading failure.
- **`InstructionSteps` splits on newlines, not commas** like every other list in that form. "Baja
  controlando, sin despegar los talones" is one step, and a comma split would turn it into two half
  instructions. It sits *beside* `Instructions` rather than replacing it because the 39 catalogue
  fichas carry prose; the screen renders the numbered list when there is one and the paragraph when
  there is not.
- `EquipmentCategory` is **not** the `Equipment` relation. That one says which machine of this room
  is used (HU-13); this says what kind of material it is. It was needed because half the catalogue
  has no machine at all — a push-up or a dumbbell curl is not an inventory row — and until now those
  could not be classified in any way.

### Two traps, both of which this file had already warned about

- 🔴 **The scaffolded migration would have failed the deploy.** EF generated the three `text[]`
  columns as `NOT NULL` **with no default**, and Postgres rejects `ALTER TABLE ... ADD COLUMN ... NOT
  NULL` without one as soon as the table holds a single row. `Exercises` holds 434. The three
  `defaultValueSql: "'{}'::text[]"` are hand-written, and they are also what the columns mean: an
  empty array is "nobody declared anything". Third time the "read the generated migration" habit has
  paid for itself.
- 🔴 **A silent wipe was nearly introduced.** The exercise form replaces the whole ficha and does not
  know these fields yet, so `Apply` would have cleared the muscles and reset the category to `Otro`
  on **every edit**, returning 200. `ParsedForm` now holds **nullable** lists: `null` means "the form
  did not send this, keep it", empty means "clear it". Same shape of data loss as the duplicate-SKU
  bug, caught before it shipped rather than after.
- The stray `backend/src/API/GymSaaS/` snapshot appeared again. Moved over the real one and the tree
  deleted, as always.

### Why the media is not bought from a catalogue

Looked at the MuscleWiki API (~1,900 exercises, four demo clips each, its own body map). Decision:
**take the structure, not the data.** Its clips carry a visible watermark and are filmed in a
recognisable box, and this is a white-label product sold to gyms — a member should not be looking at
another company's brand. Their storage/redistribution terms were never read, so nothing depends on
them. What was adopted is shape only: instructions as ordered steps, muscles fine enough to draw, an
equipment category separate from the machine, and the idea of tagging demos by angle and model.

The plan for real footage, if it happens: **the vendor films one neutral set once** (hired model,
plain setting, no branding, signed likeness release) and it ships to every tenant as a shared static
asset — served by the repo-root nginx under its own `location`, keyed by a `CatalogKey` persisted at
preset import, **never copied per tenant** (40 clips x 3 MB x N gyms of identical blobs in Postgres
is the wrong shape). A gym's own upload then wins over the catalogue asset, which is how "customise
it with our own trainer" comes for free. None of that is built.

### Verified

- **`dotnet test` — 219 passed, 0 failed**, before and after the controller change.
- **Migration applied to the real dev database**: 434 rows, 0 nulls, all defaulted to `'{}'` and
  `Otro`, nothing retired.
- **API, against real Postgres**: `animationUrl` populated where an animation exists and `null` where
  it does not; the member's own token fetches the file (200, correct `GIF89a` magic,
  `Cache-Control: private, max-age=31536000, immutable`).
- **The preservation rule proven, not assumed**: declaring muscles + category + steps, then editing
  again *without* sending them, left all three intact while `minimumLevel` did change — so the edit
  really happened. A muscle listed as both primary and secondary is stripped from secondary (the map
  cannot paint one path two colours); a typo like `Biceeps` returns 400 instead of being dropped.
- **Browser at 375x812**, real member session through the gym-code gate: the play overlay on the
  exercise that has an animation and not on the one that does not, the "Ver que musculos trabaja"
  link on the one without, and both maps painting the *derived* muscles — quads and calves on the
  front, hamstrings and calves on the back for a `Pierna` exercise; pectoral only for a `Pecho` one.
  Console clean.

### Left undone

- **No form UI for the four new fields.** The API takes and validates them, `ExerciseLibrary`'s
  create/edit form has no inputs. The fallback means nothing looks broken, but a trainer cannot
  refine a map yet — only the API can.
- **No unit tests for `MuscleRules`.** All 219 pass and none of them touch `GroupOf`, `DefaultsFor`
  or `Normalize`. The three worth pinning: the group mapping is total, the fallback fires on an empty
  list, and primary muscles are stripped out of the secondary list.
- **The media angle/model change is not done** — `ExerciseMediaKind` still allows exactly one image
  and one animation per exercise, so front/side and male/female demos do not fit. `MediaAngle` +
  `MediaModel` nullable columns and a unique index of `(ExerciseId, Kind, Angle, Model)` is the
  change, and it has to land **before** any footage is produced or the shoot happens twice.
- The 39 catalogue presets still declare no muscles. Deliberate — the fallback covers them — but
  detailing them is the cheapest quality win available.

Files — backend: `Domain/Enums/{Muscle,EquipmentCategory}.cs`, `Domain/Common/MuscleRules.cs`,
`Domain/Entities/Exercise.cs`, `Application/DTOs/Training/{ExerciseDtos,RoutineDtos}.cs`,
`Infrastructure/Training/RoutineReadService.cs`, `Infrastructure/Persistence/GymSaaSDbContext.cs`,
`API/Controllers/ExercisesController.cs`, migration `AddExerciseMuscleDetail`.
Frontend: `components/MuscleMap.jsx` (new), `components/ClientWorkout.jsx`,
`components/ExerciseLibrary.jsx`.

## The muscle filter shows a close-up, not ten identical bodies (Aug 11, 2026)

The muscle-group filter of the exercise library (`MuscleGroupFilter`, the row above the cards) drew
the **whole body** ten times, each with its zone painted. Side by side the ten tiles were the same
grey figure: at 48 pixels the difference between "Pecho" and "Core" was four pixels of colour in the
same place, so the drawing added nothing and the label did all the work. Now each tile is a
**close-up of its own zone** and the row reads without being read.

- **The crop is computed from the paths, not from a table.** `focusViewBox(muscles, paths)` in
  `MuscleMap.jsx` measures the muscles' own `d` (a small parser for the `M/L/H/V/C/S/Q/T/A/Z`
  subset), unions their boxes, adds margin and returns a `viewBox`. A hand-written table of crops
  would drift from the drawing the first time anyone nudges a muscle, and the symptom would be a
  frame cutting the zone in half. Bezier control points are measured too: a curve never leaves their
  hull, so the frame can end up a touch loose but never clips.
- **Two limits, both added after looking at the result.** A minimum crop size (120 x 150 of the
  242 x 400 canvas, about 2.5x) because a frame fitted to the pectoral alone was a green
  quadrilateral on a grey scrap — the zone was perfectly visible and it no longer looked like a
  body. And an aspect between 0.75 and 1.35, or the arms (a wide band) and the legs (a narrow strip)
  would each render as a line inside the tile.
- **"Todos" and "Cuerpo completo" still show the whole figure**, which is the one case where the
  whole body *is* the message.

**The silhouette and the 17 muscles were redrawn** with curves. This was not decoration: the old
shapes were rounded boxes, which read fine as small marks on a whole body and, magnified two and a
half times, read as exactly what they were. The canvas (242 x 400, axis at x = 121) and every enum
key are unchanged, so nothing else had to move. Paired muscles are mirrored by hand with
`x' = 242 - x` — a retouch on one side has to be copied to the other.

The big map (`MuscleMap`, the member's exercise card and the library's detail) gets the same
drawing plus a gradient fill, so the two never disagree about what a pectoral looks like. Primary
stays at full strength and secondary at 42% — the intensity scale that avoids a legend.

The tile itself became a lens: rounded window with an anatomy-chart grid, an emerald spotlight that
pulses when the group is selected, a scan line on hover, the drawing zooming 12% under the cursor,
the count in a corner badge and a staggered entrance. Two notes for whoever touches it:

- The entrance uses `animate-tile-in` with **`backwards`**, not `animate-pop-in`'s `both`. With
  `both` the last frame stays pinned with animation priority and would silently kill the card's
  `hover:-translate-y-0.5` forever.
- The grid is `auto-fit`, not `auto-fill`: with `auto-fill` the row reserved the empty eleventh
  column and left a card-sized hole at the end.
- `index.css` disables the two looping animations under `prefers-reduced-motion`, and the hover one
  needs its Tailwind-generated selector repeated — same trap already documented for `icon-nudge`.

Verified in the browser (light and dark, headless screenshots): the ten crops framed on their zone
with nothing clipped, the muscle occupying 27-57% of its frame instead of ~4%, console clean, and
`npm run build` green. Files: `components/MuscleMap.jsx`, `components/MuscleGroupFilter.jsx`,
`tailwind.config.js`, `src/index.css`.

## The muscle filter uses hexagon icons (Oct 27, 2026)

Pecho, Espalda, Pierna (quadriceps art), Hombro, Biceps, Triceps, Core and Gluteo now show a
hexagon icon from `src/assets/*.png` (`GROUP_IMAGES` in `MuscleGroupFilter.jsx`), cropped from the
user's reference poster and masked to the hexagon. Only Todos keeps the `MuscleMap`
drawing. The poster has no full-body icon, so `cuerpo-completo.png` was drawn to match: the Core
frame with its figure painted out, plus an SVG figure in the same white/cyan style. The crops come from an 861px-wide image, so they are
upscaled; replace them with higher-resolution sources if they look soft on retina screens.

## Catalogue copies stay linked to their entry (Oct 31, 2026)

The vendor keeps growing `ExercisePresets`, and the startup backfill already took **new** entries to
every gym. What it could not do was **correct** one: each gym held a free-standing copy matched by
name, so fixed instructions or muscles reached only gyms created afterwards, renaming an entry in
code left every gym with both names, and a gym that renamed its copy got the original back at the
next boot (the edge noted above). Phase 1 of the catalogue plan fixes the identity; shared media and
an operator panel are phases 2 and 3.

- **`Exercise.CatalogKey`** (the preset's `Key`, unique per gym, null for hand-made exercises) is the
  identity now, not the name. **`Exercise.CatalogHash`** is a SHA-256 of the preset fields last
  copied in (`ExerciseCatalogSync` in `Domain/Common`).
- **Unmodified = the copy's current content still hashes to `CatalogHash`.** Content, not an
  "edited" flag, on purpose: opening the form and saving untouched (which is how a trainer uploads
  the photo) must not cut the copy off from updates. The hash sorts the two list fields and trims
  the text so the form's re-ordering is not an edit.
- **`SyncAsync`** (behind `SeedAsync`, so registration and the startup backfill use it): links
  pre-key copies by name once, creates missing entries, and rewrites an unmodified copy when its
  entry changed, **name included**. It never touches a customised copy and never brings a deleted
  one back. It also skips any create or rename that would collide with a name the gym already uses.
  It writes only preset fields: image, machines, steps, detailed muscles and the alternative stay
  the gym's.
- **Linking uses the current entry's hash**, so a legacy copy that already differs from today's
  entry counts as customised and is left alone. That is the conservative side.
- "Importar catalogo" sets the key too, and treats the key as "already in the library", so it does
  not re-import a copy the gym renamed.
- **Migration `AddExerciseCatalogKey`** only adds two nullable columns plus the index. SQL cannot
  reproduce the hash, so the first boot after deploy fills the columns through the seeder.

**How to add or fix an exercise from now on:** edit `ExercisePresets.cs` and deploy. **Never change
an existing `Key`.** Changing it unlinks every copy, and the next boot creates a duplicate.

Verified: **244 tests** (236 + 8 in `ExerciseLibrarySeedingTests`): improved entry updates an
untouched copy, edited copy is kept, save-without-changes stays updatable, catalogue rename renames
instead of duplicating, gym rename does not bring the original back, deleted copy stays deleted,
legacy copies link then update, import skips a renamed copy. Live on local Postgres: the migration
applied, and every gym's 39 copies were linked on boot, with the gyms' own exercises left unlinked.
Files: `Domain/Entities/Exercise.cs`, `Domain/Common/ExerciseCatalogSync.cs`,
`Infrastructure/Training/ExerciseLibrarySeeder.cs`, `Application/Abstractions/IExerciseLibrarySeeder.cs`,
`API/Controllers/ExercisesController.cs`, `Infrastructure/Persistence/GymSaaSDbContext.cs`,
`Application/DTOs/Training/ExercisePresetDtos.cs` (comment), migration `20261031174326_AddExerciseCatalogKey`.

## Phone photos and videos are shrunk before upload (Oct 31, 2026)

The server caps exercise media at 2 MB (image) and 3 MB (animation). A phone photo is 3-8 MB and a
15 s phone video 20-30 MB, so a trainer who photographed the machine got an error instead of a card.
That was the blocker for the first real-gym pilot. `frontend/src/mediaCompression.js` now shrinks
both in the browser when the exercise form is saved (`ExerciseLibrary.submitExercise`), before
validation. The server limits and magic-byte checks are unchanged and remain the control.

- **Image** (`optimizeImage`): left as-is when ≤1 MB and ≤1600 px on its longest side. Otherwise it
  is decoded with EXIF orientation, so a portrait phone photo does not come out sideways. It is then
  scaled to 1600/1280/1024 px and encoded as WebP, stepping quality down until it fits. JPEG on a
  white background is the fallback where the browser cannot write WebP. An undecodable file, such
  as HEIC on desktop Chrome, is passed through, and validation rejects it as before.
- **Video** (`reencodeVideo`): runs when the video is over 3 MB or is a `.mov`, which the picker
  now accepts (`video/quicktime`) because that is what an iPhone produces. The output is never a
  `.mov`. The video plays muted into a canvas that `MediaRecorder` records: 720 px, no audio,
  VP9/VP8 WebM, or MP4 on Safari. The bitrate is sized to the duration. MediaRecorder's bitrate is
  only a target, so a retry corrects by the measured overshoot and drops to 540 px, then 400 px.
  The 15 s limit is checked on the original first, because a browser-recorded WebM reports no
  duration.
- **Cost:** recording is real time (a 15 s clip takes ~15 s). The button shows "Optimizando video
  N%". A background tab stops drawing frames, hence the "sin cambiar de pestana" hint.
- **Not covered:** an animated GIF over 3 MB cannot be re-encoded; the message asks for it as a video
  instead. A browser without `MediaRecorder`/`captureStream` gets a message to upload a small MP4.

Verified in the browser pane (visible), sizes in MB:

| Input | Source | Result | Notes |
|---|---|---|---|
| Photo, pure noise | 11.70 | 0.84 | 1600×1200 WebP |
| Light 800 px PNG | — | unchanged | |
| Realistic 1080p clip, 12 s | 10.73 | 1.07 | 720×406, all 300 frames, plays back |
| Pure-noise clip, 6 s | 12.03 | 0.99 | |
| Real form, photo | 8.41 | 0.52 | WebP |
| Real form, video | 5.95 | 0.58 | WebM |

The real-form request then got 402, because the local test gym's trial has expired. The server's
WebP and WebM acceptance is already covered by `ExerciseLibraryTests`. **Not verified:** iPhone
Safari (MP4 recording, `.mov` decoding) and an Android phone. Test both on the pilot's own phones.
Files: `frontend/src/mediaCompression.js` (new), `frontend/src/components/ExerciseLibrary.jsx`.

## Catalogue grows to 69 and the entries are completed (Oct 31, 2026)

The 39 entries were mostly barbell and dumbbell work, had no beginner path into the advanced ones
(Dominadas, Elevacion de piernas colgado), and filled none of the fields the library already supports.
Two changes, both in `ExercisePresets.cs`.

**30 new high-priority entries**, chosen for a commercial gym's machines and for beginners:

| Area | New entries |
|---|---|
| Pecho | Press de pecho en maquina, Contractor, Press de banca con mancuernas |
| Espalda | Remo con mancuerna a una mano, Jalon con agarre estrecho, Dominadas asistidas, Hiperextensiones lumbares |
| Pierna | Sentadilla goblet, Sentadilla hack, Sentadilla en maquina Smith, Aductores en maquina |
| Gluteo | Abductores en maquina, Puente de gluteo |
| Hombro | Elevaciones frontales, Face pull, Press de hombro en maquina |
| Biceps / triceps | Curl en banco Scott, Curl en polea, Extension sobre la cabeza, Fondos en banco |
| Core | Plancha lateral, Elevacion de piernas acostado, Escaladores, Dead bug |
| Cardio | Eliptica, Saltar la cuerda, Jumping jacks |
| Movilidad | Estiramientos de cuadriceps, pectoral y flexor de cadera |

The medium-priority list from the analysis is not added yet.

**Every entry is now complete**, through optional `init` properties on `ExercisePreset`, so the
positional constructor did not change:

- `Equipment` (`EquipmentCategory`) and `PrimaryMuscles`/`SecondaryMuscles` (`Muscle`). Before, the
  muscle map fell back to whole groups: a calf raise lit up the entire leg.
- `AlternativeKey` on the 34 machine, cable or rack-dependent entries, for HU-14 (what the member
  sees when the machine is under maintenance). Examples: Prensa → Sentadilla goblet, Contractor ↔
  Aperturas en polea.
- **New `MovementPattern.Aislamiento`**, stored as text, so no migration. 19 single-joint entries
  were moved to it. They had been forced into the nearest compound pattern (a curl was "traccion
  vertical"), which the future session generator would have miscounted.
- Corrected secondary groups: the curls no longer list Espalda, and Bicicleta no longer lists
  FullBody.

**Sync changes** (`ExerciseCatalogSync`, `ExerciseLibrarySeeder`):

- The fingerprint and `Apply` now cover equipment and the detailed muscles.
- **Pre-key copies are linked as unmodified** when they still hold the old catalogue's content:
  same text, group, type, level and contraindications, with equipment and muscles still empty.
  They get their own hash, so the same boot completes them. A copy is not judged by whether it was
  "never touched", because uploading the machine photo moves `UpdatedAt` and is the first thing a
  gym does. Locally that rule left 33 of `Johan Gym Summit`'s copies behind.
- A hand-made exercise that merely shares a name fails the verbatim-text check and is never
  overwritten. Locally: `Johan Gym Summit`'s own "Sentadilla Hack".
- **Alternatives are proposed only** to copies created or refreshed in that pass, and only if they
  have none. A gym that clears one does not see it return every boot.
- Alternatives go in a **second `SaveChanges` inside a transaction**, in both the seeder and
  "Importar catalogo". Two new rows that point at each other (Contractor ↔ Aperturas) are a cycle EF
  cannot insert in one batch. The first test run failed exactly on this.
- Phase 1's hashes never reached production, so their formula changed freely. The local DB's
  link columns were reset to re-link the way production will.

**Tests:** 253 pass (244 + 9).

- New `ExerciseCatalogIntegrityTests` (no DB) checks every entry:
  - keys and names are unique;
  - every alternative exists and is not the entry itself;
  - contraindications are in the form's vocabulary;
  - primary and secondary muscles do not overlap, since the form would strip the overlap and break
    the "saved untouched" rule;
  - text is present;
  - no isolation entry is marked compound.
- New sync tests:
  - an old copy with a photo gets completed;
  - an old copy whose text the gym rewrote is left alone;
  - a hand-made exercise with a catalogue name is linked but not overwritten;
  - the seeder sets alternatives;
  - import sets alternatives.

**Live on local Postgres:** every gym was linked to all 69 entries, completed, with 19 isolation
entries and 34 alternatives. The library shows "Aislamiento (una articulacion)" and the message
"los 69 ejercicios del catalogo". **The new texts still need a trainer's review before the pilot**,
especially the contraindications.

Files: `Domain/Common/ExercisePresets.cs`, `Domain/Enums/MovementPattern.cs`,
`Domain/Common/ExerciseCatalogSync.cs`, `Infrastructure/Training/ExerciseLibrarySeeder.cs`,
`API/Controllers/ExercisesController.cs`, `frontend/src/components/ExerciseLibrary.jsx` (label),
tests `ExerciseCatalogIntegrityTests.cs` (new) and `ExerciseLibrarySeedingTests.cs`.

## The muscle map is back on both screens (Oct 31, 2026)

`MuscleMap` was still imported by `ClientWorkout.jsx` and `ExerciseLibrary.jsx`, but neither one
drew it any more. Some later change had dropped the JSX and left the import and the trigger behind.

The member's card was the visible part:
- "Ver imagen del ejercicio" appeared whenever an exercise had muscles, and with all 69 entries
  detailed that was every exercise.
- The panel only knew how to show a photo or an animation, so most of the time it opened with
  nothing but "Ocultar".

What each screen does now:
- **Member card.** The panel draws the map under the photo or the animation, and on its own when
  there is neither. The link reads "Ver que musculos trabaja" when there is no photo.
- **Library card.** The frame shows the photo when there is one and the map (without the legend)
  when there is not, in place of the grey "Sin imagen" box. The amber "Sin foto" badge stays.
  With a photo, a "Ver musculos" / "Ver imagen" button switches between them. `cardMediaView` picks
  between photo, animation and map, and replaced the old `showAnimation` flag.

Verified in the dev server by mounting both components with sample data:
- member: the panel paints the posterior deltoid and the trapezius, and an exercise with no
  muscles shows no link;
- library: the card without a photo shows the map, the card with a photo toggles map ↔ photo, and
  the card with neither still shows "Sin imagen";
- no console errors, and `vite build` is green.

Not checked with a real member session: no local gym with an active subscription has a routine
for today.

## Nine contraindication zones and modifiable exercises (Dec 30, 2026)

- `Domain/Common/ContraindicationRules.cs` (mirrored in `frontend/src/contraindications.js`) defines the 9 body zones: `cuello`, `hombro`, `codo`, `muneca`, `espalda_baja`, `cadera`, `rodilla`, `tobillo`, `pie` (replacing the 5-zone array in `ExercisesController`).
- `Exercise.IsModifiable` (Option A: one exercise-level checkbox, automatically coerced to `false` when `Contraindications` is empty) marks exercises that can still be performed by adapting load/range/technique. `SaveExerciseForm.IsModifiable` is nullable `bool?` so legacy callers do not clear it; `ExerciseLibrary.jsx` shows strict zones in rose and modifiable ones in amber.
- `ExerciseCatalogSync.Hash` keeps the canonical string identical when `isModifiable == false`, so existing unmodified catalogue rows in Postgres upgrade cleanly with the new zones and `IsModifiable` flags from `ExercisePresets.cs` on startup. Migration: `AddInjuryZonesAndModifiableExercises`. Covered by `ExerciseCatalogIntegrityTests`, `ExerciseLibraryTests`, and `InjuryProtectionTests`.
