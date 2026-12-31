# Landing and branding

> Moved verbatim out of [CONTEXT.md](../CONTEXT.md) on Oct 18, 2026. Cross-references such as
> *see "Routines"* name a section title; the index in CONTEXT.md says which file holds it.

## Landing page, /app/ split and legal pages (July 24, 2026)

The marketing landing page from the separate `D:\LandingPageGym-main` workspace was brought into this
repo as `landing/`. `gymassist.online` now serves the landing at the root and the dashboard at
`/app/`.

**Why two builds and not one app.** The two projects do not share a stack: the landing is
**Tailwind 4 / React 19 / Vite 8** (CSS-first `@theme`, `@tailwindcss/vite`, framer-motion,
lucide-react) and the dashboard is **Tailwind 3 / React 18 / Vite 6** (PostCSS, `tailwind.config.js`,
`darkMode: "class"`). Two Tailwind majors cannot share one build, and porting either one risks
breaking a working UI — the dashboard alone is ~20 components of v3 markup. So they stay as two
independent `npm` projects, built separately and combined only at the Nginx layer. Neither codebase
had to be restyled.

- **`Dockerfile` (repo root, new)** — three stages: `node:22-alpine` builds `landing/` (Vite 8 needs a
  newer Node than the dashboard's Vite 6), `node:20-alpine` builds `frontend/` (unchanged, proven),
  then `nginx:1.27-alpine` copies `landing/dist` to the web root and `frontend/dist` to `html/app`.
  `VITE_API_BASE_URL` is still a build arg on the dashboard stage only.
- **`nginx.conf` (repo root, new)** — one server, two SPA fallbacks. `/app/` gets its own
  `try_files ... /app/index.html` so a refresh inside the dashboard never lands on the landing.
  `location = /app` 301s to `/app/`. Cache rules are preserved from the old config and extended to
  both apps via the regex location `~ ^/(app/)?assets/` (regex locations beat prefix locations in
  Nginx, so it also covers `/app/assets/`), with both `index.html` shells `no-cache`.
- **`frontend/vite.config.js`** — `base: "/app/"`. This is what makes the dashboard's built asset URLs
  `/app/assets/...`. Verified in the build output. Nothing in the dashboard navigates by absolute
  path, so nothing else needed changing (checked).
- **`backend/.../appsettings*.json`** — `Frontend:BaseUrl` gained the `/app` suffix so emailed
  reset/verify links keep working. `AuthController` builds `{BaseUrl}/?reset=...` after trimming a
  trailing slash, so the result is `https://gymassist.online/app/?reset=TOKEN`.

**Legal pages.** `landing/public/privacidad.html` and `terminos.html`, plus the shared
`landing/public/_legal.css`. Plain static HTML on purpose — no router in either app, and a legal
document has no reason to be a React component. Nginx's `try_files $uri $uri.html` serves them at the
clean URLs **`/privacidad`** and **`/terminos`**.

They reference their stylesheet and favicon by **relative** path (`_legal.css`, not `/_legal.css`).
This matters: with a leading slash, double-clicking the file in Explorer loads
`file:///D:/_legal.css`, which does not exist, and the page renders as raw unstyled HTML — which is
exactly how it was first reported as "not working". Relative paths resolve correctly in all four
cases (`/privacidad`, `/privacidad.html`, the built `dist/`, and `file://`), because the pages and
the stylesheet always sit in the same directory. The cross-page links (`/`, `/terminos`, `/app/`)
stay absolute — they are site routes and must keep the clean URLs in production — so they are still
the one thing that cannot work from `file://`. A small inline script shows a banner explaining that,
but only when `location.protocol === "file:"`; served, it is inert and takes no space. They are styled to match the landing but load **no
external font and make zero third-party requests** (verified: `performance.getEntriesByType`
returned an empty list of non-localhost resources) — a privacy policy that phones home to a CDN
undercuts its own contents.

Both documents are **honest drafts, not publishable text**: 14 `[POR COMPLETAR]` markers for the
legal identity, retention periods, sub-processors and jurisdiction, and two amber "verify before
publishing" boxes on the Conservación and Seguridad sections — because the system does **not** yet
have scheduled deletion, production backups, or a working email sender, and a policy must not promise
those. The data inventory in them was read off the actual EF entities and is accurate.

The central legal point they encode: **for gym staff we are the controller, for gym members we are
the processor** — the member never signed up with us. That means a DPA annexed to each gym's
contract, which does not exist yet. Member body measurements, body fat and trainer notes are
health-related data (special category under GDPR, *dato sensible* under Ley 1581/2012), and nothing in
`ClientForm.jsx` captures the member's consent; the gym has to.

**Navigation.** The landing's three "Admin" buttons were dead `<button>`s; they are now
`<a href="/app/">`. The footer gained a bottom bar with **Privacidad** and **Términos**. On the
dashboard login screen, the "Al continuar, aceptas..." line (added the same day) links to the same
two pages, `target="_blank"` so the login form is not lost.

The return trip is a **"‹ Volver al inicio"** link (`<a href="/">`) in `AuthScreen.jsx`, placed in
the shared shell **outside** the three-way mode switch, so it renders identically on login, on the
invite-code gate and on the registration form. It replaced the old `lg:hidden` GymFlow wordmark
block, which is now the left half of the same flex row (still mobile-only, since the green panel
already carries the brand on `lg`). The login eyebrow lost its `mt-8 ... lg:mt-0` hack — that margin
only existed to clear the old wordmark, and the new row's `mb-6` now spaces all three modes
consistently.

⚠️ **In dev, "Volver al inicio" only works if you entered through the landing on 5174.** The link is
`/`, so from the dashboard's own dev server it resolves to `localhost:5173/`, which is not the
landing (that server has `base: "/app/"`). This is a dev-only artifact of running two servers; in
production one Nginx owns both paths on one origin, so `/` is always the landing.

**Dev ergonomics.** `landing` runs on **5174** (`strictPort`), since 5173 is the dashboard and that
port is baked into `.env.local`, CORS and `appsettings.Development.json`. Two small config additions
make dev match production: the landing proxies `/app` to `localhost:5173`, and the dashboard proxies
`/privacidad|/terminos|/_legal.css` to `localhost:5174`.

🔴 **Both dev servers must be running, or "Admin" looks broken.** Clicking Admin on the landing with
nothing listening on 5173 gives `GET /app/ -> 502 Bad Gateway` (`http proxy error: /app/`,
`ECONNREFUSED` in the landing's terminal) and the browser appears to do nothing. This was reported
as an Admin-button bug on July 24, 2026 and was not one — the link was fine, the dashboard server had
stopped. **This failure mode does not exist in production**, where a single Nginx serves both from
one image and there is no second process to be down. When Admin seems dead in dev, check
`localhost:5173/app/` directly before touching the markup. The landing also has a **12-line dev-only
Vite plugin** (`htmlExtensionFallback`) that reproduces Nginx's `$uri.html` probe — without it
`/privacidad` falls through to the SPA in dev and the footer links appear broken, which invites
someone to "fix" them to `/privacidad.html` and break production instead. `.claude/launch.json` has a
`landing` entry.

**Verified** with both dev servers running: landing renders with no console errors; `/privacidad` and
`/terminos` resolve at the clean URLs with correct styling, 3 tables, and every table-of-contents
anchor resolving; `/app/` serves the dashboard, which mounts and shows the login screen with assets
under `/app/`; the Admin links and legal links carry the right hrefs. `npm run build` passes for both
apps (landing 349 kB / 110 kB gzip, dashboard 406 kB / 107 kB gzip).

🔴 **NOT verified: the Docker image and the Nginx routing.** There is no Docker in this dev
environment, so the repo-root `Dockerfile` has never been built and `nginx.conf` has never been
parsed. The dev-server proxies reproduce the *routing* but not the *Nginx config itself*. On the first
deploy, check in this order: (1) the build succeeds at all — Base Directory must be `/`; (2)
`gymassist.online` shows the landing; (3) `gymassist.online/app/` shows the login screen and its
assets return 200, not 404; (4) a hard refresh on `/app/` stays on the dashboard; (5) `/privacidad`
resolves without the `.html`.

**Known cosmetic debt introduced with the landing** (all pre-existing in that project, none blocking):

- The **contact form is fake**: `Contact.jsx` `handleSubmit` only sets local state and shows
  "¡Mensaje enviado! Te contactaremos muy pronto." The message is discarded. This is a live promise
  the product does not keep and should be wired to a real endpoint or removed.
- Placeholder contact details: `hola@gymflow.app` and `+52 (55) 1234 5678` (a Mexico City number).
  The address kept its old spelling through the July 26 rename **on purpose** — renaming it would
  have invented an address that does not exist, which is worse than an obviously fake one.
- The landing's `index.html` loads **Plus Jakarta Sans from Google Fonts**, so the root page sends
  visitor IPs to Google. Until July 24 the site made no third-party requests at all. It is disclosed
  in the privacy policy; self-hosting the font would remove both the disclosure and the dependency.
- ~~**Brand split: the UI says "GymFlow" everywhere, the domain and the login notice say
  "Gymassist".**~~ — **settled July 26, 2026**: everything user-facing now says **Gym Assist**. See
  "Rebrand to Gym Assist" below.
- The landing's plan tiers (Básico / Pro / Premium, with per-tier user and plan caps) do **not** match
  the backend's `SubscriptionPlan` values (`trial` / `starter` / `professional`), and none of those
  caps are enforced anywhere in the code.

## Rebrand to Gym Assist (July 26, 2026)

The product is called **Gym Assist**. The UI said "GymFlow", the login notice said "Gymassist" and
the backend emails said "GymAssist" — 33 occurrences across 15 files, all now "Gym Assist": both
dashboard wordmarks and the login copy, the landing's header / hero / features / plans / footer /
contact, page titles and meta descriptions, both legal pages, and the password-reset and
email-verification subjects and body.

The rename was deliberately **case-sensitive**, which is what made it safe to do in bulk. Four
lowercase `gymflow` strings were left untouched:

- `gymflow-session` (`session.js`) and `gymflow-registered-gyms` (`App.jsx`) — **localStorage keys**.
  Renaming them logs every user out and orphans locally registered gyms, for no visible gain. They
  are invisible to users; leave them alone.
- `gymflow-landing` — the landing's npm package name, internal only.
- `hola@gymflow.app` — a placeholder address (see the landing's cosmetic debt above).

The backend email templates now say Gym Assist, but no provider is wired yet, so they still only
reach the log.

## Configuracion: owner labels, and the Rol field is gone (July 26, 2026)

In "Datos del gimnasio", "Nombre del usuario" / "Correo del usuario" became **"Nombre propietario"**
and **"Correo propietario"**, and the **Rol dropdown was removed entirely**.

That dropdown was already fake. `adapters.js` hard-codes `adminRole: "Propietario"` when mapping
`GET /api/gym`, and the gym-profile DTO has no role field at all — so choosing "Administrador" or
"Recepcion" updated local state, looked saved, and reverted on the next refetch. The role now renders
as a small badge beside the owner's name in the gym summary card on the right, which is what it
actually is: a fixed fact about the owner, not a setting.

`profileForm.adminRole` is still held in state and still sent on save, because the demo (no backend)
path reads it back for that badge. Only the input is gone.

Files: `frontend/src/components/GymSetup.jsx`.

## Custom gym logo and login cleanup (Dec 30, 2026)

- **Separate `GymLogo` table (`20261230173500_AddGymLogo`):** 1:1 with `Gym` (`OnDelete: Cascade`, listed in `IntentionallyGlobal`). `GET /api/gym`, `GET /api/gym-codes/{code}` and `GET /api/me/summary` project only `ContentHash` to build `/api/gym-codes/{code}/logo?v={hash}` and never read `Bytes` (pinned with `SqlRecorder` in `GymLogoTests.cs`).
- **Validation & caching:** `GymLogoRules` enforces ≤512 KB and JPG/PNG/WebP magic bytes (no SVG, preventing XSS). `PUT/DELETE /api/gym/logo` require `GymAdmin`; `GET /api/gym-codes/{code}/logo` is anonymous, `"auth"` rate-limited (listed in `AnonymousEndpointTests`), and serves `ETag` + `immutable` cache headers when `v` matches.
- **Frontend:** `optimizeLogo` (`mediaCompression.js`, max 512 px) shrinks files in-browser; `GymLogo.jsx` renders the logo with initials fallback across `GymCodeGate`, `AuthScreen` (member login + saved in `gymassist-client-gym`), `ClientHome`, `GymSetup`, `GymRegistrationForm` (uploaded right after `register-gym` returns the token), and the staff sidebar. Also removed the developer backend/demo footnote from the green panel in `AuthScreen.jsx`.
