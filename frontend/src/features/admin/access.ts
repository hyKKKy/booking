import 'server-only';

import { notFound } from 'next/navigation';
import type { Locale } from 'next-intl';

import { getCurrentUser } from '@/lib/api/partner-queries';
import { requireSession, signedInRead } from '@/lib/auth/session';

/** Admin pages do not exist for anyone else. The API checks the role again on every request. */
export async function requireAdmin(locale: Locale, path: string) {
  await requireSession(locale, path);
  const user = await signedInRead(getCurrentUser(), locale, path);
  if (!user?.isAdmin) notFound();
  return user;
}
