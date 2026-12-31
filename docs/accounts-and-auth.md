# Accounts and authentication

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Registration form: country, city and password (July 18, 2026)

The gym registration form (`GymRegistrationForm.jsx`) was rewritten. City used to be a free-text box
and there was no country at all; the password had no feedback beyond `minLength=8` and a match check
that only fired on submit.

**Country and city are now filterable dropdowns**, built on the new reusable
`components/SearchableSelect.jsx` (a native `<select>` cannot be typed into to filter):

- Data lives in `frontend/src/locations.js`: 16 countries (Latin America, Spain, the US) with flags
  and ~270 cities. Add more there — no component changes needed.
- Type to filter; prefix matches are ranked above substring matches, so typing "san" offers
  "San Jose" before "Bucaramanga".
- Matching **ignores accents** (NFD + `\p{Diacritic}`), because people type both "Bogota" and
  "Bogotá" and neither should come up empty.
- City starts **disabled** with "Elige primero un pais" and is populated from the chosen country.
- **Changing country clears the selected city.** "Cordoba" exists in both Argentina and Spain, and
  "Santiago" in Chile, Panama and the Dominican Republic; keeping the old city would store a
  combination that does not exist.
- Keyboard navigation (arrows/Enter/Escape), click-outside to close, `role="combobox"`/`listbox`,
  and a hidden mirrored input so native `required` validation still works.

**Password feedback** (`frontend/src/passwordStrength.js`): a 5-level strength bar, a checklist of
the five rules that fills in green as they are met, a live "coinciden / no coinciden" indicator with
the confirm field's border tinted to match, and a show/hide toggle. Scoring is not just "rules
passed" — length is weighted and a common password is forced down, because `password1!A` satisfies
all five rules and is still one of the first things any dictionary attack tries.

**This is guidance, not a security control.** The backend still only requires 8 characters
(`AuthController.RegisterGym`); anyone calling the API directly bypasses all of it. Raising the real
floor means changing the server rule too. This is stated in the file's own header comment.

Backend side: `Gym.Country` (nullable, max 80) + the `AddGymCountry` migration; `Country` added to
`RegisterGymRequest` (**required** — the server rejects a blank country with 400, it does not trust
the form), to `GymProfileDto` and to `UpdateGymProfileRequest`, so the country is also visible and
editable from Configuracion. Gyms registered before this change simply have `Country = NULL`.

Verified in the browser against the real backend: filtering, the country→city dependency, keyboard
selection, the full strength scale, the match indicator, and a completed registration whose country
reached PostgreSQL. Also removed the stale "Demo local: la verificacion... hasta conectar el backend"
line from this form.

**Note for whoever changes registration next:** making `Country` required broke 20 integration tests
at once, because the test helpers did not send it. That is the suite working as intended —
`ApiFixture.RegisterGymAsync` and `RegistrationTests.RegistrationBody` are the two places to update.

## Login screen: demo picker removed and failed-login message fixed (July 20, 2026)

Two changes to the authentication screen (`AuthScreen.jsx`):

**The "Cuentas demo" picker was removed.** The four quick-select demo buttons and the
"Selecciona una cuenta... Contrasena demo: Demo123!" line are gone. The demo **login logic itself is
untouched**: `handleLogin` in `App.jsx` still checks the local mock `users` array first, so a demo
account still works by typing its email and `Demo123!` — there is just no longer a one-click picker on
the login screen. Removing it made `useDemo`, the `getRoleLabel` import and the `users` prop dead, so
they were dropped from `AuthScreen` (and the `users` prop from the `AuthScreen` render in `App.jsx`).

**A failed login showed the wrong message.** `apiClient.js` treated *every* 401 as an expired
session: a wrong password on the login screen showed "Tu sesion expiro. Inicia sesion de nuevo."
(confusing — the user never had a session) and also fired the logout hook. Now the 401 handler
branches on whether a token is held: a 401 **with** a token is a real session expiry (logout, same as
before); a 401 **without** a token is a failed login (or other anonymous call) and surfaces the
backend's own plain-string body ("Correo o contrasena incorrectos.") without triggering logout. The
backend already returned that same message for both a wrong password and an unknown email (so it never
reveals which emails are registered); that message now actually reaches the user. The connection-error
text ("No se pudo conectar con el servidor") is now only shown for a genuinely unreachable backend.

Files: `components/AuthScreen.jsx`, `apiClient.js`, `App.jsx`. Verified in the browser against the real
backend and local Postgres.

## Security fix: SubscriptionController deleted (July 18, 2026)

The `IgnoreQueryFilters()` scan in the new test suite found a real hole. `SubscriptionController` was
a prototype leftover that never received the July 15 auth hardening:
`POST /api/subscriptions/self-service/register-and-pay` was `[AllowAnonymous]`, took `TenantId`
**straight from the request body**, and called `IgnoreQueryFilters()` — so by design it wrote a
`Member`, `Subscription` and `Payment` into whichever gym the caller named, with no token and no rate
limiting. It was unreachable only by accident (`IPaymentGateway` had no implementation and was never
registered in DI, so the controller could not be constructed), and would have become a live
unauthenticated cross-tenant write the moment anyone wired up a payment gateway.

Its other action, `POST /api/subscriptions/admin/members`, merely duplicated `MembersController`
(worse: no biometrics, no optional email), which is what the frontend actually uses.

Deleted along with the 6 files it was the only consumer of: `Application/Payments/*` (the
`IPaymentGateway` abstraction) and `Application/DTOs/Subscriptions/*`. All recoverable from git
history if online card payments are rebuilt later — which should be done deliberately, not inherited
from a prototype. `AnonymousEndpointTests` now guards the general case: every endpoint reachable
without a token must be on a reviewed allow-list **and** be rate-limited.

## Account lockout: per-account brute-force protection (July 23, 2026)

The only defence against password guessing used to be the IP-based rate limiter
(`[EnableRateLimiting("auth")]`, 10/min per IP). That does nothing against a **distributed** guess —
one account, many IPs — and it punishes a whole gym behind one office IP for one person's fat
fingers. Login now also locks a **single account** after too many failures, tracked on the user row
so it is **independent of the caller's IP**. The two controls are complementary, not a replacement.

- Two new columns on `Users` (`AddUserLoginLockout` migration): `FailedLoginAttempts` (int, default
  0) and `LockoutEndsAt` (nullable `timestamptz`). Existing rows get `0` / `NULL`.
- `AuthController.Login`: a wrong password increments the counter; on reaching the threshold the
  account is locked (`LockoutEndsAt = now + LockoutMinutes`) and the counter reset. **While locked,
  even the correct password is refused** — the lock check runs *before* the password check, so a
  lucky guess during the window still fails. A successful login clears the counter and any stale lock.
- **Configurable, with a kill switch**, bound to the `AccountLockout` section (`AccountLockoutOptions`,
  next to `JwtOptions`): `MaxFailedAttempts` (5), `LockoutMinutes` (15), `Enabled` (true). Set
  `Enabled=false` to disable without a deploy if it ever misfires on a real customer — same
  escape-hatch pattern as `Billing:EnforceSubscription`. Named `AccountLockoutOptions` on purpose:
  `LockoutOptions` collides with `Microsoft.AspNetCore.Identity.LockoutOptions`, which is in scope
  wherever the password hasher is (a plain `LockoutOptions` fails to build with `CS0104`).

**Tradeoffs, chosen deliberately:**

- **Mild user enumeration.** A locked account returns a distinct "Demasiados intentos" message, so an
  attacker who has already guessed wrong `MaxFailedAttempts` times learns the account exists. Standard,
  and gated behind that many failures plus the IP limiter; kept because the alternative (a generic
  message even when the correct password is being refused) is worse for the real user, who then has no
  idea why the right password does not work.
- **Lockout is a DoS on the victim.** Anyone who knows an email can lock it for `LockoutMinutes` by
  failing on purpose. Inherent to any account lockout; mitigated by keeping the window short and
  self-expiring, and the lock never *extends* on further attempts while already locked.

Files: `Domain/Entities/User.cs`, `Infrastructure/Auth/AccountLockoutOptions.cs` (new),
`Infrastructure/DependencyInjection.cs`, `API/Controllers/AuthController.cs`, `API/appsettings.json`,
migration `20260724001303_AddUserLoginLockout` (the id is UTC, so it reads one day ahead of this
section's local date).

Covered by `AccountLockoutTests` (2 tests): the account locks after the threshold **even when every
attempt comes from a different IP** (proven via the test factory's random-per-request client IP — see
`GymApiFactory.ClientIpStartupFilter`), and a successful login before the threshold resets the
counter. **Verified to actually fail:** flipping `AccountLockout:Enabled` to `false` turns the lockout
test red. All 59 integration tests pass against the local Postgres.

## Login screen: show/hide password (July 26, 2026)

The login password field got the same eye / eye-off toggle the registration form already had, with
the same icons and the same `Mostrar contrasena` / `Ocultar contrasena` labels, so both screens
behave identically. The button is `type="button"`, so it never submits the form.

Its spacing differs from the registration form on purpose: the `mt-1.5` sits on the wrapper `div`
rather than on the input, so the relative box matches the field exactly and
`top-1/2 -translate-y-1/2` centres the button with no correction. `GymRegistrationForm` keeps that
margin on the input itself, which is why it needs its `mt-[3px]` nudge.

The "Contrasena temporal" field in `AccessManagement.jsx` was deliberately left alone — it is
declared `type="text"` because an admin has to read it out to the new user.

Files: `frontend/src/components/AuthScreen.jsx`.

## Session revocation, protected owner, forwarded client IP (Nov 1, 2026)

- `User.SessionVersion` travels in the JWT as `sv` and is checked in `OnTokenValidated` (Program.cs) together with `User.IsActive`, one PK lookup per request. Bumped by `StaffController.Toggle`, `AuthController.ResetPassword`, `MembersController.Delete` (the member's app account) and a password change in `GrantAccess`: the open session dies immediately instead of up to 12 h later. Tokens issued before this change have no `sv` and count as 0.
- `ResetPassword` also clears the lockout and marks the user's other unused reset tokens as used.
- Only an Owner can create or (de)activate Owner/Admin accounts; an Admin manages Reception and Trainer only (403 otherwise).
- `UseForwardedHeaders` (X-Forwarded-For/Proto, last hop only) so the per-IP rate limiter sees the client and not the Coolify proxy, which had made it one 10-logins-per-minute bucket for the whole platform. `ForwardedHeaders:Enabled=false` turns it off if the API is ever exposed without a proxy.
- Unique-index races (`23505`) now return 409 with a readable message instead of 500 (`ExceptionHandlingMiddleware`).
