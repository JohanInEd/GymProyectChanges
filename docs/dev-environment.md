# Development environment

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Local development environment (set up July 16, 2026)

PostgreSQL 16.6 was installed locally on this machine using the **official portable binaries** (zip from `get.enterprisedb.com`, no installer, no admin rights):

| | |
|---|---|
| Binaries | `D:\pgsql` (includes pgAdmin 4) |
| Data directory | `D:\pgdata` |
| Port | `5432` (the machine also runs SQL Server Express on 1433 — no conflict) |
| Superuser | `postgres` — the password is **not written here on purpose** (this repo is public). It already lives in this machine's user-secrets. |
| Database | `GymSaaS_Dev` |

The connection string is stored machine-locally via user-secrets and is never committed:

```bash
# from backend/src/API — only needed once per machine, or if the cluster is recreated
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=GymSaaS_Dev;Username=postgres;Password=<local password>"
dotnet user-secrets list   # shows the value currently configured on this machine
```

**It is NOT registered as a Windows service**, so it does not start automatically after a reboot. Start it with:

```bash
D:\pgsql\bin\pg_ctl -D D:\pgdata -l D:\pgdata\server.log start
```

(`pg_ctl -D D:\pgdata status` to check, `stop` to stop.) Registering it as a service needs admin rights and has not been done.

Run the whole stack locally:

```bash
# backend (http://localhost:5080) — needs Postgres running first
dotnet run --project backend/src/API/GymSaaS.Api.csproj

# dashboard (http://localhost:5173/app/) — frontend/.env.local points it at the backend
cd frontend && npm run dev

# landing (http://localhost:5174) — enter here for the production-like flow
cd landing && npm run dev
```

`.claude/launch.json` has an entry for each of the three, so they can also be started by name.

Since Nov 18, 2026 the `backend` entry runs `scripts/dev-backend.ps1` instead of `dotnet run` directly: if `pg_ctl status` says PostgreSQL is down it starts it, waits until `pg_isready` says it accepts connections, then runs the same `dotnet run ... --urls http://localhost:5080`. Before that, starting the backend from the app after a reboot crashed it within seconds ("Failed to connect to 127.0.0.1:5432" during migrations), several times in a row. `PG_BIN` / `PG_DATA` override the `D:\pgsql\bin` / `D:\pgdata` defaults. Same thing by hand: `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-backend.ps1`.

Two things the first version got wrong, both fixed and re-tested (cold start, stop, warm start):
- 🔴 **PostgreSQL is launched through WMI (`Win32_Process.Create`), not as a child of the script.** The app stops a launch entry by killing everything it spawned, so a PostgreSQL started from the script died with the backend (workers failed with `0xC0000142`, server shut down) and the next start crashed. Now stopping the backend leaves PostgreSQL running and no `GymSaaS.Api` process or 5080 listener behind.
- **An open port is not "ready".** After an unclean stop PostgreSQL listens while it replays the WAL and answers `57P03: the database system is starting up`; the script waits on `pg_isready -U postgres` (without `-U` the server logs a `role "<windows user>" does not exist` line on every check).

🔴 **`Cors:AllowedOrigins` must list both dev ports.** The dashboard is reachable at
`localhost:5173/app/` *and*, through the landing's proxy, at `localhost:5174/app/` — and the browser
sends the origin it was loaded from. With only `5173` allowed, entering through the landing made
every API call fail the preflight, and the app reported it as **"No se pudo conectar con el
servidor."** — which reads as a dead backend even though the backend is fine and the log says
`Request origin http://localhost:5174 does not have permission to access the resource`. Both ports
are allowed in `appsettings.Development.json` since July 26, 2026. Production is unaffected: one
Nginx serves both paths from a single origin, so this cannot happen there.

`launchSettings.json` sets `ASPNETCORE_ENVIRONMENT=Development`, which is what makes user-secrets load. Without it `dotnet run` starts in Production and fails with "Connection string 'DefaultConnection' is required."

## Operator scripts

`scripts/list-users.sh` (added July 19, 2026) lists the registered staff/owner accounts grouped by gym (email, name, role, active, created), with optional `GYM=` / `EMAIL=` substring filters. Same `DATABASE_URL` (+ optional `PG_BIN`) convention as the backup script. **It does not — and cannot — show passwords:** only the one-way PBKDF2 `PasswordHash` is stored (ASP.NET Core `PasswordHasher`), so there is no plaintext to read; a locked-out user is helped via `POST /api/auth/forgot-password`, never by reading or setting their password. The file ends with a copy-paste `psql` one-liner for running it straight from the Coolify Postgres terminal (where `$POSTGRES_USER`/`$POSTGRES_DB` are already set), since the classifier blocks typing into that terminal from here.

## Backups

`scripts/backup-db.sh` (added July 16, 2026) dumps the database with `pg_dump --format=custom` (compressed, restorable with `pg_restore`), timestamps the file, and prunes to the newest `RETENTION` dumps (default 14).

```bash
# local (this machine)
PG_BIN="D:/pgsql/bin" \
DATABASE_URL="postgresql://postgres:<local password>@localhost:5432/GymSaaS_Dev" \
  ./scripts/backup-db.sh

# restore over an existing database
pg_restore --clean --if-exists --no-owner --no-privileges -d "$DATABASE_URL" backups/<file>.dump
```

`backups/` and `*.dump` are gitignored: dumps contain real gym data and this repo is public. Note `DATABASE_URL` carries the password, so pass it from the environment — never hard-code it. If the password contains `!` or other URL-reserved characters, percent-encode it (`!` -> `%21`).

**Verified July 16, 2026**: a local dump was restored into a scratch database and matched the original exactly (23 tables; same row counts for Gyms/Members/Payments/SaasSubscriptions). A backup that has never been restored is not a backup.

**Still to do for production** (needs Coolify access, not yet done):
- Prefer **Coolify's built-in scheduled backups** on the PostgreSQL resource (it supports a schedule + S3 off-site storage) over a hand-rolled cron. Set a schedule, an off-site destination, and a retention.
- Whatever the mechanism, **test a restore at least once** — otherwise you only think you have backups.
- Take a manual backup immediately **before** the first deploy of the July 16 migrations, since that deploy applies four migrations to the live database.

## Why PostgreSQL and not SQL Server (decided July 16, 2026)

The machine also has a SQL Server Express database `GymApp` (`JOHAN\SQLEXPRESS`) with an earlier, hand-made schema: `ETGimnasio`, `ETUsuarioGym`, `ETRoles`, `ETProductos`, `ETVentas`, `ETDetalleVentas`, `PMPagos`, `PMPlanesMembresia`, `Gestion_Modelo_Saas`, `Saas_Invoices`. **The decision is to stay on PostgreSQL.** Reasons, for the record:

- Production already runs Postgres on Coolify and is live at `gymassist.online`.
- The backend is Npgsql-based and uses Postgres-specific SQL (the filtered unique index on `Attendances`).
- **The project is code-first**: the C# entities + EF migrations *are* the schema; the database is generated from them. Designing tables by hand in SSMS and porting later would create two designs that diverge.
- `Program.cs` runs `dbContext.Database.Migrate()` at startup, so a hand-created schema would break the migration history and the app would fail to start.
- SQL Server Express caps at 10 GB per database.
- Those tables were checked and are **empty** (only `ETGimnasio` 2 rows, `ETRoles` 1, `ETUsuarioGym` 1) — there was nothing to migrate.

`GymApp` was left untouched as a **design reference**. Its ideas are being ported into the EF model instead (SaaS billing already was; product sales are still pending — see Known gaps).
