# ADR 0005: the web application calls the API from its own server

Status: accepted

## Context
The API issues a 15-minute access token and a refresh token that works once: using it twice ends the whole
login. The web application must keep a guest signed in without giving page scripts access to either token.

## Decision
- A Next.js application renders pages on the server. Only its server calls the API (backend for frontend).
- Both tokens are kept in `HttpOnly`, `SameSite=Lax` cookies, `Secure` in production. No CORS is needed.
- Changes go through Server Actions, which check the request's origin.
- `proxy.ts` refreshes an expired access token before the page renders, because Server Components cannot set
  cookies. The access cookie expires 30 seconds before the token, so its absence is the signal.
- Requests that arrive together share one refresh call, and its result is remembered for 10 seconds, so the
  same refresh token is not sent twice. An unreachable API does not sign the user out.
- API types are generated from the OpenAPI document; only the fields' optionality is narrowed by hand.
- Search state lives in the URL. Forms are plain HTML forms where possible.

## Consequences
- While a result is remembered, someone holding a copy of the old token would get the new ones without the API
  noticing the reuse. The memory is kept short for that reason.
- If the API rotates a token and the answer is lost (timeout, dropped connection), the next attempt counts as
  reuse and signs the user out. A short reuse window in the API would fix this; it is not there.
- Before a public deployment: `__Host-` cookie names, HSTS, and the payment provider's address in `form-action`.
- Availability on the property and checkout pages comes from the city search, which returns at most 100 rooms;
  a large city needs a search by hotel.
- A hotel's city is free text in one language, so a search in the other language does not find it.
- The remembered refresh is per process. Several web instances need a shared store or sticky sessions.
- The API sees every request coming from the web server, so its per-IP limits (sign-in 10, session 30,
  search 60 a minute) are shared by all visitors. Before any public deployment the API has to read the
  client address from forwarded headers, trusting the web server only.
- The Content Security Policy still allows inline scripts; nonces would remove that.
