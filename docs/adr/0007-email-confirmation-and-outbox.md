# ADR 0007: email confirmation and an email outbox

Status: accepted. Changes ADR 0006: an invitation is now also sent by email.

## Context
Nothing proved that an account owned its address. Whoever registered an invited address first could accept the
invitation, and the API could not send anything.

## Decision
- **Any SMTP provider.** The API speaks SMTP (MailKit), so the provider is configuration. Development uses
  Mailpit, which catches everything. A real provider is chosen together with hosting.
- **The database is the queue.** A message is stored in `EmailMessages` in the same transaction as the account or
  invitation that causes it. A background worker sends it, so a mail server that is down fails no request.
- **Own one-time tokens** for confirmation: 32 random bytes, stored as a SHA-256 hash, valid 24 hours, one per
  account. Identity's token providers would need data protection keys kept across deployments, and would not
  follow the application's clock in tests.
- **Confirming takes the link and the signed-in account.** With the link alone, someone who registered another
  person's address would have it confirmed as soon as that person clicked.
- A confirmed email is needed to add a property, to invite and to accept an invitation. Signing in, searching and
  booking are not affected.
- At most 5 messages of a kind reach one address per 24 hours.
- Emails contain no text typed by a user, except the name of a hotel an admin has approved.

## Consequences
- Delivery is at least once: a process that dies between sending and recording it sends again.
- A queued message holds a usable link until it is sent or given up (6 attempts over about 5 hours), then the
  body is erased.
- Accounts made before this change are unconfirmed and can ask for a link.
- Password reset, when it comes, has to revoke every session of the account: whoever registered the address may
  still be signed in.
- An address registered by someone else cannot be taken back until password reset exists.
- Emails are in English only: the repository keeps other languages in the web app's message files, and the API
  does not know the reader's language.
