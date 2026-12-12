// The API has one currency (Payments:Currency) and does not repeat it on prices.
export const CURRENCY = 'UAH';

export const moneyFormat = {
  style: 'currency',
  currency: CURRENCY,
  trailingZeroDisplay: 'stripIfInteger',
} as const;
