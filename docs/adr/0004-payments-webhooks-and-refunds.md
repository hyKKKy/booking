# ADR 0004: payments confirmed by webhooks, refunds queued in the database

Status: accepted

## Context
A booking was confirmed by hand. A marketplace confirms it when the guest's money arrives, and must give the
money back when the booking does not happen. Providers report payments by webhooks, which arrive at least once,
in any order, and can be forged by anyone who finds the address.

## Decision
- Providers sit behind `IPaymentGateway`. The only one for now is a fake: it moves no money, but signs its
  webhooks as real providers do (HMAC-SHA256 of `timestamp.body`, five minutes of tolerance). Choosing a real
  provider is a separate decision.
- The amount is the booking's stored total. A booking has one payment (unique index), so it cannot be charged
  twice by us; the gateway receives an idempotency key derived from our id.
- Only a verified event confirms a booking. The event id is inserted into `WebhookEvents` in the same
  transaction as its effect, so a repeated or parallel delivery does nothing, and a failed one leaves no trace.
- The event is processed inside the request. It is a few short statements; a job queue can be added when the
  processing grows.
- A payment for a booking that can no longer be confirmed, and the cancellation of a paid booking, set the
  payment to `RefundPending` in the same transaction. A background service sends the refund with a fixed
  idempotency key until the provider accepts it.
- Every cancellation refunds the full amount. Cancellation policies will change that. Until then a guest
  cannot cancel a confirmed booking from the check-in date on, or a stay could be refunded after it was used.
- The fake provider is refused in Production unless `Payments:AllowFakeProvider` is set.
- The hold shrinks from 24 hours to 15 minutes. Confirming by hand is left to admins.

## Consequences
- A reported amount that differs from ours is kept as `NeedsReview`; there is no tool to settle it yet.
- A refund the provider keeps refusing is retried indefinitely and only visible in the log.
- There is no ledger, commission or payout yet; `Payments.Status` is the only record of where the money is.
- A real provider needs its own adapter and signature check, and probably reconciliation against its reports.
