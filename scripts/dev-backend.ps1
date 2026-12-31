# Starts the backend for local development, starting the local PostgreSQL first if it is down.
#
# PostgreSQL here is the portable install (D:\pgsql, data in D:\pgdata), not a Windows service, so it
# does not come back after a reboot or sign-out. Without it `dotnet run` dies a few seconds in with
# "Failed to connect to 127.0.0.1:5432" while applying migrations. .claude/launch.json runs this script
# for the "backend" entry, so starting the backend from the app brings the database up too.
#
# Override the paths with PG_BIN / PG_DATA if your install lives elsewhere.

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$pgBin = if ($env:PG_BIN) { $env:PG_BIN } else { "D:\pgsql\bin" }
$pgData = if ($env:PG_DATA) { $env:PG_DATA } else { "D:\pgdata" }
$pgCtl = Join-Path $pgBin "pg_ctl.exe"

function Test-Postgres {
    & $pgCtl -D $pgData status *> $null
    return $LASTEXITCODE -eq 0
}

# Ready = accepting connections. An open port is not enough: after an unclean stop PostgreSQL listens
# while it replays the WAL and answers "57P03: the database system is starting up", and the backend's
# migrations die on that.
function Test-PostgresReady {
    $pgIsReady = Join-Path $pgBin "pg_isready.exe"
    # -U postgres: without it pg_isready tries the Windows user name and the server logs a
    # "role ... does not exist" FATAL line on every check (the answer is the same either way).
    & $pgIsReady -h 127.0.0.1 -p 5432 -U postgres *> $null
    return $LASTEXITCODE -eq 0
}

if (Test-Path $pgCtl) {
    if (-not (Test-Postgres)) {
        Write-Host "PostgreSQL is not running; starting it ($pgData)..."
        # Started through WMI and not as a child of this script, on purpose: the app stops a launch
        # entry by killing everything it spawned, so a PostgreSQL started from here died with the
        # backend (its workers failed with 0xC0000142 and the server shut down). A process created by
        # Win32_Process.Create belongs to the WMI service, not to this script, and outlives it.
        $log = Join-Path $pgData "server.log"
        $commandLine = "`"$pgCtl`" -D `"$pgData`" -l `"$log`" start"
        $created = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{
            CommandLine      = $commandLine
            CurrentDirectory = $pgBin
        }
        if ($created.ReturnValue -ne 0) {
            Write-Error "Could not launch pg_ctl (Win32_Process.Create returned $($created.ReturnValue))."
            exit 1
        }

        $deadline = (Get-Date).AddSeconds(60)
        while (-not (Test-Postgres)) {
            if ((Get-Date) -gt $deadline) {
                Write-Error "PostgreSQL did not start within 60 s. See $log."
                exit 1
            }
            Start-Sleep -Milliseconds 500
        }
    }

    # Also when it was already running: it may have just been started (here or by hand) and still be
    # recovering. pg_ctl status turns true as soon as postmaster.pid appears.
    if (-not (Test-PostgresReady)) {
        Write-Host "Waiting for PostgreSQL to accept connections..."
        $deadline = (Get-Date).AddSeconds(120)
        while (-not (Test-PostgresReady)) {
            if ((Get-Date) -gt $deadline) {
                Write-Error "PostgreSQL is not accepting connections on 5432. See $(Join-Path $pgData 'server.log')."
                exit 1
            }
            Start-Sleep -Milliseconds 500
        }
        Write-Host "PostgreSQL is up."
    }
    else {
        Write-Host "PostgreSQL is accepting connections."
    }
}
else {
    Write-Warning "pg_ctl not found at $pgCtl; starting the backend without checking PostgreSQL."
}

Set-Location $repoRoot
& dotnet run --project backend/src/API/GymSaaS.Api.csproj -- --urls http://localhost:5080
exit $LASTEXITCODE
