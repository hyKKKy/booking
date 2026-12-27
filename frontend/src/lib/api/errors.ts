/** Keys of messages/<locale>/errors.json. The API's English detail text is never shown to users. */
export type ErrorKey =
  | 'unknown'
  | 'unavailable'
  | 'rateLimited'
  | 'invalidCredentials'
  | 'emailTaken'
  | 'soldOut'
  | 'priceChanged'
  | 'invalidStay'
  | 'notFound'
  | 'cannotCancel'
  | 'cannotPay'
  | 'tooManyPending'
  | 'duplicateName'
  | 'duplicateRoom'
  | 'roomConflict'
  | 'invalidRange'
  | 'ownersOnly'
  | 'inviteRefused'
  | 'invitationInvalid'
  | 'lastOwner'
  | 'cannotCheckIn'
  | 'cannotCheckOut'
  | 'cannotConfirm'
  | 'alreadyDecided'
  | 'emailNotConfirmed'
  | 'confirmationInvalid'
  | 'resetInvalid'
  | 'wrongPassword'
  | 'alreadyReviewed'
  | 'favoritesFull'
  | 'cannotReview'
  | 'ownHotelReview'
  | 'emailLimit'
  | 'invalidPhoto'
  | 'photoTooLarge'
  | 'tooManyPhotos'
  | 'photosChanged'
  | 'sessionRenewed';

export class ApiError extends Error {
  constructor(public readonly status: number) {
    super(`The API answered ${status}.`);
  }
}

/** The meaning of the common statuses, with the meanings that depend on the action passed in. */
export function errorKey(status: number, specific: Partial<Record<number, ErrorKey>> = {}): ErrorKey {
  const known = specific[status];
  if (known) return known;
  if (status === 404) return 'notFound';
  if (status === 429) return 'rateLimited';
  if (status >= 502) return 'unavailable';
  return 'unknown';
}

/** The API refuses some actions until the address is confirmed, and says so with a code. */
export function isEmailNotConfirmed(problem: unknown) {
  return (problem as { code?: unknown } | undefined)?.code === 'email.not_confirmed';
}

export function createBookingErrorKey(status: number, problem: unknown): ErrorKey {
  const code = (problem as { code?: unknown } | undefined)?.code;
  if (status === 409 && code === 'booking.price_changed') return 'priceChanged';
  return errorKey(status, { 400: 'invalidStay', 409: 'soldOut' });
}
