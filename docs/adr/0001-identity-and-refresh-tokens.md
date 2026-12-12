# ADR 0001: ASP.NET Core Identity and rotating refresh tokens

Status: accepted

## Context
Sign-in used a custom `User` table, BCrypt and a one-hour JWT. There was no way to end a session, no
lockout after wrong passwords, and a stolen token could not be detected. Partner accounts, email
confirmation and password reset are planned.

## Decision
- Use ASP.NET Core Identity's user store (`IdentityUser<Guid>`) with `UserManager`. Only the user tables
  are used (`IdentityUserContext`); roles stay a column on the user (`Role`), because there are two fixed
  roles and property membership will be modelled separately.
- Keep BCrypt through a custom `IPasswordHasher<User>`, so existing password hashes stay valid.
- Access token: JWT, 15 minutes. Refresh token: 256 random bits, 14 days, only its SHA-256 hash is stored.
  A login can be extended by rotation for at most 30 days.
- Each use of a refresh token replaces it (rotation). Presenting a used token revokes every token of that
  login (family). Changes to one user's tokens are serialized by a row lock on the user.
- Lockout: 5 attempts, 15 minutes, counted by the application in a single `UPDATE` before the password is
  checked. Identity's own counting loses increments when many requests arrive at once.

## Consequences
- The login response changed from `{ "token" }` to `{ accessToken, refreshToken, tokenType, expiresIn }`.
- A client must refresh every 15 minutes and keep the newest refresh token. Two parallel refreshes with
  the same token end the session, so clients must serialize refreshing.
  A lost response followed by a retry also counts as reuse. There is deliberately no grace period, because
  it would weaken reuse detection.
- Emails with non-ASCII letters in accounts created before this change may not be matched after the
  migration (PostgreSQL `upper` and .NET normalization differ); such accounts need a manual fix.
- Logout cannot cancel an access token that was already issued; it stops working within 15 minutes.
- Anyone who knows an email can lock that account for 15 minutes. The per-IP rate limit slows this down.
