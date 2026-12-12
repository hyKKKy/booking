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
- Requests that arrive together share one refresh call, and its result is remembered for 30 seconds, so the
  same refresh token is not sent twice. An unreachable API does not sign the user out.
- API types are generated from the OpenAPI document; only the fields' optionality is narrowed by hand.
- Search state lives in the URL. Forms are plain HTML forms where possible.

## Consequences
- The remembered refresh is per process. Several web instances need a shared store or sticky sessions.
- The API sees every request coming from the web server, so its per-IP limits (sign-in 10, session 30,
  search 60 a minute) are shared by all visitors. Before any public deployment the API has to read the
  client address from forwarded headers, trusting the web server only.
- The Content Security Policy still allows inline scripts; nonces would remove that.
