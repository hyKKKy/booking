import type { Metadata } from 'next';
import Image from 'next/image';
import { notFound } from 'next/navigation';
import type { Locale } from 'next-intl';
import { getFormatter, getTranslations, setRequestLocale } from 'next-intl/server';

import { buttonVariants } from '@/components/ui/button';
import { EmptyState } from '@/components/ui/empty-state';
import { Notice } from '@/components/ui/notice';
import { SectionHeading } from '@/components/ui/section-heading';
import { FavoriteButton } from '@/features/favorites/favorite-button';
import { RatingLine, ReviewList } from '@/features/reviews/review-list';
import { first, parseStay, stayQuery, type SearchParams, type Stay } from '@/features/search/params';
import { SearchForm } from '@/features/search/search-form';
import { Link } from '@/i18n/navigation';
import { ApiError, errorKey, type ErrorKey } from '@/lib/api/errors';
import {
  getHotel,
  getHotelPhotos,
  getHotelReviews,
  getHotelRoomTypes,
  getReviewSummary,
  isFavorite,
  searchRooms, type Hotel,
  type RoomOffer,
} from '@/lib/api/queries';
import { isSignedIn } from '@/lib/auth/session';
import { nightsBetween, toUtcDate } from '@/lib/dates';
import { isGuid } from '@/lib/guid';
import { moneyFormat } from '@/lib/money';
import { photoUrl } from '@/lib/photos';
import { cn } from '@/lib/utils';

const REVIEWS_SHOWN = 10;

type Props = { params: Promise<{ locale: Locale; id: string }>; searchParams: Promise<SearchParams> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { id } = await params;
  const hotel = isGuid(id) ? await getHotel(id) : null;
  return { title: hotel?.name };
}

// The API has no "availability of one hotel" endpoint; the city search filtered by hotel answers it.
async function loadOffers(hotel: Hotel, stay: Stay): Promise<{ offers: RoomOffer[] } | { error: ErrorKey }> {
  try {
    const offers = await searchRooms({ ...stay, city: hotel.city });
    return { offers: offers.filter((offer) => offer.hotelId === hotel.id) };
  } catch (error) {
    return { error: error instanceof ApiError ? errorKey(error.status) : 'unavailable' };
  }
}

export default async function PropertyPage({ params, searchParams }: Props) {
  const { locale, id } = await params;
  setRequestLocale(locale);
  const query = await searchParams;
  const hotel = isGuid(id) ? await getHotel(id) : null;
  if (!hotel) notFound();

  const stay = parseStay(query);
  const signedIn = await isSignedIn();
  const [roomTypes, availability, photos, reviewSummary, reviews, saved] = await Promise.all([
    getHotelRoomTypes(id),
    stay ? loadOffers(hotel, stay) : null,
    getHotelPhotos(id),
    getReviewSummary(id),
    getHotelReviews(id, 1, REVIEWS_SHOWN),
    signedIn ? isFavorite(id) : false,
  ]);
  // The hotel's team also gets the unapproved ones; this page shows what a guest sees.
  const gallery = photos.filter((photo) => photo.status === 'Approved');
  const offers = availability && 'offers' in availability ? availability.offers : null;
  const selected = offers?.find((offer) => offer.roomTypeId === first(query.room)) ?? offers?.[0];

  const t = await getTranslations('property');
  const common = await getTranslations('common');
  const errors = await getTranslations('errors');
  const format = await getFormatter();
  const day = (date: string) => format.dateTime(toUtcDate(date), { weekday: 'short', day: 'numeric', month: 'long' });
  const priceLabel = stay ? common('forStay', { count: nightsBetween(stay.checkIn, stay.checkOut) }) : t('perNightFrom');
  // On a phone each row becomes a block, so the price and the button never scroll out of sight.
  const cell = 'border-b border-line p-4 text-left align-top max-sm:block max-sm:border-0 max-sm:p-0';

  return (
    <div className="mx-auto flex max-w-6xl flex-col gap-8 px-4 py-7 sm:px-6">
      <nav aria-label={t('breadcrumbs')} className="label-caps flex flex-wrap gap-2.5 text-muted">
        <Link href="/">{t('home')}</Link>
        <span aria-hidden="true">◆</span>
        <Link href={{ pathname: '/search', query: { city: hotel.city, ...(stay && stayQuery(stay)) } }}>{hotel.city}</Link>
        <span aria-hidden="true">◆</span>
        <span aria-current="page">{hotel.name}</span>
      </nav>

      <header className="flex flex-col gap-2">
        <p className="label-caps text-gold-ink">{t('kicker', { city: hotel.city })}</p>
        <h1 className="text-4xl break-words md:text-5xl">{hotel.name}</h1>
        <p className="text-[15px] break-words text-muted">
          {hotel.address}, {hotel.city}
        </p>
        {reviewSummary && <RatingLine summary={reviewSummary} />}
        {signedIn && <FavoriteButton hotelId={hotel.id} saved={saved} />}
      </header>

      {gallery.length > 0 && (
        <ul aria-label={t('photos')} className="grid grid-cols-2 gap-2 md:grid-cols-4">
          {gallery.map((photo, index) => (
            <li
              key={photo.id}
              className={cn(index === 0 && 'col-span-2 md:row-span-2', gallery.length === 1 && 'md:col-span-4')}
            >
              <a href={photoUrl(hotel.id, photo.id, 'large')} target="_blank" rel="noopener" className="block h-full">
                <Image
                  src={photoUrl(hotel.id, photo.id, index === 0 ? 'large' : 'thumbnail')}
                  alt={t('photo', { number: index + 1, name: hotel.name })}
                  width={photo.width}
                  height={photo.height}
                  unoptimized
                  loading={index === 0 ? 'eager' : 'lazy'}
                  className={cn('h-full w-full object-cover', gallery.length === 1 ? 'aspect-4/3 md:aspect-21/9' : 'aspect-4/3')}
                />
              </a>
            </li>
          ))}
        </ul>
      )}

      <div className="flex flex-col gap-10 lg:flex-row lg:items-start">
        <div className="flex min-w-0 flex-1 flex-col gap-10">
          {hotel.description && (
            <section className="flex flex-col gap-3">
              <SectionHeading>{t('about')}</SectionHeading>
              <p className="break-words whitespace-pre-line">{hotel.description}</p>
            </section>
          )}

          <section className="flex flex-col gap-4">
            <SectionHeading>{t('rooms')}</SectionHeading>
            <SearchForm action={`/${locale}/properties/${id}`} defaults={stay ?? {}} />
            {availability && 'error' in availability && <Notice tone="error">{errors(availability.error)}</Notice>}
            {!stay && <Notice>{t('chooseDates')}</Notice>}
            {roomTypes.length === 0 ? (
              <EmptyState title={t('noRooms')} />
            ) : (
              <div className="border border-ink">
                <table className="w-full text-sm max-sm:block">
                  <thead className="max-sm:hidden">
                    <tr className="label-caps text-muted">
                      <th scope="col" className="border-b border-gold p-4 text-left">{t('room')}</th>
                      <th scope="col" className="border-b border-gold p-4 text-right">
                        {priceLabel}
                      </th>
                      <th scope="col" className="border-b border-gold p-4">
                        <span className="sr-only">{t('action')}</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody className="max-sm:block">
                    {roomTypes.map((room) => {
                      const offer = offers?.find((item) => item.roomTypeId === room.id);
                      const isSelected = offer !== undefined && offer === selected;
                      const price = offers ? offer?.totalPrice : room.basePrice;

                      return (
                        <tr key={room.id} className={cn('max-sm:flex max-sm:flex-col max-sm:gap-3 max-sm:border-b max-sm:border-line max-sm:p-4 max-sm:last:border-b-0', isSelected && 'bg-gold-wash')}>
                          <th scope="row" className={cell}>
                            <span className="block font-display text-[17px] break-words">{room.name}</span>
                            <span className="block text-xs font-normal text-muted">{t('upTo', { count: room.capacity })}</span>
                            {room.description && <span className="block text-xs font-normal break-words text-muted">{room.description}</span>}
                            {offers && !offer && <span className="block text-xs font-normal text-warning">{t('unavailable')}</span>}
                          </th>
                          <td className={`${cell} text-right font-display text-xl max-sm:text-left`}>
                            <span className="label-caps block font-sans text-muted sm:hidden">{priceLabel}</span>
                            {price === undefined ? '—' : format.number(price, moneyFormat)}
                          </td>
                          <td className={`${cell} text-right max-sm:text-left`}>
                            {offer && stay && (
                              <Link
                                href={{ pathname: `/properties/${id}`, query: { ...stayQuery(stay), room: room.id } }}
                                scroll={false}
                                aria-current={isSelected ? 'true' : undefined}
                                aria-label={`${t(isSelected ? 'selected' : 'select')}: ${room.name}`}
                                className={buttonVariants({ variant: isSelected ? 'primary' : 'secondary' })}
                              >
                                {t(isSelected ? 'selected' : 'select')}
                              </Link>
                            )}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          {reviewSummary && reviewSummary.count > 0 && <ReviewList summary={reviewSummary} reviews={reviews} />}
        </div>

        {stay && selected && (
          <aside className="flex flex-col gap-4 border border-t-4 border-ink border-t-gold p-6 lg:w-90 lg:shrink-0">
            <p className="label-caps text-gold-ink">{t('yourChoice')}</p>
            <div className="flex flex-col gap-1">
              <strong className="font-display text-xl break-words">{selected.roomTypeName}</strong>
              <span className="text-sm text-muted">
                {common('nights', { count: selected.nights.length })} · {common('guests', { count: stay.guests })}
              </span>
            </div>
            <dl className="flex flex-col gap-2 border-t border-line pt-3 text-sm">
              {selected.nights.map((night) => (
                <div key={night.date} className="flex justify-between gap-4">
                  <dt>{day(night.date)}</dt>
                  <dd>{format.number(night.price, moneyFormat)}</dd>
                </div>
              ))}
            </dl>
            <div className="flex items-baseline justify-between gap-4 border-t border-gold pt-3">
              <span className="label-caps">{t('total')}</span>
              <span className="font-display text-3xl">{format.number(selected.totalPrice, moneyFormat)}</span>
            </div>
            <p className="text-[13px] font-semibold text-success">{t('cancellation')}</p>
            <Link
              href={{ pathname: '/checkout', query: { roomTypeId: selected.roomTypeId, ...stayQuery(stay) } }}
              className={buttonVariants({ variant: 'primary' })}
            >
              {t('reserve')}
            </Link>
            <p className="text-xs text-muted">{t('holdNote')}</p>
          </aside>
        )}
      </div>
    </div>
  );
}
