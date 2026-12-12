import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import type { Locale } from 'next-intl';
import { getTranslations, setRequestLocale } from 'next-intl/server';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Notice } from '@/components/ui/notice';
import { ActionForm } from '@/features/bookings/action-form';
import { createBooking } from '@/features/bookings/actions';
import { lookupProperty } from '@/features/bookings/property-lookup';
import { Steps } from '@/features/bookings/steps';
import { StaySummary } from '@/features/bookings/stay-summary';
import { first, parseStay, stayQuery, type SearchParams } from '@/features/search/params';
import { Link } from '@/i18n/navigation';
import { ApiError, errorKey, type ErrorKey } from '@/lib/api/errors';
import { searchRooms } from '@/lib/api/queries';
import { requireSession } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';

type Props = { params: Promise<{ locale: Locale }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'checkout' });
  return { title: t('title') };
}

export default async function CheckoutPage({ params, searchParams }: Props) {
  const { locale } = await params;
  setRequestLocale(locale);
  const query = await searchParams;
  const roomTypeId = first(query.roomTypeId) ?? '';
  const stay = parseStay(query);
  if (!isGuid(roomTypeId)) notFound();
  // An old link, for example one followed after signing in the next day.
  if (!stay) return <StaleStay />;

  await requireSession(locale, `/checkout?${new URLSearchParams({ roomTypeId, ...stayQuery(stay) })}`);

  const { room, hotel } = await lookupProperty(roomTypeId);
  if (!room || !hotel) notFound();
  // Today's price and availability, not what an old link remembers.
  let offers;
  try {
    offers = await searchRooms({ ...stay, city: hotel.city });
  } catch (error) {
    return <Failed error={error instanceof ApiError ? errorKey(error.status) : 'unavailable'} />;
  }
  const offer = offers.find((item) => item.roomTypeId === roomTypeId);
  const t = await getTranslations('checkout');

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-6 px-4 py-8 sm:px-6">
      <Steps current={2} />
      <h1 className="text-4xl">{t('title')}</h1>

      {!offer ? (
        <EmptyState
          title={t('soldOut')}
          action={
            <Link href={{ pathname: '/search', query: { city: hotel.city, ...stayQuery(stay) } }} className={buttonVariants({ variant: 'link' })}>
              {t('searchAgain')}
            </Link>
          }
        />
      ) : (
        <>
          <StaySummary hotelName={hotel.name} roomName={room.name} checkIn={stay.checkIn} checkOut={stay.checkOut} total={offer.totalPrice} />
          <div className="flex flex-col gap-1 border border-gold bg-gold-wash p-4 text-sm">
            <h2 className="label-caps font-sans">{t('cancellationTitle')}</h2>
            <p>{t('cancellation')}</p>
          </div>
          <p className="text-sm text-muted">{t('guestNote')}</p>
          <ActionForm
            action={createBooking}
            fields={{ roomTypeId, ...stayQuery(stay), expectedTotal: String(offer.totalPrice) }}
            label={t('confirm')}
            pendingLabel={t('booking')}
          />
        </>
      )}
    </div>
  );
}

async function StaleStay() {
  const t = await getTranslations('checkout');
  const errors = await getTranslations('errors');

  return (
    <div className="mx-auto max-w-3xl px-4 py-8 sm:px-6">
      <EmptyState
        title={errors('invalidStay')}
        action={
          <Link href="/search" className={buttonVariants({ variant: 'link' })}>
            {t('searchAgain')}
          </Link>
        }
      />
    </div>
  );
}

async function Failed({ error }: { error: ErrorKey }) {
  const errors = await getTranslations('errors');

  return (
    <div className="mx-auto max-w-3xl px-4 py-8 sm:px-6">
      <Notice tone="error">{errors(error)}</Notice>
    </div>
  );
}
