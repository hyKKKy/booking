import 'server-only';

import { notFound } from 'next/navigation';
import type { Locale } from 'next-intl';

import { canManageHotel, getCurrentUser, getManagedHotel } from '@/lib/api/partner-queries';
import { requireSession, signedInRead } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';

/**
 * The hotel of an extranet page, for its members and admins; anyone else gets "not found".
 * Every page calls it: a layout is not run again when the user moves between its pages.
 */
export async function loadManagedHotel(locale: Locale, id: string, path: string) {
  if (!isGuid(id)) notFound();
  await requireSession(locale, path);

  const [hotel, allowed, user] = await signedInRead(
    Promise.all([getManagedHotel(id), canManageHotel(id), getCurrentUser()]),
    locale,
    path,
  );
  if (!hotel || !allowed || !user) notFound();
  return { hotel, user };
}
