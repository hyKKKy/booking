import type { Locale } from './routing';

export const namespaces = ['common', 'home', 'search', 'property', 'checkout', 'account', 'auth', 'errors', 'extranet', 'admin', 'reviews', 'favorites'] as const;

export async function loadMessages(locale: Locale) {
  const entries = await Promise.all(
    namespaces.map(async (namespace) => [namespace, (await import(`../../messages/${locale}/${namespace}.json`)).default]),
  );
  return Object.fromEntries(entries);
}
