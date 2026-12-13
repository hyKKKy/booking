# ADR 0006: team invitations, hotel creators and trusted proxies

Status: accepted. Changes ADR 0003 in how people join a team.

## Context
An owner could add any registered email to a team. The person was not asked; the answer showed whether the email
was registered; and because the limit of hotels waiting for review counted every ownership, one partner could
use up another's limit. Separately, the web server calls the API for everyone, so limits counted by address were
shared by all visitors.

## Decision
- Nobody is added to a team. An owner creates an invitation (`HotelInvitations`), and the invited person accepts
  it. It lasts 7 days, works once, and a new one to the same email replaces the old.
- Accepting takes both the link (a random token, stored only as a hash) and an account with the invited email.
  Emails are not verified, so an address alone could be registered by someone else first. The API sends no
  email: the owner passes the link on.
- Creating an invitation answers the same whether or not the email has an account.
- Removing a member also cancels the invitations they sent or received for that hotel.
- A hotel stores who added it (`CreatedByUserId`), and the limit counts those. The migration gives each existing
  hotel to one of its owners.
- The API reads `X-Forwarded-For` only from the proxies listed in `ForwardedHeaders:KnownProxies` or
  `KnownNetworks`. The web server passes on the address added by its own reverse proxy
  (`TRUSTED_PROXY_HOPS`), never one written by the visitor.

## Consequences
- The token is in the link's fragment (`#token=`), which browsers never send, so it stays out of access logs.
  The page reads it in the browser and keeps it for the tab while the person signs in.
- Binding to an email protects little while that email has no account, because emails are not verified.
  Email confirmation closes this.
- With email sending (planned with notifications), the link can go to the address itself.
- A deployment must configure both settings, or all visitors share the limits again.
