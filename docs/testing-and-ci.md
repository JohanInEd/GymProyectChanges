# Testing and CI

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Automated tests (added July 18, 2026)

Location: `backend/tests/GymSaaS.IntegrationTests/` — 176 xUnit integration tests. See that folder's
`README.md` for the full picture; the essentials:

- They boot the **real** application via `WebApplicationFactory<Program>` (real JWT bearer auth, the
  `TenantStaff` policy, rate limiter, middleware, every controller). Nothing is stubbed except the
  database connection. `Program.cs` ends with `public partial class Program;` purely so the factory
  can reach it.
- They need a **real PostgreSQL** (the behaviour under test is provider-level query filtering, plus
  the Postgres-specific filtered unique index). Each run creates and drops its own `gymsaas_test_*`
  database; `GymSaaS_Dev` is never touched. Connection string comes from `GYMSAAS_TEST_CONNECTION`,
  falling back to the API's user-secrets, so no extra setup on a machine where `dotnet run` works.
- Coverage: cross-tenant isolation (lists and **21 by-id endpoints** hit with the other gym's ids),
  auth boundaries (no token, wrong signature, tampered tenant claim, expired token, `X-Tenant-Id`
  header ignored), the EF model itself by reflection (every `ITenantScoped` entity has a filter that
  really uses `TenantId`; no new `IgnoreQueryFilters()`), anonymous-endpoint allow-list,
  registration/invite-code rules (including that the country is required and stored),
  subscription enforcement, the duplicate-SKU rules, the charge taken at client registration,
  per-account login lockout (independent of the caller's IP), the date a renewal is anchored on
  when the payment is registered late, and the **role** boundary — that a member's token is refused
  by all 11 staff controllers, which cross-tenant tests would never catch since member and staff
  share a tenant.
- Test files: `TenantIsolationTests`, `AuthenticationBoundaryTests`, `TenantFilterConfigurationTests`,
  `RegistrationTests`, `AnonymousEndpointTests`, `SubscriptionEnforcementTests`, `InventorySkuTests`,
  `MemberRegistrationPaymentTests`, `AttendanceAutoCloseTests`, `AccountLockoutTests`,
  `PaymentRenewalDateTests`, `ClientAccountTests`, `MachineInventoryTests`, `ExerciseLibraryTests`,
  `RoutineTests`, `ExercisePresetTests`, `TrainerScopeTests`, `ClassPermissionTests`.
- **`SqlRecorder`** (added July 29, 2026) is an EF `DbCommandInterceptor` registered by
  `GymApiFactory`, so a test can assert on the *query* and not only on the response. It exists because
  one test could not be written any other way: see the false negative documented in "Training domain".
- **Verified to actually fail**: removing the `HasQueryFilter` from `Member` turns 8 tests red,
  naming the entity and the operations that became possible. Worth repeating after any change to the
  isolation mechanism — a suite that has never failed proves nothing.

```bash
# Postgres must be running first (it is not a Windows service — see Local development environment)
dotnet test backend/tests/GymSaaS.IntegrationTests/GymSaaS.IntegrationTests.csproj
```

**Implementation detail worth knowing:** the `_tenantProvider == null ||` escape hatch in the query
filters does **not** work at query time. EF evaluates `_tenantProvider.CurrentTenantId` while
extracting query parameters, before the `||` short-circuit applies, so a null provider throws instead
of returning every tenant's rows. It only matters for design-time model building. Tests that need to
read across tenants use `.IgnoreQueryFilters()` explicitly.

## CI (added July 18, 2026)

`.github/workflows/ci.yml` runs on every push and pull request:

- **backend**: `postgres:16` service container, Release build, the integration tests, results
  uploaded as an artifact. Uses `GYMSAAS_TEST_CONNECTION`; no user-secrets involved.
- **frontend**: `npm ci` + `npm run build`, mirroring the Dockerfile.
