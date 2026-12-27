# Web application

The web application of BooKing, in Ukrainian and English. Next.js 16 (App Router), React 19, TypeScript,
Tailwind CSS v4, next-intl.

- Travelers: search, property page, booking, payment and "My bookings".
- Partners (`/extranet`): properties, room types, rooms, prices by date, bookings with check-in and
  check-out, and the team. People join a team through an invitation link (`/invitations`).
- Saved properties: a button on the property page and a list at `/account/favorites`.
- Reviews: guests rate a completed stay on the booking page; the property page shows the average and the latest reviews.
- Accounts: sign-in, registration, email confirmation, password reset (`/forgot-password`, `/reset-password`) and password change (`/account/password`).
- Admins (`/admin/moderation`): approving and suspending properties.

Dates are picked in a calendar in the language of the site (`react-day-picker` in a native dialog), because a
browser shows its own date inputs in its own language. Without JavaScript the forms use native date inputs.

Planned: photos, stopping sales for a date, rate plans and payouts. The API does not have them yet.

## Running locally

Start the database and the API first (see the [root README](../README.md)); the API listens on
`http://localhost:5183`. Then:

```bash
cd frontend
npm ci
cp .env.example .env.local
npm run dev                  # http://localhost:3000
```

| Variable | Meaning | Default |
|---|---|---|
| `API_BASE_URL` | Address of the API, used only by the Next.js server | `http://localhost:5183` |
| `PAYMENTS_TEST_MODE` | `true` shows a button that completes a payment through the API's development endpoint | off |
| `TRUSTED_PROXY_HOPS` | Reverse proxies in front of this server that add to `X-Forwarded-For`; the visitor's address is then passed to the API for its limits | `0` |

With `TRUSTED_PROXY_HOPS` above 0 this server must be reachable only through the proxy, or a visitor can
claim any address. Behind a proxy, the API must also list this server in `ForwardedHeaders:KnownProxies` or `KnownNetworks`.

A new hotel waits for an admin's approval before search shows it.

## Scripts

| Command | What it does |
|---|---|
| `npm run lint`, `npm run typecheck` | static checks |
| `npm test` | unit tests (Vitest) |
| `npm run build`, `npm start` | production build and server |
| `npm run api:generate` | regenerates `src/lib/api/schema.d.ts` from the running API; run it after an API change |
| `npm run test:e2e` | the traveler and partner flows in a browser (Playwright) |

The end-to-end tests need the database, Mailpit (`docker compose up -d db mailpit storage`), the API (Development), the web app with
`PAYMENTS_TEST_MODE=true`, and an admin account:

```bash
npx playwright install chromium
E2E_ADMIN_EMAIL=... E2E_ADMIN_PASSWORD=... npm run test:e2e
```

`E2E_BASE_URL`, `E2E_API_URL` and `E2E_MAIL_URL` change the addresses. When the web app is not on port 3000,
start the API with `Email__WebBaseUrl` set to it, so that emailed links lead there. The tests create their own hotels and users, so run
them against a disposable database. They sign up and sign in several times, so repeated runs can reach the
API's limit of 10 sign-in requests a minute (`RateLimiting__AuthPerMinute` raises it).

## Layout

```
src/app/[locale]/     pages
src/features/         search, bookings, auth, extranet, admin: components, server actions, rules
src/lib/api/          generated types, server-only client, error codes
src/lib/auth/         session cookies and token refresh
src/proxy.ts          locale routing and token refresh before rendering
src/components/       design system and layout
messages/{uk,en}/     translations
```

## How it works

The browser talks only to Next.js. Next.js calls the API and keeps the tokens in `HttpOnly` cookies, so page
scripts cannot read them. See [ADR 0005](../docs/adr/0005-web-app-backend-for-frontend.md).

Who may manage a property is decided by the API. Every extranet page asks it for the property's bookings,
which only members and admins may read, and shows "not found" otherwise; reading the property itself proves
nothing, because active properties are public. Hiding a button is never the protection: each change is
checked by the API again.
