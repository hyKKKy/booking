import type { Metadata } from 'next';
import type { Locale } from 'next-intl';
import { getFormatter, getTranslations, setRequestLocale } from 'next-intl/server';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Pagination } from '@/components/ui/pagination';
import { SectionHeading } from '@/components/ui/section-heading';
import { lookupProperty } from '@/features/bookings/property-lookup';
import { first, type SearchParams } from '@/features/search/params';
import { Link, redirect } from '@/i18n/navigation';
import { getMyBookings } from '@/lib/api/queries';
import { requireSession, signedInRead } from '@/lib/auth/session';
import { toUtcDate } from '@/lib/dates';
import { moneyFormat } from '@/lib/money';

const PAGE_SIZE = 10;
// Moments such as "booked on" are shown in the marketplace's time zone; stay dates have none.
const HOME_TIME_ZONE = 'Europe/Kyiv';

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'account' });
  return { title: t('title') };
}

export default async function MyBookingsPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  await requireSession(locale, '/account/bookings');

  const requested = Number(first((await searchParams).page));
  const page = Number.isInteger(requested) && requested >= 1 && requested <= 100_000 ? requested : 1;
  const { items, totalCount } = await signedInRead(getMyBookings(page, PAGE_SIZE), locale, '/account/bookings');
  const pageCount = Math.ceil(totalCount / PAGE_SIZE);
  if (totalCount > 0 && page > pageCount) {
    redirect({ href: { pathname: '/account/bookings', query: { page: String(pageCount) } }, locale });
  }
  const bookings = await Promise.all(
    items.map(async (booking) => ({ ...booking, ...(await lookupProperty(booking.roomTypeId)) })),
  );

  const t = await getTranslations('account');
  const format = await getFormatter();
  const day = (date: string) => format.dateTime(toUtcDate(date), { day: 'numeric', month: 'short', year: 'numeric' });

  return (
    <div className="mx-auto flex max-w-4xl flex-col gap-6 px-4 py-8 sm:px-6">
      <SectionHeading>{t('title')}</SectionHeading>
      {totalCount === 0 ? (
        <EmptyState
          title={t('empty')}
          action={
            <Link href="/search" className={buttonVariants({ variant: 'primary' })}>
              {t('findStay')}
            </Link>
          }
        />
      ) : (
        <ul className="flex flex-col gap-4">
          {bookings.map((booking) => (
            <li key={booking.id} className="flex flex-wrap justify-between gap-4 border border-line p-5 hover:border-gold">
              <div className="flex min-w-0 flex-col gap-1">
                <p className="label-caps text-gold-ink">{t(`status.${booking.status}`)}</p>
                <p className="font-display text-xl break-words">{booking.hotel?.name ?? t('unknownProperty')}</p>
                <p className="text-sm text-muted">
                  {day(booking.checkIn)} — {day(booking.checkOut)}
                </p>
                <p className="text-xs text-muted">{t('bookedOn', { date: format.dateTime(new Date(booking.createdAt), { dateStyle: 'medium', timeZone: HOME_TIME_ZONE }) })}</p>
              </div>
              <div className="ml-auto flex flex-col items-end justify-between gap-2">
                <p className="font-display text-2xl">{format.number(booking.totalPrice, moneyFormat)}</p>
                <Link
                  href={`/bookings/${booking.id}`}
                  aria-label={`${t('details')}: ${booking.hotel?.name ?? t('unknownProperty')}, ${day(booking.checkIn)}`}
                  className={buttonVariants({ variant: 'link' })}
                >
                  {t('details')}
                </Link>
              </div>
            </li>
          ))}
        </ul>
      )}
      <Pagination page={page} pageCount={pageCount} pathname="/account/bookings" />
    </div>
  );
}
