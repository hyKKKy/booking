import type { Locale } from 'next-intl';

import { redirect } from '@/i18n/navigation';

export default async function HotelIndexPage({ params }: { params: Promise<{ locale: Locale; id: string }> }) {
  const { locale, id } = await params;
  redirect({ href: `/extranet/properties/${encodeURIComponent(id)}/bookings`, locale });
}
