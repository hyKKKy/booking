import 'server-only';

/** The API's fake provider has no hosted payment page, so development completes payments directly. */
export function isPaymentTestMode() {
  return process.env.PAYMENTS_TEST_MODE === 'true';
}
