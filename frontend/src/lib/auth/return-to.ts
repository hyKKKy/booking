/** Only a path inside this app may be used after sign-in; anything else would be an open redirect. */
export function safeReturnTo(value: unknown, fallback = '/') {
  if (typeof value !== 'string') return fallback;
  if (!value.startsWith('/') || value.startsWith('//')) return fallback;
  // Browsers read "/\host" as "//host", and control characters are dropped before that.
  if (/[\\\u0000-\u001f]/.test(value)) return fallback;
  return value;
}
