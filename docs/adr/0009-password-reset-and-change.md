# ADR 0009: password reset and change

Status: accepted. Follows ADR 0007 (email confirmation and outbox).

## Context
There was no way to recover an account or change a password. Anyone who registered another person's address kept
it, and a locked-out owner could only wait.

## Decision
- **Reset by emailed link**, reusing the outbox and the one-time token style of ADR 0007: 32 random bytes, only the
  SHA-256 hash stored, one open link per account (a new request replaces it), valid 1 hour, which is shorter than a
  confirmation link because it gives access to the account.
- **The link alone is enough.** Unlike confirmation, using it needs no sign-in: the person who cannot sign in is
  the one using it. The mailbox is the proof of ownership.
- **A successful reset also confirms the address and ends a lockout**, for the same reason. This is how the real
  owner takes back an address that somebody else registered.
- **Every refresh token is revoked** on reset and on change, and the security stamp is renewed. The caller of a
  change gets a new session in the same response, so changing a password does not sign them out.
- **Request answers `204` for every address**, so it does not reveal which addresses have accounts. At the daily
  limit per address nothing is queued and nothing is said.
- **Change counts wrong guesses** by going through the sign-in check, so a stolen access token cannot be used to
  guess the current password without limit.
- The password rules for registration, reset and change live in one place (`PasswordRules`).

## Consequences
- Access tokens already issued stay valid for up to 15 minutes after a reset or change.
- Anyone can send a reset email to a registered address, at most 5 a day per address and 3 a minute per client.
- Timing can still differ between a known and an unknown address.
