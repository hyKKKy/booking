import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import type { Locale } from 'next-intl';
import { getFormatter, getTranslations, setRequestLocale } from 'next-intl/server';

import { buttonVariants } from '@/components/ui/button';
import { Notice } from '@/components/ui/notice';
import { ActionForm } from '@/features/bookings/action-form';
import { cancelBooking, payBooking } from '@/features/bookings/actions';
import { HoldBanner } from '@/features/bookings/hold-banner';
import { lookupProperty } from '@/features/bookings/property-lookup';
import { cancelConsequence, cancellation, canPay } from '@/features/bookings/rules';
import { ReviewForm } from '@/features/reviews/review-form';
import { Steps } from '@/features/bookings/steps';
import { StaySummary } from '@/features/bookings/stay-summary';
import { Link } from '@/i18n/navigation';
import { getBooking, getMyReview, getPayment } from '@/lib/api/queries';
import { requireSession, signedInRead } from '@/lib/auth/session';
import { isGuid } from '@/lib/guid';
import { moneyFormat } from '@/lib/money';
import { isPaymentTestMode } from '@/lib/payments';

type Props = { params: Promise<{ locale: Locale; id: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const t = await getTranslations({ locale: (await params).locale, namespace: 'account' });
  return { title: t('booking') };
}

export default async function BookingPage({ params }: Props) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  if (!isGuid(id)) notFound();
  const path = `/bookings/${id}`;
  await requireSession(locale, path);

  const booking = await signedInRead(getBooking(id), locale, path);
  if (!booking) notFound();
  const [{ room, hotel }, payment, review] = await Promise.all([
    lookupProperty(booking.roomTypeId),
    signedInRead(getPayment(id), locale, path),
    booking.status === 'CheckedOut' ? signedInRead(getMyReview(id), locale, path) : null,
  ]);

  const t = await getTranslations('account');
  const checkout = await getTranslations('checkout');
  const reviews = await getTranslations('reviews');
  const format = await getFormatter();
  const canCancel = cancellation(booking.status, booking.checkIn, new Date(), hotel?.timeZoneId);
  const consequence = cancelConsequence(payment?.status);

  return (
    <div className="mx-auto flex max-w-3xl flex-col gap-6 px-4 py-8 sm:px-6">
      {booking.status === 'Pending' && <Steps current={3} />}
      <div className="flex flex-col gap-2">
        <p className="label-caps text-gold-ink">{t(`status.${booking.status}`)}</p>
        <h1 className="text-4xl">{t('booking')}</h1>
        <p className="text-sm break-all text-muted">{booking.id}</p>
      </div>

      {booking.status === 'Pending' && booking.holdExpiresAt && <HoldBanner expiresAt={booking.holdExpiresAt} />}

      <StaySummary
        hotelName={hotel?.name ?? t('unknownProperty')}
        roomName={room?.name}
        checkIn={booking.checkIn}
        checkOut={booking.checkOut}
        total={booking.totalPrice}
      />

      {payment && (
        <p className="flex flex-wrap gap-3 text-sm">
          <span className="label-caps text-muted">{t('payment.label')}</span>
          {t(`payment.${payment.status}`)}
        </p>
      )}

      {canPay(booking.status, payment?.status) && (
        <ActionForm
          action={payBooking}
          fields={{ bookingId: id }}
          label={checkout(isPaymentTestMode() ? 'testPay' : 'pay')}
          pendingLabel={checkout('paying')}
        >
          {isPaymentTestMode() && <Notice>{checkout('testNote')}</Notice>}
        </ActionForm>
      )}

      {canCancel === 'ask-hotel' && <Notice>{t('cancelAtHotel')}</Notice>}
      {canCancel === 'allowed' && (
        // A disclosure as the confirmation step: it states the consequence and needs no JavaScript.
        <details className="border border-line p-4">
          <summary className="label-caps cursor-pointer py-1">{t('cancel')}</summary>
          <div className="flex flex-col gap-3 pt-3">
            <p className="font-display text-lg">{t('cancelQuestion')}</p>
            <p className="text-sm">
              {consequence === 'refund' && t('cancelPaid', { amount: format.number(payment!.amount, moneyFormat) })}
              {consequence === 'nothing-charged' && t('cancelUnpaid')}
              {consequence === 'under-review' && t('cancelReview')}
            </p>
            <ActionForm
              action={cancelBooking}
              fields={{ bookingId: id }}
              label={t('cancelConfirm')}
              pendingLabel={t('cancelling')}
              variant="secondary"
            />
          </div>
        </details>
      )}

      {booking.status === 'CheckedOut' &&
        (review ? (
          <section className="flex flex-col gap-1 border border-line p-4">
            <h2 className="font-display text-xl">{reviews('yours')}</h2>
            <p>{review.rating} / 5</p>
            {review.comment && <p className="break-words whitespace-pre-line">{review.comment}</p>}
          </section>
        ) : (
          <ReviewForm bookingId={id} />
        ))}

      <Link href="/account/bookings" className={`${buttonVariants({ variant: 'link' })} self-start`}>
        {t('title')}
      </Link>
    </div>
  );
}
