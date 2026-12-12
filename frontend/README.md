# Web application

The traveler site of BooKing: search, property page, booking, payment and "My bookings", in Ukrainian
and English. Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS v4, next-intl.

The partner extranet and the admin panel are planned.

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

A new hotel waits for an admin's approval before search shows it.

## Scripts

| Command | What it does |
|---|---|
| `npm run lint`, `npm run typecheck` | static checks |
| `npm test` | unit tests (Vitest) |
| `npm run build`, `npm start` | production build and server |
| `npm run api:generate` | regenerates `src/lib/api/schema.d.ts` from the running API; run it after an API change |
| `npm run test:e2e` | the whole booking flow in a browser (Playwright) |

The end-to-end test needs the database, the API (Development), the web app with
`PAYMENTS_TEST_MODE=true`, and an admin account:

```bash
npx playwright install chromium
E2E_ADMIN_EMAIL=... E2E_ADMIN_PASSWORD=... npm run test:e2e
```

`E2E_BASE_URL` and `E2E_API_URL` change the addresses. The test creates its own hotel and guest, so run it
against a disposable database. It signs up and signs in several times, so repeated runs can reach the
API's limit of 10 sign-in requests a minute.

## Layout

```
src/app/[locale]/     pages
src/features/         search, bookings, auth: components, server actions, rules
src/lib/api/          generated types, server-only client, error codes
src/lib/auth/         session cookies and token refresh
src/proxy.ts          locale routing and token refresh before rendering
src/components/       design system and layout
messages/{uk,en}/     translations
```

## How it works

The browser talks only to Next.js. Next.js calls the API and keeps the tokens in `HttpOnly` cookies, so page
scripts cannot read them. See [ADR 0005](../docs/adr/0005-web-app-backend-for-frontend.md).
